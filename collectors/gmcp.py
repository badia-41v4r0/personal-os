"""Cliente mínimo de los servidores MCP de Google Workspace (Gmail y Calendar). Solo librería estándar.

Desde el 1/2/2027 Google exige que los agentes de IA usen sus servidores MCP (o su CLI) en vez de la API REST
(https://developers.google.com/workspace/tools-safety). correo.py y gcal.py hablan con Google solo por aquí.

- Streamable HTTP sin estado: cada llamada es un POST JSON-RPC `tools/call`, sin `initialize` ni sesión, con las
  cabeceras `Mcp-Method` y `Mcp-Name` iguales al cuerpo.
- Se usa el endpoint `/mcp/v1self` siempre que se puede: en Gmail no tiene enviar, responder ni reenviar, así que
  «nunca envía» lo garantiza también Google. Solo `delete_event` de Calendar va por `/mcp/v1`.
- En Gmail se declara la capacidad de confirmación (elicitation), porque Google solo respeta las aprobaciones
  permanentes del usuario con los clientes que la declaran (en Calendar no hace falta; ver DECLARAR). Pero solo `gmcp.py aprobar` responde, con el usuario delante: si Google
  pregunta durante el uso normal, la pregunta se queda sin respuesta y aquí se convierte en un error claro.
- Mismo token OAuth que antes (gcal._access_token). El cliente OAuth debe tener marcado «Use this client for an
  AI-powered agent» y el proyecto, activadas las API gmailmcp.googleapis.com y calendarmcp.googleapis.com
  (docs/google-mcp.md).
"""
import itertools
import json
import ssl
import time
import urllib.error
import urllib.request

VERSION = "2026-07-28"
SERVIDORES = {"gmail": "https://gmailmcp.googleapis.com/mcp/v1self",
              "calendar": "https://calendarmcp.googleapis.com/mcp/v1self"}
# Herramientas que no están en /mcp/v1self y van por el endpoint completo
COMPLETO = {("calendar", "delete_event"): "https://calendarmcp.googleapis.com/mcp/v1"}
# Dónde se declara siempre la capacidad de aprobar (Google solo aplica las aprobaciones permanentes del usuario si se
# declara). Probado con una cuenta real (3/12/2026): en Gmail, sin declararla, Google oculta el correo de remitentes
# externos aunque el usuario lo haya aprobado para siempre. En Calendar las lecturas funcionan sin declararla y,
# declarándola, Google pregunta hasta por list_calendars (por un calendario importado); las escrituras sí la necesitan.
DECLARAR = {"gmail": None, "calendar": {"create_event", "update_event", "delete_event"}}  # None: todas
SIN_CONFIRMAR = -32021  # MissingRequiredClientCapability: Google quiere que el usuario lo apruebe
_ids = itertools.count(1)

AYUDA = ("Revisa en Google Cloud Console que estén activadas las API «Gmail MCP» y «Google Calendar MCP» y que tu "
         "cliente OAuth tenga marcado «Use this client for an AI-powered agent» (guía: docs/google-mcp.md).")


class Error(Exception):
    """Fallo hablando con Google (gcal.Error es esta misma clase)."""


class Confirmar(Error):
    """Google exige que el usuario apruebe esta acción en persona: no se puede hacer desde aquí."""


def _leer(cuerpo: bytes, tipo: str) -> dict:
    """La respuesta puede venir como JSON o como eventos SSE (`data: {...}`); devuelve el mensaje JSON-RPC."""
    texto = cuerpo.decode("utf-8", "replace")
    if "text/event-stream" in (tipo or ""):
        ultimo = None
        for linea in texto.splitlines():
            if linea.startswith("data:") and linea[5:].strip():
                msg = json.loads(linea[5:].strip())
                if "result" in msg or "error" in msg:
                    ultimo = msg
        if ultimo is None:
            raise Error("Google no devolvió ninguna respuesta MCP.")
        return ultimo
    return json.loads(texto)


def _resultado(res: dict, herramienta: str):
    """Saca el resultado de `tools/call`: structuredContent o el JSON del primer bloque de texto."""
    if res.get("isError"):
        textos = " ".join(c.get("text", "") for c in res.get("content") or [] if c.get("type") == "text")
        raise Error(f"Google ({herramienta}): {textos[:300] or 'error sin detalle'}")
    if isinstance(res.get("structuredContent"), dict):
        return res["structuredContent"]
    for c in res.get("content") or []:
        if c.get("type") == "text":
            try:
                return json.loads(c["text"])
            except (json.JSONDecodeError, TypeError):
                return {"texto": c["text"]}
    return {}


