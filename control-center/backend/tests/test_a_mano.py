"""Solicitudes que no se pueden automatizar: «Hazla a mano» trae el CV y la carta a medida, los datos y las respuestas."""
import asyncio

import pytest

from app import db as dbm
from app.core import actions
from app.models import ApplicationRun, JobApplication, TailoredDocs
from app.modules import a_medida as am
from app.modules import applications as ap
from tests.test_a_medida import CARTA, adaptado, poner_maestro
from tests.test_candidaturas import Fake


@pytest.fixture(autouse=True)
def sin_fondo(monkeypatch):
    lanzadas = []
    monkeypatch.setattr(am, "_lanzar", lambda coro: (lanzadas.append(coro.__name__), coro.close()))
    monkeypatch.setattr(ap, "_bombear", lambda: None)
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: (_ for _ in ()).throw(ap.empleo.Error("sin red")))
    monkeypatch.setattr(ap.empleo, "buscar_formulario", lambda *a, **k: None)
    return lanzadas


@pytest.fixture()
def ha(monkeypatch):
    f = Fake()
    monkeypatch.setattr(ap.hostagent, "call", f.call)
    monkeypatch.setattr(ap.hostagent, "call_sync", f.call_sync)
    return f


@pytest.fixture()
def cand(client, auth):
    client.post("/api/v1/me/career/applications", json={"empresa": "Gamma", "puesto": "FDE", "estado": "interés"}, headers=auth)
    d = client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"Experiencia: IA", headers=auth | {"Content-Type": "application/octet-stream"})
    with dbm.session_scope() as s:
        return {"aid": s.query(JobApplication).one().id, "doc": d.json()}


def a_mano(client, auth, cand, monkeypatch, motivo="captcha"):
    """Una solicitud que el agente aborta (pasa a manual)."""
    async def turno(rid, agente, md, nombre, texto, permisos, caps, minutos=20):
        actions.request("candidatura.abortar", {"solicitud": rid, "motivo": motivo}, actor="solicitud")
        return "s"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    r = client.post(f"/api/v1/me/career/applications/{cand['aid']}/runs",
                    json={"url": "https://acme.wd3.myworkdayjobs.com/es/job/1", "documento": cand["doc"]["id"]}, headers=auth)
    rid = r.json()["id"]
    asyncio.run(ap.preparar(rid))
    return rid


def test_sin_maestro_el_kit_trae_el_cv_general_y_los_datos(client, auth, cand, ha, monkeypatch, sin_fondo):
    client.put("/api/v1/me/career/profile", json={"nombre": "Ana", "email": "ana@prueba.es", "pretension": "",
                                                  "idiomas": [{"idioma": "Inglés", "nivel": "C1"}],
                                                  "respuestas": [{"pregunta": "¿Carné?", "respuesta": "Sí", "verificada": True}]}, headers=auth)
    rid = a_mano(client, auth, cand, monkeypatch)
    assert client.get(f"/api/v1/me/career/runs/{rid}").json()["estado"] == "manual"
    assert sin_fondo == []  # sin maestro revisado no se adapta nada
    k = client.get(f"/api/v1/me/career/runs/{rid}/kit").json()
    assert k["formulario"] == "https://acme.wd3.myworkdayjobs.com/es/job/1" and k["cv"]["id"] == cand["doc"]["id"]
    assert k["a_medida"] is None and k["puede_adaptar"] is False and k["cuenta"] is None
    datos = {d["etiqueta"]: d["valor"] for d in k["datos"]}
    assert datos == {"Nombre": "Ana", "Email": "ana@prueba.es", "Idiomas": "Inglés (C1)"}  # lo vacío no sale
    assert k["respuestas"] == [{"pregunta": "¿Carné?", "respuesta": "Sí", "verificada": True}]


def test_con_maestro_revisado_se_encarga_el_cv_a_medida(client, auth, cand, ha, monkeypatch, sin_fondo):
    poner_maestro(client, auth)
    rid = a_mano(client, auth, cand, monkeypatch)
    assert sin_fondo == ["adaptar"]
    k = client.get(f"/api/v1/me/career/runs/{rid}/kit").json()
    assert k["a_medida"]["estado"] == "generando" and k["puede_adaptar"]
    # no se encarga otra si ya hay una
    with dbm.session_scope() as s:
        r = s.get(ApplicationRun, rid)
        ap._a_mano(s, r, "otra vez")
    with dbm.session_scope() as s:
        assert s.query(TailoredDocs).count() == 1


def test_las_respuestas_tipicas_se_verifican(client, auth, cand, monkeypatch):
    poner_maestro(client, auth)
    respuestas = [{"pregunta": "¿Por qué este puesto?", "respuesta": "En Acme lancé 12 integraciones con clientes."},
                  {"pregunta": "Cuéntanos de ti", "respuesta": "Lancé 40 integraciones."}]

    async def turno(rid, agente, md, nombre, texto, permisos, caps, minutos=20):
        actions.request("carrera.adaptacion", {"adaptacion": rid, "idioma": "es", "cv": adaptado(), "carta": CARTA,
                                               "respuestas": respuestas}, actor="adaptador")
        return "s"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    r = client.post(f"/api/v1/me/career/applications/{cand['aid']}/tailor", json={"descripcion": "Necesitamos una ingeniera"}, headers=auth)
    tid = r.json()["id"]
    asyncio.run(am.adaptar(tid))
    t = client.get(f"/api/v1/me/career/tailored/{tid}").json()
    assert t["respuestas"] == respuestas
    assert [a["campo"] for a in t["avisos"]] == ["respuesta «Cuéntanos de ti»"]  # 40 no está en el maestro
    # al editar se conservan si no se mandan, y se vuelven a verificar si se mandan
    r = client.put(f"/api/v1/me/career/tailored/{tid}", json={"cv": adaptado(), "carta": CARTA}, headers=auth)
    assert r.json()["respuestas"] == respuestas
    r = client.put(f"/api/v1/me/career/tailored/{tid}", json={"cv": adaptado(), "carta": CARTA, "respuestas": respuestas[:1]}, headers=auth)
    assert r.json()["avisos"] == [] and len(r.json()["respuestas"]) == 1


def test_ya_la_he_enviado(client, auth, cand, ha, monkeypatch):
    rid = a_mano(client, auth, cand, monkeypatch)
    r = client.post(f"/api/v1/me/career/runs/{rid}/done", headers=auth)
    assert r.status_code == 200 and r.json()["estado"] == "enviada" and r.json()["resultado"]["a_mano"] is True
    with dbm.session_scope() as s:
        app = s.get(JobApplication, cand["aid"])
        assert app.status == "aplicado" and "a mano" in app.next_step
    assert client.post(f"/api/v1/me/career/runs/{rid}/done", headers=auth).status_code == 409


def test_descartada_desde_el_panel_no_pasa_a_manual(client, auth, cand, ha, monkeypatch):
    async def turno(rid, agente, md, nombre, texto, permisos, caps, minutos=20):
        client.post(f"/api/v1/me/career/runs/{rid}/abort", headers=auth)  # el usuario la quita mientras trabaja
        return "s"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    r = client.post(f"/api/v1/me/career/applications/{cand['aid']}/runs",
                    json={"url": "https://boards.greenhouse.io/acme/jobs/1", "documento": cand["doc"]["id"]}, headers=auth)
    asyncio.run(ap.preparar(r.json()["id"]))
    assert client.get(f"/api/v1/me/career/runs/{r.json()['id']}").json()["estado"] == "abortada"
