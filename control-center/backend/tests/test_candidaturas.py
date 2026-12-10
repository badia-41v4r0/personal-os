"""Candidaturas con agente: nada se envía sin aprobación, y lo que se envía es exactamente lo aprobado."""
import asyncio
import base64
from datetime import date, timedelta

import pytest

from app import db as dbm
from app import sessions
from app.core import actions
from app.models import Action, ApplicationRun, JobApplication
from app.modules import applications as ap

PNG = base64.b64encode(b"\x89PNG fake").decode()
CAMPOS = [{"ref": "f1", "tipo": "text", "nombre": "name", "etiqueta": "Nombre", "valor": "Ana Prueba", "obligatorio": True},
          {"ref": "f2", "tipo": "email", "nombre": "email", "etiqueta": "Email", "valor": "a@b.c", "obligatorio": True},
          {"ref": "f3", "tipo": "file", "nombre": "cv", "etiqueta": "CV", "valor": ["cv.txt"], "obligatorio": True}]


class Fake:
    def __init__(self):
        self.calls, self.campos, self.bloqueos, self.enviar = [], [dict(c) for c in CAMPOS], [], True

    async def call(self, path, params=None, method="GET", json=None, timeout=15):
        self.calls.append((path, json))
        return {"ok": True}

    def call_sync(self, path, method="GET", json=None, timeout=15):
        self.calls.append((path, json))
        if path.endswith("/form/fields"):
            return {"url": "https://boards.greenhouse.io/acme/jobs/1", "titulo": "Apply", "campos": self.campos,
                    "botones": [{"ref": "b1", "texto": "Submit application", "tipo": "submit"}], "bloqueos": self.bloqueos}
        if path.endswith("/screenshot"):
            return {"png_base64": PNG}
        if path.endswith("/form/submit"):
            iguales = all(next((c["valor"] for c in self.campos if c["ref"] == k), object()) == v for k, v in json["esperado"].items())
            if not (self.enviar and iguales):
                return {"enviado": False, "motivo": "El formulario no es el que se aprobó"}
            return {"enviado": True, "url": "https://boards.greenhouse.io/acme/jobs/1/confirmation", "titulo": "Thanks", "texto": "Thank you"}
        return {"ok": True}


@pytest.fixture(autouse=True)
def sin_red(monkeypatch):
    """Nada sale a internet: la ficha de LinkedIn y los tableros los pone cada prueba."""
    def ficha(jid):
        raise ap.empleo.Error("sin red en las pruebas")
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", ficha)
    monkeypatch.setattr(ap.empleo, "buscar_formulario", lambda *a, **k: None)


@pytest.fixture(autouse=True)
def sin_bomba_de_fondo(monkeypatch):
    """El cliente de pruebas arranca el bucle de eventos: sin esto la cola prepararía en segundo plano a la vez que la
    prueba. Las pruebas llaman a `ap.preparar` o `ap._bomba` ellas mismas."""
    monkeypatch.setattr(ap, "_bombear", lambda: None)


@pytest.fixture()
def ha(monkeypatch):
    f = Fake()
    monkeypatch.setattr(ap.hostagent, "call", f.call)
    monkeypatch.setattr(ap.hostagent, "call_sync", f.call_sync)
    return f


@pytest.fixture()
def agente(monkeypatch):
    """El turno del agente: rellena y llama a candidatura.preparada (o lo que diga la prueba)."""
    hace = {"accion": "preparada"}

    async def turno(sid, run_id, text):
        rid = text.split("`")[1]
        if "Oferta vista en" in text:  # el localizador
            hace.setdefault("localizador", []).append(text)
            loc = hace.get("localizar")
            if loc == "abortar":
                actions.request("candidatura.abortar", {"solicitud": rid, "motivo": "pide cuenta de Workday"}, actor="localizador")
            elif loc:
                hace["localizada"] = actions.request("candidatura.localizada", {"solicitud": rid, "url": loc, "notas": "web"},
                                                     actor="localizador")
            return
        if hace["accion"] == "preparada":
            r = actions.request("candidatura.preparada", {"solicitud": rid, "campos": ["f1", "f2", "f3"], "boton": "b1", "notas": "todo"},
                                actor="solicitud")
        elif hace["accion"] == "abortar":
            r = actions.request("candidatura.abortar", {"solicitud": rid, "motivo": "captcha"}, actor="solicitud")
        else:
            return
        assert r["status"] == "done", r
    monkeypatch.setattr(sessions, "_run", turno)
    return hace