def _enviar(req, intentos: int = 3) -> dict:
    """POST con reintentos ante cortes de red y errores 5xx (como gcal._abrir)."""
    for i in range(intentos):
        try:
            with urllib.request.urlopen(req, timeout=30) as r:
                return _leer(r.read(), r.headers.get("Content-Type", ""))
        except urllib.error.HTTPError as e:
            if e.code < 500 or i == intentos - 1:
                raise
        except (urllib.error.URLError, ssl.SSLError, ConnectionError, TimeoutError):
            if i == intentos - 1:
                raise
        time.sleep(3 * (i + 1))


PENDIENTE = ("Google pide que apruebes una vez que {asistente} use «{herramienta}» con tu cuenta. En el PC: "
             "python3 collectors/gmcp.py aprobar (eliges tú la respuesta; guía: docs/google-mcp.md).")


def _peticion(url: str, herramienta: str, params: dict, token: str) -> dict:
    cuerpo = {"jsonrpc": "2.0", "id": next(_ids), "method": "tools/call", "params": params}
    req = urllib.request.Request(url, data=json.dumps(cuerpo).encode(), method="POST", headers={
        "Authorization": f"Bearer {token}", "Content-Type": "application/json",
        "Accept": "application/json, text/event-stream", "MCP-Protocol-Version": VERSION,
        # Google enruta por estas cabeceras y exige que coincidan con el cuerpo («Header mismatch» si faltan)
        "Mcp-Method": "tools/call", "Mcp-Name": herramienta})
    try:
        return _enviar(req)
    except urllib.error.HTTPError as e:
        detalle = e.read().decode("utf-8", "replace")
        try:
            msg = json.loads(detalle)  # los errores JSON-RPC (p. ej. -32021) llegan con un 400
            if isinstance(msg, dict) and "error" in msg:
                return msg
        except json.JSONDecodeError:
            pass
        pista = f" {AYUDA}" if e.code in (401, 403) else ""
        raise Error(f"El MCP de Google respondió {e.code}: {detalle[:300]}{pista}")
    except (urllib.error.URLError, TimeoutError, ConnectionError) as e:
        raise Error(f"No se pudo contactar con el MCP de Google: {e}")


def llamar(servidor: str, herramienta: str, args: dict, token: str, preguntar=None):
    """Llama a una herramienta. En Gmail siempre se declara la capacidad de aprobar: Google solo aplica lo que el
    usuario ya aprobó para siempre («Always allow this tool») a los clientes que la declaran (ver DECLARAR). Sin
    `preguntar` (agentes, timers),
    si Google aun así pregunta algo, la pregunta se deja sin responder y se lanza Confirmar. Con
    `preguntar(clave, params) -> respuesta | None` (solo `gmcp.py aprobar`, con el usuario delante) se le enseña la
    pregunta de Google tal cual y se reenvía su respuesta."""
    url = COMPLETO.get((servidor, herramienta)) or SERVIDORES[servidor]
    meta = {"io.modelcontextprotocol/protocolVersion": VERSION,
            "io.modelcontextprotocol/clientInfo": {"name": "personal-os", "version": "1"},
            "io.modelcontextprotocol/clientCapabilities": {"elicitation": {"form": {}}} if preguntar or _declara(servidor, herramienta) else {}}
    params = {"name": herramienta, "arguments": {k: v for k, v in args.items() if v is not None}, "_meta": meta}
    for _ in range(3):  # Google puede encadenar hasta 3 preguntas
        msg = _peticion(url, herramienta, params, token)
        if "error" in msg:
            err = msg["error"] or {}
            if err.get("code") == SIN_CONFIRMAR:
                raise Confirmar(PENDIENTE.format(asistente=_asistente(), herramienta=herramienta))
            texto = str(err.get("message", err))[:300]
            pista = f" {AYUDA}" if any(p in texto.lower() for p in ("permission", "disabled", "ai-powered", "not been used")) else ""
            raise Error(f"El MCP de Google ({servidor}/{herramienta}) dio un error: {texto}{pista}")
        res = msg.get("result") or {}
        if res.get("resultType") != "input_required":
            return _resultado(res, herramienta)
        if not preguntar:
            raise Confirmar(PENDIENTE.format(asistente=_asistente(), herramienta=herramienta))
        respuestas = {}
        for clave, peticion in (res.get("inputRequests") or {}).items():
            eleccion = preguntar(clave, peticion.get("params") or {})
            respuestas[clave] = ({"action": "accept", "content": {clave: eleccion}} if eleccion
                                 else {"action": "cancel"})
        params = {**params, "requestState": res.get("requestState"), "inputResponses": respuestas}
    raise Error("Google siguió pidiendo aprobación tras 3 respuestas.")


def _declara(servidor: str, herramienta: str) -> bool:
    if servidor not in DECLARAR:
        return False
    return DECLARAR[servidor] is None or herramienta in DECLARAR[servidor]


def _asistente() -> str:
    try:
        import ajustes
        return ajustes.asistente()
    except Exception:  # noqa: BLE001  solo es para el texto
        return "el asistente"


