"""Gmail y Calendar por los servidores MCP de Google (collectors/gmcp.py, correo.py y gcal.py), sin red."""
import io
import json
import sys
import urllib.error
from argparse import Namespace
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[3] / "collectors"))
import correo  # noqa: E402
import gcal  # noqa: E402
import gmcp  # noqa: E402


class Resp:
    def __init__(self, cuerpo: str, tipo="application/json"):
        self._c, self.headers = cuerpo.encode(), {"Content-Type": tipo}

    def read(self):
        return self._c

    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False


@pytest.fixture
def google(monkeypatch, tmp_path):
    """Simula los dos servidores MCP: `respuestas[herramienta]` es el resultado (o una función de los argumentos)."""
    llamadas, respuestas = [], {}

    def urlopen(req, timeout=None):
        msg = json.loads(req.data)
        nombre, args = msg["params"]["name"], msg["params"]["arguments"]
        llamadas.append((req.full_url, nombre, args, dict(req.header_items())))
        r = respuestas[nombre]
        r = r(args) if callable(r) else r
        if isinstance(r, Exception):
            raise r
        if isinstance(r, dict) and r.get("resultType") == "input_required":
            return Resp(json.dumps({"jsonrpc": "2.0", "id": msg["id"], "result": r}))
        if isinstance(r, dict) and "error" in r:
            return Resp(json.dumps({"jsonrpc": "2.0", "id": msg["id"], "error": r["error"]}))
        res = {"content": [{"type": "text", "text": json.dumps(r)}]}
        return Resp(json.dumps({"jsonrpc": "2.0", "id": msg["id"], "result": res}))

    monkeypatch.setattr(gmcp.urllib.request, "urlopen", urlopen)
    monkeypatch.setattr(gmcp.time, "sleep", lambda s: None)
    monkeypatch.setattr(gcal, "_access_token", lambda token=None: "tok")
    monkeypatch.setattr(gcal, "PROPIOS", tmp_path / "gcal-propios.json")
    return llamadas, respuestas


# ---------- cliente MCP ----------

def test_peticion_sin_estado_y_cabeceras(google):
    llamadas, resp = google
    resp["list_calendars"] = {"calendars": []}
    gmcp.llamar("calendar", "list_calendars", {"pageSize": 5, "pageToken": None}, "tok")
    url, nombre, args, cab = llamadas[0]
    assert url == "https://calendarmcp.googleapis.com/mcp/v1self"
    assert args == {"pageSize": 5}  # los None no se envían
    assert cab["Authorization"] == "Bearer tok" and "text/event-stream" in cab["Accept"]
    assert cab["Mcp-protocol-version"] == gmcp.VERSION
    assert cab["Mcp-method"] == "tools/call" and cab["Mcp-name"] == "list_calendars"


def test_declara_la_capacidad_de_aprobar_donde_hace_falta(google, monkeypatch, capsys):
    cuerpos = []
    real = gmcp.urllib.request.urlopen

    def espia(req, timeout=None):
        cuerpos.append(json.loads(req.data)["params"]["_meta"]["io.modelcontextprotocol/clientCapabilities"])
        return real(req, timeout)
    monkeypatch.setattr(gmcp.urllib.request, "urlopen", espia)
    resp = google[1]
    resp["search_threads"] = {"threads": []}
    resp["list_calendars"] = {"calendars": []}
    resp["create_event"] = {"id": "e"}
    correo.gmail_listar("x", 1)
    gcal._calendarios("tok")
    gcal.crear(Namespace(titulo="T", descripcion=None, lugar=None, dia="2026-12-24", inicio=None, fin=None))
    assert cuerpos == [{"elicitation": {"form": {}}}, {}, {"elicitation": {"form": {}}}]


def test_respuesta_en_sse_y_structured_content():
    sse = 'event: message\ndata: {"jsonrpc":"2.0","id":1,"result":{"structuredContent":{"ok":1},"content":[]}}\n\n'
    msg = gmcp._leer(sse.encode(), "text/event-stream")
    assert gmcp._resultado(msg["result"], "x") == {"ok": 1}