@pytest.fixture()
def cand(client, auth):
    r = client.post("/api/v1/me/career/applications", json={"empresa": "Acme", "puesto": "FDE", "estado": "interés"}, headers=auth)
    assert r.status_code < 300, r.text
    d = client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"Experiencia: IA", headers=auth | {"Content-Type": "application/octet-stream"})
    assert d.status_code == 200, d.text
    with dbm.session_scope() as s:
        aid = s.query(JobApplication).one().id
    return {"aid": aid, "doc": d.json()}


def crear(client, auth, cand, url="https://boards.greenhouse.io/acme/jobs/1"):
    return client.post(f"/api/v1/me/career/applications/{cand['aid']}/runs", json={"url": url, "documento": cand["doc"]["id"]}, headers=auth)


def preparar(client, auth, cand):
    r = crear(client, auth, cand)
    assert r.status_code == 200, r.text
    rid = r.json()["id"]
    asyncio.run(ap.preparar(rid))
    return rid


def test_perfil_siempre_conserva_lo_basico_de_nunca_rellenar(client, auth):
    r = client.put("/api/v1/me/career/profile", json={"nombre": "Ana", "nunca_rellenar": ["matrícula"]}, headers=auth)
    assert r.status_code == 200 and set(ap.NUNCA) <= set(r.json()["nunca_rellenar"]) and "matrícula" in r.json()["nunca_rellenar"]
    assert client.get("/api/v1/me/career/profile").json()["nombre"] == "Ana"


def test_documento_sin_duplicar(client, auth, cand):
    d = client.post("/api/v1/me/career/documents?nombre=otro.txt", content=b"Experiencia: IA", headers=auth | {"Content-Type": "application/octet-stream"})
    assert d.json()["repetido"] is True and len(client.get("/api/v1/me/career/documents").json()) == 1
    assert client.post("/api/v1/me/career/documents?nombre=virus.exe", content=b"x", headers=auth).status_code == 422


@pytest.mark.parametrize("url", ["http://acme.com/jobs", "https://user@acme.com/jobs", "ftp://acme.com/jobs/12345"])
def test_solo_https(client, auth, cand, url):
    assert crear(client, auth, cand, url).status_code == 422


def test_flujo_completo_solo_se_envia_tras_aprobar(client, auth, cand, ha, agente):
    rid = preparar(client, auth, cand)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "listo_para_revisar" and run["dominios"][0] == "greenhouse.io"
    assert not any(p.endswith("/form/submit") for p, _ in ha.calls)  # nada enviado aún
    a = run["accion"]
    with dbm.session_scope() as s:
        act = s.get(Action, a["id"])
        assert act.level == 3 and act.status == "pending" and act.payload["esperado"]["f1"] == "Ana Prueba"
        assert act.payload["documento"]["sha256"] == cand["doc"]["sha256"] and act.payload["boton"] == "b1"
    # aprobar
    r = client.post(f"/api/v1/actions/{a['id']}/decide", json={"aprobar": True, "hash": a["hash"]}, headers=auth)
    assert r.status_code == 200, r.text
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "enviada" and run["resultado"]["titulo"] == "Thanks"
    with dbm.session_scope() as s:
        app = s.get(JobApplication, cand["aid"])
        assert app.status == "aplicado" and app.follow_up == (date.today() + timedelta(days=7)).isoformat()
    assert client.get(f"/api/v1/me/career/runs/{rid}/screenshot/0").status_code == 200


