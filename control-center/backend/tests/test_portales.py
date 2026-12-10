"""Cuentas en portales de empleo: solo con permiso, correo de verificación acotado y todo lo guardado a la vista."""
import asyncio
import json

import pytest

from app import db as dbm
from app.core import actions
from app.models import ApplicationRun, ChatSession
from app.modules import applications as ap
from tests.test_candidaturas import Fake

WD = "https://acme.wd3.myworkdayjobs.com/es/job/Barcelona/FDE_1"


@pytest.fixture(autouse=True)
def sin_fondo(monkeypatch):
    monkeypatch.setattr(ap, "_bombear", lambda: None)
    monkeypatch.setattr(ap.empleo, "buscar_formulario", lambda *a, **k: None)


@pytest.fixture()
def ha(monkeypatch):
    f = Fake()
    f.pasos = []
    orig = f.call_sync

    def call_sync(path, method="GET", json=None, timeout=15):
        if path.endswith("/form/pasos"):
            f.calls.append((path, json))
            return f.pasos
        if path == "/v1/portales":
            return [{"portal": "acme.wd3.myworkdayjobs.com", "email": "ana@prueba.es", "creada": "2026-11-27"}]
        r = orig(path, method, json, timeout)
        return r | {"url": WD + "/review"} if path.endswith("/form/fields") else r  # el formulario está en el portal
    monkeypatch.setattr(ap.hostagent, "call", f.call)
    monkeypatch.setattr(ap.hostagent, "call_sync", call_sync)
    return f


@pytest.fixture()
def cand(client, auth):
    client.post("/api/v1/me/career/applications", json={"empresa": "Acme", "puesto": "FDE", "estado": "interés"}, headers=auth)
    d = client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"Experiencia: IA", headers=auth | {"Content-Type": "application/octet-stream"})
    with dbm.session_scope() as s:
        from app.models import JobApplication
        return {"aid": s.query(JobApplication).one().id, "doc": d.json()}


def perfil(client, auth, **kw):
    r = client.put("/api/v1/me/career/profile", json={"nombre": "Ana", "email": "ana@prueba.es", **kw}, headers=auth)
    assert r.status_code == 200, r.text


def lanzar(client, auth, cand, monkeypatch, hace=None):
    vistos = {}

    async def turno(sid, run_id, text):
        rid = text.split("`")[1]
        vistos["texto"] = text
        (hace or (lambda rid: actions.request("candidatura.preparada", {"solicitud": rid, "campos": ["f1"], "boton": "b1"},
                                              actor="solicitud")))(rid)
    from app import sessions
    monkeypatch.setattr(sessions, "_run", turno)
    r = client.post(f"/api/v1/me/career/applications/{cand['aid']}/runs", json={"url": WD, "documento": cand["doc"]["id"]}, headers=auth)
    rid = r.json()["id"]
    asyncio.run(ap.preparar(rid))
    with dbm.session_scope() as s:
        run = s.get(ApplicationRun, rid)
        vistos["permisos"] = s.get(ChatSession, run.session_id).permissions if run.session_id else {}
    return rid, vistos


def test_workday_abre_sus_dominios_de_recursos():
    d = ap.dominios(WD)
    assert d[0] == "myworkdayjobs.com" and {"myworkdaycdn.com", "myworkday.com"} <= set(d)


def test_sin_permiso_no_se_pasan_cuentas(client, auth, cand, ha, monkeypatch):
    perfil(client, auth)
    _, v = lanzar(client, auth, cand, monkeypatch)
    assert v["permisos"]["vc"]["cuentas"] is None and "**no** permite" in v["texto"]
    assert v["permisos"]["minutes"] == ap.MINUTOS_AGENTE


def test_con_permiso_el_agente_puede_crear_la_cuenta(client, auth, cand, ha, monkeypatch):
    perfil(client, auth, crear_cuentas=True)
    _, v = lanzar(client, auth, cand, monkeypatch)
    assert v["permisos"]["vc"]["cuentas"] == {"email": "ana@prueba.es"} and "**permite**" in v["texto"]
    assert v["permisos"]["minutes"] == ap.MINUTOS_CON_CUENTA and "candidatura.correo" in v["permisos"]["pos"]["capabilities"]


def test_una_pagina_guardada_con_un_dato_sensible_no_se_ofrece(client, auth, cand, ha, monkeypatch):
    perfil(client, auth, crear_cuentas=True)
    ha.pasos = [{"url": WD, "titulo": "Datos", "boton": "Next", "campos": [{"etiqueta": "Número de pasaporte", "valor": "X123"}]}]
    rid, _ = lanzar(client, auth, cand, monkeypatch)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "fallida" and "pasaporte" in run["error"]