def test_errores_claros(google):
    _, resp = google
    resp["delete_event"] = {"error": {"code": -32021, "message": "requires user confirmation"}}
    with pytest.raises(gmcp.Confirmar):
        gmcp.llamar("calendar", "delete_event", {"eventId": "a"}, "tok")
    resp["search_threads"] = urllib.error.HTTPError("u", 403, "x", {}, io.BytesIO(b"PERMISSION_DENIED"))
    with pytest.raises(gmcp.Error, match="AI-powered agent"):
        gmcp.llamar("gmail", "search_threads", {}, "tok")
    assert issubclass(gcal.Caducado, gmcp.Error) and gcal.Error is gmcp.Error


def test_error_jsonrpc_dentro_de_un_400(google):
    _, resp = google
    cuerpo = json.dumps({"jsonrpc": "2.0", "id": 1, "error": {"code": -32021, "message": "requires user confirmation"}})
    resp["get_message"] = urllib.error.HTTPError("u", 400, "x", {}, io.BytesIO(cuerpo.encode()))
    with pytest.raises(gmcp.Confirmar, match="gmcp.py aprobar"):
        correo.gmail_leer("m1")


PREGUNTA = {"resultType": "input_required", "requestState": "{\"elicitationId\":\"e\"}", "inputRequests": {
    "approval_choice": {"method": "elicitation/create", "params": {"mode": "form", "message": "Leer **2 correos**", "requestedSchema": {
        "type": "object", "properties": {"approval_choice": {"type": "string", "title": "Allow personal-os?",
                                                             "enum": ["ALLOW_ONCE", "ALLOW_TOOL_ALWAYS", "DENY_ONCE"],
                                                             "enumNames": ["Allow once", "Always allow this tool", "Don't allow"]}}}}}}}


def test_sin_usuario_delante_no_se_aprueba_nada(google):
    llamadas, resp = google
    resp["search_threads"] = PREGUNTA
    with pytest.raises(gmcp.Confirmar):
        correo.gmail_listar("in:inbox", 5)
    assert llamadas[0][2] == {"query": "in:inbox", "pageSize": 5} and len(llamadas) == 1


def test_lista_vacia_por_politica_avisa(google):
    _, resp = google
    resp["search_threads"] = {"omittedContent": {"omittedReasonCounts": [{"reason": "DATA_PROTECTION_POLICY", "omittedCount": 3}]}}
    with pytest.raises(gmcp.Confirmar, match="aprobar"):
        correo.gmail_listar("in:inbox", 5)


def test_aprobar_reenvia_la_respuesta_elegida(google, monkeypatch, capsys):
    llamadas, resp = google
    vistas = []

    def urlopen_cuerpos(req, timeout=None):
        vistas.append(json.loads(req.data)["params"])
        if "inputResponses" not in vistas[-1]:
            return Resp(json.dumps({"jsonrpc": "2.0", "id": 1, "result": PREGUNTA}))
        return Resp(json.dumps({"jsonrpc": "2.0", "id": 1, "result": {"structuredContent": {"threads": [{"id": "t"}]}}}))
    monkeypatch.setattr(gmcp.urllib.request, "urlopen", urlopen_cuerpos)
    r = gmcp.llamar("gmail", "search_threads", {"query": "in:inbox"}, "tok", gmcp._preguntar_en_terminal("ALLOW_TOOL_ALWAYS"))
    assert r == {"threads": [{"id": "t"}]}
    assert vistas[0]["_meta"]["io.modelcontextprotocol/clientCapabilities"] == {"elicitation": {"form": {}}}
    assert vistas[1]["requestState"] == PREGUNTA["requestState"] and vistas[1]["arguments"] == vistas[0]["arguments"]
    assert vistas[1]["inputResponses"] == {"approval_choice": {"action": "accept", "content": {"approval_choice": "ALLOW_TOOL_ALWAYS"}}}
    assert "Always allow this tool" in capsys.readouterr().out
    # una opción que Google no ofrece no se envía como aprobación
    vistas.clear()
    gmcp.llamar("gmail", "search_threads", {"query": "x"}, "tok", gmcp._preguntar_en_terminal("ALLOW_TODO"))
    assert vistas[1]["inputResponses"] == {"approval_choice": {"action": "cancel"}}