def test_si_el_formulario_cambia_no_se_envia(client, auth, cand, ha, agente):
    rid = preparar(client, auth, cand)
    a = client.get(f"/api/v1/me/career/runs/{rid}").json()["accion"]
    ha.campos[1]["valor"] = "otro@correo.com"  # alguien (la página) lo cambió tras la revisión
    client.post(f"/api/v1/actions/{a['id']}/decide", json={"aprobar": True, "hash": a["hash"]}, headers=auth)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "fallida" and "No se ha enviado" in run["error"]
    with dbm.session_scope() as s:
        assert s.get(JobApplication, cand["aid"]).status == "interés" and s.get(Action, a["id"]).status == "failed"


def test_rechazar_cierra_la_solicitud(client, auth, cand, ha, agente):
    rid = preparar(client, auth, cand)
    a = client.get(f"/api/v1/me/career/runs/{rid}").json()["accion"]
    client.post(f"/api/v1/actions/{a['id']}/decide", json={"aprobar": False, "hash": a["hash"]}, headers=auth)
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "rechazada"
    assert any(p.endswith("/lifecycle/remove") for p, _ in ha.calls) and not any(p.endswith("/form/submit") for p, _ in ha.calls)


def test_captcha_pasa_a_manual(client, auth, cand, ha, agente):
    ha.bloqueos = ["captcha"]
    rid = preparar(client, auth, cand)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "manual" and "captcha" in run["error"] and run["accion"] is None


def test_un_campo_sensible_con_valor_no_se_ofrece(client, auth, cand, ha, agente):
    ha.campos.append({"ref": "f4", "tipo": "text", "nombre": "dni", "etiqueta": "DNI", "valor": "12345678Z"})
    rid = preparar(client, auth, cand)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "fallida" and "nunca rellenar" in run["error"]


def test_el_agente_aborta(client, auth, cand, ha, agente):
    agente["accion"] = "abortar"
    rid = preparar(client, auth, cand)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "manual" and run["error"] == "captcha"


def test_si_el_agente_no_termina_falla(client, auth, cand, ha, agente):
    agente["accion"] = "nada"
    rid = preparar(client, auth, cand)
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "fallida"


def otra_candidatura(client, auth, empresa="Beta"):
    r = client.post("/api/v1/me/career/applications", json={"empresa": empresa, "puesto": "SE", "estado": "interés"}, headers=auth)
    with dbm.session_scope() as s:
        return s.query(JobApplication).filter_by(company=empresa).one().id


def test_varias_en_cola_pero_no_dos_de_la_misma(client, auth, cand, ha):
    a = crear(client, auth, cand)
    assert a.status_code == 200 and a.json()["estado"] == "en_cola" and a.json()["posicion"] == 1
    assert crear(client, auth, cand).status_code == 409  # la misma candidatura: ya tiene una
    otra = {"aid": otra_candidatura(client, auth), "doc": cand["doc"]}
    b = crear(client, auth, otra)
    assert b.status_code == 200 and b.json()["posicion"] == 2


def test_la_solicitud_queda_guardada_antes_de_lanzarla(client, auth, cand, ha, monkeypatch):
    """El bug del atasco: la tarea de fondo arrancaba antes de que la solicitud existiera en la base."""
    vista = {}

    def bombear():
        with dbm.session_scope() as s:  # otra sesión, como la de la tarea de fondo
            vista["estado"] = [r.status for r in s.query(ApplicationRun)]
    monkeypatch.setattr(ap, "_bombear", bombear)
    assert crear(client, auth, cand).status_code == 200
    assert vista["estado"] == ["en_cola"]