def test_la_revision_ensena_las_paginas_guardadas(client, auth, cand, ha, monkeypatch):
    perfil(client, auth, crear_cuentas=True)
    ha.pasos = [{"url": WD + "/login", "titulo": "Crear cuenta", "boton": "Create Account",  # la contraseña, oculta: no es «sensible»
                 "campos": [{"etiqueta": "Email", "valor": "ana@prueba.es"}, {"etiqueta": "Password", "valor": "********"}]},
                {"url": WD, "titulo": "Mis datos", "boton": "Next", "campos": [{"etiqueta": "Nombre", "valor": "Ana"}]}]
    rid, _ = lanzar(client, auth, cand, monkeypatch)
    run = client.get(f"/api/v1/me/career/runs/{rid}").json()
    assert run["estado"] == "listo_para_revisar", run["error"]
    assert [p["boton"] for p in run["revision"]["pasos"]] == ["Create Account", "Next"]
    assert run["revision"]["pasos"][1]["campos"] == [{"etiqueta": "Nombre", "valor": "Ana"}]


def test_correo_de_verificacion_solo_enlaces_del_portal(client, auth, cand, ha, monkeypatch):
    perfil(client, auth, crear_cuentas=True)
    llamadas = []

    def cli(script, *args):
        llamadas.append(args)
        if args[0] == "buscar":
            return json.dumps({"correos": [{"id": "m1"}, {"id": "m2"}]})
        if "--id=m1" in args:
            return json.dumps({"asunto": "Verify your Acme account", "texto": "Your verification code: 482913",
                               "enlaces": ["https://acme.wd3.myworkdayjobs.com/activate/abc", "https://evil.com/x"]})
        return json.dumps({"asunto": "Oferta de pizza", "texto": "Código 1234", "enlaces": ["https://pizza.com"]})
    from app.modules import agent_caps
    monkeypatch.setattr(agent_caps, "cli", cli)
    monkeypatch.setattr(ap.time, "sleep", lambda s: None)
    salida = {}

    def hace(rid):
        salida["r"] = actions.request("candidatura.correo", {"solicitud": rid}, actor="solicitud")
    lanzar(client, auth, cand, monkeypatch, hace)
    r = salida["r"]
    assert r["status"] == "done", r
    assert r["result"]["correos"] == [{"asunto": "Verify your Acme account", "enlaces": ["https://acme.wd3.myworkdayjobs.com/activate/abc"],
                                       "codigos": ["482913"]}]
    assert llamadas[0][-1].startswith("--q=after:")


def test_correo_sin_permiso_falla(client, auth, cand, ha, monkeypatch):
    perfil(client, auth)
    salida = {}
    lanzar(client, auth, cand, monkeypatch, lambda rid: salida.update(r=actions.request("candidatura.correo", {"solicitud": rid}, actor="solicitud")))
    assert salida["r"]["status"] == "failed" and "no ha permitido" in salida["r"]["error"]


def test_el_kit_dice_que_hay_cuenta(client, auth, cand, ha, monkeypatch):
    perfil(client, auth)
    rid, _ = lanzar(client, auth, cand, monkeypatch,
                    lambda rid: actions.request("candidatura.abortar", {"solicitud": rid, "motivo": "captcha"}, actor="solicitud"))
    k = client.get(f"/api/v1/me/career/runs/{rid}/kit").json()
    assert k["cuenta"] == {"portal": "acme.wd3.myworkdayjobs.com", "email": "ana@prueba.es"}


def test_ver_y_olvidar_cuentas(client, auth, monkeypatch):
    pedidas = []

    def call_sync(path, method="GET", json=None, timeout=15):
        pedidas.append((method, path))
        return {"portal": "acme.wd3.myworkdayjobs.com", "email": "a@b.es", "password": "x"} if "revelar" in path else {"olvidada": "x"}
    monkeypatch.setattr(ap.hostagent, "call_sync", call_sync)
    assert client.post("/api/v1/me/career/portals/acme.wd3.myworkdayjobs.com/reveal", headers=auth).json()["password"] == "x"
    assert client.delete("/api/v1/me/career/portals/acme.wd3.myworkdayjobs.com", headers=auth).status_code == 200
    assert client.post("/api/v1/me/career/portals/..%2Fvc/reveal", headers=auth).status_code in (404, 405, 422)
    assert client.post("/api/v1/me/career/portals/localhost/reveal", headers=auth).status_code == 422
    assert pedidas == [("POST", "/v1/portales/acme.wd3.myworkdayjobs.com/revelar"), ("DELETE", "/v1/portales/acme.wd3.myworkdayjobs.com")]
    from app.models import AuditLog
    with dbm.session_scope() as s:
        assert s.query(AuditLog).filter(AuditLog.action == "career.portal.reveal").count() == 1