def test_reintenta_los_5xx(google):
    _, resp = google
    veces = []

    def r(args):
        veces.append(1)
        return urllib.error.HTTPError("u", 503, "x", {}, io.BytesIO(b"")) if len(veces) < 3 else {"threads": []}
    resp["search_threads"] = r
    assert correo.gmail_listar("x", 5) == []
    assert len(veces) == 3


# ---------- Gmail ----------

def test_gmail_no_usa_el_endpoint_que_envia(google):
    llamadas, resp = google
    resp["search_threads"] = {"threads": []}
    correo.gmail_listar("in:inbox", 5)
    assert llamadas[0][0] == "https://gmailmcp.googleapis.com/mcp/v1self"


def test_listar_un_correo_por_hilo(google):
    llamadas, resp = google
    resp["search_threads"] = {"threads": [{"id": "t1", "messages": [
        {"id": "m1", "sender": "ana@x.com", "subject": "Hola", "date": "2026-12-03T09:30:00Z",
         "labelIds": ["INBOX", "UNREAD"], "snippet": "Qu&eacute; tal"},
        {"id": "m2", "sender": "yo@x.com", "subject": "Re: Hola", "date": "2026-12-03T10:00:00Z", "labelIds": ["SENT"]}]}]}
    r = correo.gmail_listar("in:inbox newer_than:2d", 80)
    assert llamadas[0][2] == {"query": "in:inbox newer_than:2d", "pageSize": 50}
    assert r == [{"cuenta": "gmail", "id": "m1", "fecha": "2026-12-03 10:30", "de": "ana@x.com", "asunto": "Hola",
                  "sin_leer": True, "extracto": "Qué tal"}]


def test_leer_con_enlaces_y_adjuntos(google):
    llamadas, resp = google
    resp["get_message"] = {"id": "m1", "sender": "rrhh@acme.com", "toRecipients": ["yo@x.com"], "subject": "Verifica",
                           "date": "2026-12-03T09:30:00Z", "plaintextBody": "",
                           "htmlBody": '<p>Pulsa <a href="https://acme.com/v?t=1">aquí</a></p>',
                           "attachments": [{"filename": "cv.pdf"}]}
    r = correo.gmail_leer("m1")
    assert llamadas[0][2] == {"messageId": "m1", "messageFormat": "FULL_CONTENT"}
    assert r["texto"] == "Pulsa aquí" and r["enlaces"] == ["https://acme.com/v?t=1"]
    assert r["adjuntos"] == ["cv.pdf"] and r["para"] == "yo@x.com" and r["fecha"] == "2026-12-03 10:30"


def test_borrador(google):
    llamadas, resp = google
    resp["create_draft"] = {"id": "d1", "threadId": "t1"}
    r = correo.gmail_borrador("Ana <ana@x.com>, bea@y.com", "Asunto", "Hola", responder_a="m1")
    assert llamadas[0][1] == "create_draft"
    assert llamadas[0][2] == {"to": ["ana@x.com", "bea@y.com"], "subject": "Asunto", "body": "Hola",
                              "replyToMessageId": "m1"}
    assert r["ok"] and r["borrador"] == "d1"
    with pytest.raises(correo.Error):
        correo.gmail_borrador("nadie", "a", "b")


def test_ofertas_lee_el_cuerpo_por_mcp(google, monkeypatch):
    import ofertas
    _, resp = google
    resp["search_threads"] = {"threads": [{"id": "t", "messages": [{"id": "m", "sender": "jobalerts-noreply@linkedin.com"}]}]}
    resp["get_message"] = {"id": "m", "plaintextBody": "texto de la alerta"}
    vistos = []
    monkeypatch.setattr(ofertas, "parsear", lambda c: vistos.append(c) or [])
    ofertas._de_gmail(2)
    assert vistos == ["texto de la alerta"]


# ---------- Calendar ----------