def test_la_bomba_prepara_toda_la_cola_en_orden(client, auth, cand, ha, agente, monkeypatch):
    ids = [crear(client, auth, cand).json()["id"]]
    for e in ("Beta", "Gamma"):
        ids.append(crear(client, auth, {"aid": otra_candidatura(client, auth, e), "doc": cand["doc"]}).json()["id"])
    monkeypatch.setattr(ap, "MAX_LISTAS", 2)
    asyncio.run(ap._bomba())
    estados = [client.get(f"/api/v1/me/career/runs/{i}").json()["estado"] for i in ids]
    assert estados == ["listo_para_revisar", "listo_para_revisar", "en_cola"]  # la tercera espera hueco
    a = client.get(f"/api/v1/me/career/runs/{ids[0]}").json()["accion"]
    client.post(f"/api/v1/actions/{a['id']}/decide", json={"aprobar": False, "hash": a["hash"]}, headers=auth)
    asyncio.run(ap._bomba())  # al rechazar la primera queda hueco
    assert client.get(f"/api/v1/me/career/runs/{ids[2]}").json()["estado"] == "listo_para_revisar"


def test_recuperar_reintenta_las_cortadas_y_luego_falla(client, auth, cand, ha):
    rid = crear(client, auth, cand).json()["id"]
    with dbm.session_scope() as s:
        r = s.get(ApplicationRun, rid)
        r.status, r.vc_id, r.payload = "preparando", "vc-1", {"intentos": 1}
    ap.recuperar()
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "en_cola"
    assert any(p.endswith("/vc-1/lifecycle/remove") for p, _ in ha.calls)
    with dbm.session_scope() as s:
        r = s.get(ApplicationRun, rid)
        r.status, r.payload = "verificando", {"intentos": 2}
    ap.recuperar()
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "fallida"


def test_un_error_inesperado_no_la_deja_a_medias(client, auth, cand, ha, monkeypatch):
    rid = crear(client, auth, cand).json()["id"]

    async def roto(sid, run_id, text):
        raise KeyError("x")
    monkeypatch.setattr(ap, "_prompt", lambda *a: (_ for _ in ()).throw(RuntimeError("perfil roto")))
    asyncio.run(ap.preparar(rid))
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "fallida" and "perfil roto" in run["error"]
    asyncio.run(ap.preparar("no-existe"))  # tampoco revienta


def test_el_nivel_de_enviar_no_se_puede_bajar(client, auth):
    r = client.put("/api/v1/actions/capabilities/candidatura.aplicar", json={"nivel": 1}, headers=auth)
    assert r.status_code == 409
    assert actions.REGISTRY["candidatura.aplicar"].level == 3


def test_el_agente_no_puede_pedir_el_envio_por_su_cuenta(client):
    # aunque lo pidiera con su credencial, es nivel 3: queda pendiente de Ana y su solicitud no está lista
    r = actions.request("candidatura.aplicar", {"solicitud": "x", "boton": "b1", "esperado": {}}, actor="solicitud")
    assert r["status"] == "pending"


def test_preparada_solo_con_referencias_validas(client, auth, cand, ha):
    rid = crear(client, auth, cand).json()["id"]
    with dbm.session_scope() as s:
        s.get(ApplicationRun, rid).status = "preparando"
    r = actions.request("candidatura.preparada", {"solicitud": rid, "campos": ["f1"], "boton": "javascript:alert(1)"}, actor="solicitud")
    assert r["status"] == "failed"


def test_borrar_candidatura(client, auth, cand, ha):
    rid = crear(client, auth, cand).json()["id"]
    assert client.delete(f"/api/v1/me/career/applications/{cand['aid']}", headers=auth).status_code == 409  # solicitud en marcha
    client.post(f"/api/v1/me/career/runs/{rid}/abort", headers=auth)
    assert client.delete(f"/api/v1/me/career/applications/{cand['aid']}", headers=auth).status_code == 200
    with dbm.session_scope() as s:
        assert s.get(JobApplication, cand["aid"]) is None and s.get(ApplicationRun, rid) is None
    assert client.delete(f"/api/v1/me/career/applications/{cand['aid']}", headers=auth).status_code == 404


LINKEDIN = "https://www.linkedin.com/jobs/view/4425332643/"