# ---------- Aprobar (una vez, con el usuario delante) ----------

def _preguntar_en_terminal(elegida: str | None):
    def preguntar(clave: str, p: dict) -> str | None:
        prop = ((p.get("requestedSchema") or {}).get("properties") or {}).get(clave) or {}
        opciones = list(zip(prop.get("enum") or [], prop.get("enumNames") or prop.get("enum") or []))
        print("\n" + "─" * 70 + f"\nGoogle pregunta: {prop.get('title', '')}\n\n{p.get('message', '')}\n")
        for n, (valor, nombre) in enumerate(opciones, 1):
            print(f"  {n}. {nombre}  ({valor})")
        if elegida:
            if elegida not in dict(opciones):
                print(f"\n«{elegida}» no es una de las opciones: no se aprueba nada.")
                return None
            print(f"\nRespuesta: {elegida}")
            return elegida
        r = input("\nElige un número (Intro = no permitir): ").strip()
        return opciones[int(r) - 1][0] if r.isdigit() and 1 <= int(r) <= len(opciones) else None
    return preguntar


def aprobar(cuenta: str, elegida: str | None) -> None:
    """Hace una lectura de prueba de cada herramienta de Gmail que usa Personal OS, con la capacidad de aprobar
    declarada: si Google pregunta, enseña su pregunta tal cual y envía la respuesta que elijas. No crea nada."""
    import gcal
    token = gcal._access_token(gcal.CUENTAS[cuenta][0])
    preguntar = _preguntar_en_terminal(elegida)
    hilos = llamar("gmail", "search_threads", {"query": "in:inbox", "pageSize": 1}, token, preguntar)
    print(f"\nsearch_threads: {'ok' if hilos.get('threads') else 'sin correos visibles'}")
    ids = llamar("gmail", "search_threads", {"query": "in:inbox", "pageSize": 1, "view": "THREAD_VIEW_IDS_ONLY"}, token)
    if ids.get("threads"):
        llamar("gmail", "get_message", {"messageId": ids["threads"][0]["id"], "messageFormat": "MINIMAL"}, token, preguntar)
        print("get_message: ok")
    print("\nListo. Si elegiste «Always allow this tool», Personal OS ya puede leer tu correo sin preguntar.")


def aprobar_calendario(elegida: str | None) -> None:
    """Prueba completa de escritura con el usuario delante: crea un evento de prueba mañana, lo mueve media hora y lo
    borra. En cada paso Google puede preguntar y el usuario elige (borrar solo admite «una vez»)."""
    import gcal
    from datetime import datetime, timedelta
    token = gcal._access_token()
    preguntar = _preguntar_en_terminal(elegida)
    dia = (datetime.now(gcal.TZ) + timedelta(days=1)).date().isoformat()
    base = {"notificationLevel": "NONE", "timeZone": gcal.TZ.key}
    e = llamar("calendar", "create_event", {"summary": "Prueba de Personal OS (se borra sola)", **base,
                                            "startTime": f"{dia}T07:00:00", "endTime": f"{dia}T07:15:00"}, token, preguntar)
    if not e.get("id"):
        raise Error(f"Google no devolvió el evento: {str(e)[:150]}")
    print(f"\ncreate_event: ok ({e.get('htmlLink', e['id'])})")
    try:
        llamar("calendar", "update_event", {"eventId": e["id"], **base, "startTime": f"{dia}T07:30:00",
                                            "endTime": f"{dia}T07:45:00"}, token, preguntar)
        print("update_event: ok")
    finally:
        try:
            llamar("calendar", "delete_event", {"eventId": e["id"], "notificationLevel": "NONE"}, token, preguntar)
            print("delete_event: ok (evento de prueba borrado)")
        except Error as err:
            print(f"delete_event: no se ha borrado ({err}). Bórralo tú en Google Calendar: «Prueba de Personal OS», {dia}.")
    print("\nListo. Si elegiste «Always allow this tool», Personal OS ya puede crear y mover sus eventos sin preguntar.")


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser(description="Aprobar en Google que Personal OS lea tu Gmail por MCP")
    sub = ap.add_subparsers(dest="cmd", required=True)
    a = sub.add_parser("aprobar")
    a.add_argument("--cuenta", choices=["personal", "secundaria"], default="personal")
    a.add_argument("--respuesta", help="sin terminal interactiva: la opción a enviar (p. ej. ALLOW_TOOL_ALWAYS)")
    a.add_argument("--calendario", action="store_true",
                   help="aprobar el calendario: crea un evento de prueba mañana, lo mueve y lo borra")
    x = ap.parse_args()
    try:
        aprobar_calendario(x.respuesta) if x.calendario else aprobar(x.cuenta, x.respuesta)
    except Error as e:
        print(f"No se ha aprobado: {e}")
        raise SystemExit(1)