def test_agenda(google):
    llamadas, resp = google
    gcal.PROPIOS.write_text(json.dumps({"e2": "2026-12-01"}))
    resp["list_calendars"] = {"calendars": [{"id": "yo@x.com", "summary": "yo@x.com"}]}
    resp["list_events"] = {"events": [
        {"id": "e1", "summary": "Clase", "start": {"dateTime": "2026-12-03T09:00:00+01:00"},
         "end": {"dateTime": "2026-12-03T11:00:00+01:00"}, "status": "confirmed"},
        {"id": "e2", "summary": "Gym", "start": {"date": "2026-12-04"}, "end": {"date": "2026-12-05"}},
        {"id": "e3", "summary": "Anulado", "status": "cancelled", "start": {"date": "2026-12-04"}, "end": {"date": "2026-12-05"}}]}
    ev = gcal.agenda(1, hoy=gcal.date(2026, 12, 3))
    args = llamadas[1][2]
    assert args["startTime"] == "2026-12-03T00:00:00" and args["endTime"] == "2026-12-05T00:00:00"
    assert args["timeZone"] == gcal.TZ.key and args["calendarId"] == "yo@x.com"
    assert [(e["id"], e["inicio"], e["hasta"], e["de_jarvis"]) for e in ev] == [
        ("e1", "09:00", "2026-12-03", False), ("e2", None, "2026-12-04", True)]


def test_crear_apunta_el_evento_y_no_avisa(google, capsys):
    llamadas, resp = google
    resp["create_event"] = {"id": "nuevo", "summary": "Dentista", "htmlLink": "https://cal/x"}
    gcal.crear(Namespace(titulo="Dentista", descripcion=None, lugar="", dia=None,
                         inicio="2026-12-04T17:00", fin="2026-12-04T18:00"))
    args = llamadas[0][2]
    assert args == {"summary": "Dentista", "notificationLevel": "NONE", "startTime": "2026-12-04T17:00:00",
                    "endTime": "2026-12-04T18:00:00", "timeZone": gcal.TZ.key}
    assert "attendees" not in args
    assert "nuevo" in gcal.propios() and json.loads(capsys.readouterr().out)["ok"]
    assert oct(gcal.PROPIOS.stat().st_mode & 0o777) == "0o600"


def test_dia_completo(google):
    llamadas, resp = google
    resp["create_event"] = {"id": "d"}
    gcal.crear(Namespace(titulo="Viaje", descripcion=None, lugar=None, dia="2026-12-24", inicio=None, fin=None))
    a = llamadas[0][2]
    assert a["allDay"] is True and a["startTime"] == "2026-12-24T00:00:00" and a["endTime"] == "2026-12-25T00:00:00"


def test_solo_toca_eventos_propios(google):
    llamadas, resp = google
    with pytest.raises(gcal.Error, match="no lo creó"):
        gcal.mover(Namespace(id="ajeno", dia="2026-12-05", inicio=None, fin=None))
    with pytest.raises(gcal.Error, match="no lo creó"):
        gcal.borrar(Namespace(id="ajeno"))
    assert llamadas == []


def test_mover_y_borrar(google, capsys):
    llamadas, resp = google
    gcal.PROPIOS.write_text(json.dumps({"mio": "2026-12-01"}))
    resp["update_event"] = {"id": "mio"}
    resp["delete_event"] = {}
    gcal.mover(Namespace(id="mio", dia=None, inicio="2026-12-05T10:00", fin="2026-12-05T11:00"))
    assert llamadas[0][2]["eventId"] == "mio" and llamadas[0][2]["notificationLevel"] == "NONE"
    gcal.borrar(Namespace(id="mio"))
    assert llamadas[1][0] == "https://calendarmcp.googleapis.com/mcp/v1"  # delete_event no está en v1self
    assert "mio" not in gcal.propios()


def test_borrar_que_pide_confirmacion_no_olvida_el_evento(google):
    _, resp = google
    gcal.PROPIOS.write_text(json.dumps({"mio": "2026-12-01"}))
    resp["delete_event"] = {"error": {"code": -32021, "message": "requires user confirmation"}}
    with pytest.raises(gcal.Error, match="bórralo tú"):
        gcal.borrar(Namespace(id="mio"))
    assert "mio" in gcal.propios()