def ficha(externa=True, cerrada=False):
    return {"id": "4425332643", "titulo": "Forward Deployed Engineer", "empresa": "Acme", "lugar": "Barcelona",
            "descripcion": "Python y clientes", "criterios": [], "externa": externa, "cerrada": cerrada, "modalidad": "híbrido",
            "enlace": LINKEDIN}


def test_solicitud_sencilla_de_linkedin_pasa_a_manual_sin_ordenador(client, auth, cand, ha, agente, monkeypatch):
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: ficha(externa=False))
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "manual" and "Solicitud sencilla" in run["error"]
    assert not any(p == "/v1/vc/create" for p, _ in ha.calls)


def test_oferta_cerrada_pasa_a_manual(client, auth, cand, ha, agente, monkeypatch):
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: ficha(cerrada=True))
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "manual"


def test_linkedin_externa_se_encuentra_en_el_tablero_y_sigue(client, auth, cand, ha, agente, monkeypatch):
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: ficha())
    buscadas = []

    def buscar(empresa, titulo, lugar=""):
        buscadas.append((empresa, titulo, lugar))
        return {"ats": "greenhouse", "enlace": "https://boards.greenhouse.io/acme/jobs/1", "confianza": 0.95, "titulo": titulo}
    monkeypatch.setattr(ap.empleo, "buscar_formulario", buscar)
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert buscadas == [("Acme", "Forward Deployed Engineer", "Barcelona")]
    assert run["estado"] == "listo_para_revisar" and run["url"] == "https://boards.greenhouse.io/acme/jobs/1"
    assert run["dominios"][0] == "greenhouse.io" and "localizador" not in agente  # sin IA
    create = next(j for p, j in ha.calls if p == "/v1/vc/create")
    assert "linkedin.com" not in create["egress_allow"] and create["egress_allow"][0] == "greenhouse.io"
    with dbm.session_scope() as s:
        r = s.get(ApplicationRun, rid)
        assert r.payload["localizado"]["desde"] == LINKEDIN and r.payload["oferta"]["descripcion"] == "Python y clientes"


def test_si_no_esta_en_un_tablero_lo_busca_el_agente(client, auth, cand, ha, agente, monkeypatch):
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: ficha())
    agente["localizar"] = "https://boards.greenhouse.io/acme/jobs/1"
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert len(agente["localizador"]) == 1 and "Forward Deployed Engineer" in agente["localizador"][0]
    assert run["estado"] == "listo_para_revisar" and run["dominios"][0] == "greenhouse.io"


def test_el_localizador_no_puede_dar_un_portal_con_cuenta(client, auth, cand, ha, agente, monkeypatch):
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: ficha())
    agente["localizar"] = "https://www.infojobs.net/barcelona/fde/of-i123"
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    assert agente["localizada"]["status"] == "failed"
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "manual" and not any(p == "/v1/vc/create" for p, _ in ha.calls)


def test_si_el_localizador_aborta_pasa_a_manual(client, auth, cand, ha, agente, monkeypatch):
    agente["localizar"] = "abortar"  # además, sin ficha (LinkedIn no respondió): busca con los datos de la candidatura
    rid = crear(client, auth, cand, LINKEDIN).json()["id"]
    asyncio.run(ap.preparar(rid))
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "manual" and "Workday" in run["error"] and "Acme" in agente["localizador"][0]


@pytest.mark.parametrize("url", ["https://www.infojobs.net/barcelona/fde/of-i123", "https://es.indeed.com/viewjob?jk=1",
                                 "https://www.linkedin.com/company/acme/"])
def test_portales_con_cuenta_se_rechazan_al_pedirla(client, auth, cand, url):
    r = crear(client, auth, cand, url)
    assert r.status_code == 422 and "cuenta" in r.json()["detail"]


def test_las_instrucciones_del_agente_se_rellenan():
    assert "{{" not in ap._instrucciones(ap.AGENTE) and "{{" not in ap._instrucciones(ap.LOCALIZADOR)
