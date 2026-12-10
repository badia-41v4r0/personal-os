"""CV y carta a medida: nada que no salga del CV maestro pasa sin aviso, y lo aprobado es lo que se adjunta."""
import asyncio
import copy
import json
import shutil
from datetime import date, datetime, timedelta

import pytest

from app import db as dbm
from app.core import actions
from app.models import ApplicationRun, CareerDocument, JobApplication, MasterCV, TailoredDocs
from app.modules import a_medida as am
from app.modules import applications as ap

MAESTRO = {
    "nombre": "Ana Prueba", "titular": "Ingeniera de soluciones", "resumen": "Ingeniera con clientes.",
    "contacto": {"email": "ana@prueba.es", "telefono": "600000000", "ciudad": "Barcelona", "enlaces": []},
    "experiencia": [
        {"empresa": "Acme", "puesto": "Solutions Engineer", "lugar": "Barcelona", "inicio": "03/2022", "fin": "",
         "logros": ["Lancé 12 integraciones con clientes", "Reduje un 30 % el tiempo de puesta en marcha"]},
        {"empresa": "Beta", "puesto": "Analista", "lugar": "Madrid", "inicio": "2019", "fin": "2022", "logros": ["Informes en Python"]},
    ],
    "formacion": [{"centro": "UPC", "titulo": "Ingeniería Informática", "inicio": "2014", "fin": "2018", "detalle": ""}],
    "proyectos": [], "habilidades": ["Python", "SQL", "APIs REST"], "idiomas": [{"idioma": "Inglés", "nivel": "C1"}],
    "certificaciones": ["AWS Solutions Architect"],
}


def adaptado(**cambios):
    cv = copy.deepcopy(MAESTRO)
    cv["resumen"] = "Ingeniera de soluciones con 12 integraciones lanzadas."
    cv["experiencia"] = cv["experiencia"][:1]
    for k, v in cambios.items():
        cv[k] = v
    return cv


CARTA = "Hola:\n\nMe interesa Gamma. En Acme lancé 12 integraciones.\n\nUn saludo,\nAna"


@pytest.fixture(autouse=True)
def sin_tareas_de_fondo(monkeypatch):
    """El cliente de pruebas arranca el bucle: las pruebas llaman a las tareas ellas mismas."""
    monkeypatch.setattr(am, "_lanzar", lambda coro: coro.close())
    monkeypatch.setattr(ap, "_bombear", lambda: None)
    monkeypatch.setattr(ap.empleo, "ficha_linkedin", lambda jid: (_ for _ in ()).throw(ap.empleo.Error("sin red")))


@pytest.fixture()
def agente(monkeypatch):
    """El adaptador: entrega lo que diga la prueba."""
    entrega = {"cv": adaptado(), "carta": CARTA, "idioma": "es"}

    async def turno(rid, agente_, md, nombre, texto, permisos, caps, minutos=20):
        entrega["texto"] = texto
        if entrega.get("nada"):
            return "s"
        r = actions.request("carrera.adaptacion", {"adaptacion": rid, "idioma": entrega["idioma"], "cv": entrega["cv"],
                                                   "carta": entrega["carta"]}, actor="adaptador")
        entrega["respuesta"] = r
        return "s"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    return entrega


@pytest.fixture()
def cand(client, auth):
    client.post("/api/v1/me/career/applications", json={"empresa": "Gamma", "puesto": "FDE", "estado": "interés"}, headers=auth)
    with dbm.session_scope() as s:
        return s.query(JobApplication).one().id


def poner_maestro(client, auth, cv=MAESTRO):
    r = client.put("/api/v1/me/career/master", json={"cv": cv}, headers=auth)
    assert r.status_code == 200, r.text
    return r.json()


def pedir(client, auth, cand, descripcion="We need a forward deployed engineer with Python and the API skills"):
    r = client.post(f"/api/v1/me/career/applications/{cand}/tailor", json={"descripcion": descripcion}, headers=auth)
    assert r.status_code == 200, r.text
    tid = r.json()["id"]
    asyncio.run(am.adaptar(tid))
    return tid


# ---------- verificador ----------

def test_lo_que_sale_del_maestro_no_tiene_avisos():
    assert am.verificar(adaptado(), CARTA, MAESTRO) == []


@pytest.mark.parametrize("cv,carta,motivo", [
    (adaptado(experiencia=[{**MAESTRO["experiencia"][0], "empresa": "Google"}]), "", "no está en tu CV maestro"),
    (adaptado(experiencia=[{**MAESTRO["experiencia"][0], "inicio": "01/2020"}]), "", "fechas"),
    (adaptado(experiencia=[{**MAESTRO["experiencia"][0], "puesto": "Head of Solutions"}]), "", "el puesto es"),
    (adaptado(habilidades=["Python", "Kubernetes"]), "", "No aparece"),
    (adaptado(idiomas=[{"idioma": "Inglés", "nivel": "C2"}]), "", "nivel"),
    (adaptado(certificaciones=["CKA"]), "", "No está"),
    (adaptado(experiencia=[{**MAESTRO["experiencia"][0], "logros": ["Lancé 40 integraciones"]}]), "", "Cifras"),
    (adaptado(), "Tengo 10 años de experiencia.", "Cifras"),
    (adaptado(contacto={**MAESTRO["contacto"], "email": "otra@x.es"}), "", "No es el"),
])
def test_lo_inventado_se_avisa(cv, carta, motivo):
    avisos = am.verificar(cv, carta, MAESTRO)
    assert avisos and any(motivo in a["motivo"] for a in avisos), avisos


def test_cifras_con_formato_distinto_valen():
    m = copy.deepcopy(MAESTRO)
    m["experiencia"][0]["logros"].append("Gestioné 1.200 clientes y un 3,5 % de abandono")
    cv = copy.deepcopy(m)
    cv["experiencia"][0]["logros"] = ["Managed 1,200 customers with 3.5% churn"]
    assert am.verificar(cv, "", m) == []


# ---------- CV maestro ----------

def test_sin_maestro_revisado_no_se_adapta(client, auth, cand, monkeypatch):
    r = client.post(f"/api/v1/me/career/applications/{cand}/tailor", json={"descripcion": "x"}, headers=auth)
    assert r.status_code == 409 and "CV maestro" in r.json()["detail"]


def test_extraer_el_maestro_queda_sin_revisar(client, auth, cand, monkeypatch):
    d = client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"Ana Prueba. Acme, Solutions Engineer", headers=auth | {"Content-Type": "application/octet-stream"})
    assert d.status_code == 200

    async def turno(rid, agente_, md, nombre, texto, permisos, caps, minutos=20):
        assert agente_ == "cv-maestro" and "Acme, Solutions Engineer" in texto and caps == ("carrera.cv_maestro",)
        assert actions.request("carrera.cv_maestro", {"cv": MAESTRO}, actor="cv-maestro")["status"] == "done"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    am._extraccion.update(estado="", error="")
    r = client.post("/api/v1/me/career/master/extract", json={}, headers=auth)
    assert r.status_code == 200 and r.json()["extraccion"]["estado"] == "generando"
    asyncio.run(am._extraer("Ana Prueba. Acme, Solutions Engineer", [{"nombre": "cv.txt", "sha256": "sha"}]))
    m = client.get("/api/v1/me/career/master").json()
    assert m["cv"]["nombre"] == "Ana Prueba" and m["revisado"] is False and m["extraccion"]["estado"] == "hecha"
    assert client.post(f"/api/v1/me/career/applications/{cand}/tailor", json={"descripcion": "x"}, headers=auth).status_code == 409
    poner_maestro(client, auth, m["cv"])
    assert client.get("/api/v1/me/career/master").json()["revisado"] is True
    # fuera de una extracción, el agente no puede reescribir el maestro
    assert actions.request("carrera.cv_maestro", {"cv": MAESTRO}, actor="cv-maestro")["status"] == "failed"


def subir_cv(client, auth, nombre, texto):
    r = client.post(f"/api/v1/me/career/documents?nombre={nombre}", content=texto.encode(),
                    headers=auth | {"Content-Type": "application/octet-stream"})
    assert r.status_code == 200, r.text
    return r.json()["id"]


def test_extraer_de_varios_cv_y_del_maestro(client, auth, monkeypatch):
    """Todas las fuentes van al agente, de la más reciente a la más antigua, y los conflictos llegan al panel."""
    visto = {}

    async def turno(rid, agente_, md, nombre, texto, permisos, caps, minutos=20):
        visto["texto"] = texto
        r = actions.request("carrera.cv_maestro", {"cv": MAESTRO, "conflictos": ["Acme: fin 2024 (nuevo.txt) en lugar de 2023"]},
                            actor="cv-maestro")
        assert r["status"] == "done"
    monkeypatch.setattr(ap, "_turno_agente", turno)
    am._extraccion.update(estado="", error="")
    poner_maestro(client, auth)  # el maestro revisado, el más antiguo de todos
    viejo = subir_cv(client, auth, "viejo.txt", "Ana. Beta, Analista 2019-2022")
    nuevo = subir_cv(client, auth, "nuevo.txt", "Ana. Acme, Solutions Engineer 2022-2024")
    with dbm.session_scope() as s:  # fechas distintas para que el orden sea claro
        base = datetime(2026, 1, 1)
        s.get(CareerDocument, viejo).created_at = base + timedelta(days=10)
        s.get(CareerDocument, nuevo).created_at = base + timedelta(days=20)
        s.get(MasterCV, 1).updated_at = base

    monkeypatch.setattr(am, "_lanzar", lambda coro: visto.setdefault("coro", coro))
    r = client.post("/api/v1/me/career/master/extract", json={"documentos": [viejo, nuevo]}, headers=auth)
    assert r.status_code == 200, r.text
    asyncio.run(visto["coro"])
    texto = visto["texto"]
    assert "3 fuentes" in texto
    assert texto.index("nuevo.txt") < texto.index("viejo.txt") < texto.index("CV maestro actual")
    m = client.get("/api/v1/me/career/master").json()
    assert m["revisado"] is False and [f["nombre"] for f in m["fuentes"]] == ["viejo.txt", "nuevo.txt"]
    assert m["conflictos"] == ["Acme: fin 2024 (nuevo.txt) en lugar de 2023"]
    fuentes = m["fuentes"]
    # al guardar, los conflictos quedan vistos y las fuentes se recuerdan
    m = poner_maestro(client, auth, m["cv"])
    assert m["conflictos"] == [] and m["fuentes"] == fuentes


def test_extraer_sin_conservar_ni_documentos_validos(client, auth):
    am._extraccion.update(estado="", error="")
    poner_maestro(client, auth)
    vacio = subir_cv(client, auth, "vacio.txt", "   ")
    r = client.post("/api/v1/me/career/master/extract", json={"documentos": [vacio]}, headers=auth)
    assert r.status_code == 422 and "Elige" in r.json()["detail"]
    uno = subir_cv(client, auth, "uno.txt", "Ana. Acme")
    with dbm.session_scope() as s:
        doc = s.get(CareerDocument, uno)
        assert "CV maestro actual" not in am._prompt_maestro([doc], None)
        assert "este CV" in am._prompt_maestro([doc], None)
    r = client.post("/api/v1/me/career/master/extract", json={"documentos": [uno], "conservar": False}, headers=auth)
    assert r.status_code == 200


def test_maestro_con_formato_malo(client, auth):
    r = client.put("/api/v1/me/career/master", json={"cv": {"experiencia": [{"empresa": "x"}]}}, headers=auth)
    assert r.status_code == 422 and "formato" in r.json()["detail"]


# ---------- adaptación ----------

def test_flujo_completo(client, auth, cand, agente):
    poner_maestro(client, auth)
    agente["cv"] = adaptado(habilidades=["Python", "Kubernetes"])
    tid = pedir(client, auth, cand)
    assert "forward deployed" in agente["texto"] and "Ana Prueba" in agente["texto"]
    t = client.get(f"/api/v1/me/career/tailored/{tid}").json()
    assert "Idioma de la oferta (probable): en" in agente["texto"]  # la pista; el idioma final lo elige el agente
    assert t["estado"] == "lista" and t["idioma"] == "es" and [a["texto"] for a in t["avisos"]] == ["Kubernetes"]
    assert agente["respuesta"]["result"]["avisos"]  # el agente también los ve
    # con avisos no se aprueba sin aceptarlos
    assert client.post(f"/api/v1/me/career/tailored/{tid}/approve", json={}, headers=auth).status_code == 409
    # el usuario quita lo inventado
    r = client.put(f"/api/v1/me/career/tailored/{tid}", json={"cv": adaptado(), "carta": CARTA}, headers=auth)
    assert r.status_code == 200 and r.json()["avisos"] == []
    if shutil.which("typst") is None:
        pytest.skip("sin typst en este equipo")
    pdf = client.get(f"/api/v1/me/career/tailored/{tid}/preview/cv")
    assert pdf.status_code == 200 and pdf.content.startswith(b"%PDF")
    assert client.get(f"/api/v1/me/career/tailored/{tid}/preview/carta").content.startswith(b"%PDF")
    r = client.post(f"/api/v1/me/career/tailored/{tid}/approve", json={}, headers=auth)
    assert r.status_code == 200, r.text
    t = r.json()
    assert t["estado"] == "aprobada" and set(t["documentos"]) == {"cv", "carta"} and t["solicitud"] is None
    with dbm.session_scope() as s:
        docs = s.query(CareerDocument).filter(CareerDocument.application_id == cand).all()
        assert {d.kind for d in docs} == {"cv", "carta"} and all(d.name.endswith("Gamma.pdf") for d in docs)
        assert "12 integraciones" in next(d.text for d in docs if d.kind == "cv")
        assert (ap._carpeta() / docs[0].name).is_file()
    # no ensucian la lista general de documentos (ni el CV por defecto)
    assert client.get("/api/v1/me/career/documents").json() == []
    assert len(client.get("/api/v1/me/career/documents?todos=true").json()) == 2


def test_sin_descripcion_falla_con_explicacion(client, auth, cand, agente):
    poner_maestro(client, auth)
    tid = pedir(client, auth, cand, descripcion="")
    t = client.get(f"/api/v1/me/career/tailored/{tid}").json()
    assert t["estado"] == "fallida" and "pégala" in t["error"]


def test_si_el_agente_no_entrega_falla(client, auth, cand, agente):
    poner_maestro(client, auth)
    agente["nada"] = True
    tid = pedir(client, auth, cand)
    assert client.get(f"/api/v1/me/career/tailored/{tid}").json()["estado"] == "fallida"


def test_el_agente_no_puede_entregar_un_cv_roto(client, auth, cand, agente):
    poner_maestro(client, auth)
    agente["cv"] = {"experiencia": "mucha"}
    tid = pedir(client, auth, cand)
    assert agente["respuesta"]["status"] == "failed"
    assert client.get(f"/api/v1/me/career/tailored/{tid}").json()["estado"] == "fallida"


def test_recuperar_las_cortadas(client, auth, cand):
    poner_maestro(client, auth)
    r = client.post(f"/api/v1/me/career/applications/{cand}/tailor", json={"descripcion": "x"}, headers=auth)
    am.recuperar()
    assert client.get(f"/api/v1/me/career/tailored/{r.json()['id']}").json()["estado"] == "fallida"


@pytest.mark.skipif(shutil.which("typst") is None, reason="sin typst en este equipo")
def test_desde_el_radar_con_cv_a_medida_la_solicitud_lleva_cv_y_carta(client, auth, agente):
    from app.config import get_settings
    f = get_settings().vault / "Jarvis/Sistema/ofertas-vistas.json"
    f.parent.mkdir(parents=True, exist_ok=True)
    f.write_text(json.dumps({"greenhouse-gamma-1": {
        "id": "greenhouse-gamma-1", "titulo": "FDE", "empresa": "Gamma", "lugar": "Barcelona", "fuente": "greenhouse",
        "enlace": "https://boards.greenhouse.io/gamma/jobs/1", "puntos": 5, "visto": date.today().isoformat(), "ficha": "ok",
        "externa": True, "descripcion": "Buscamos ingeniera con Python para clientes"}}))
    client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"CV original", headers=auth | {"Content-Type": "application/octet-stream"})
    poner_maestro(client, auth)
    r = client.post("/api/v1/me/career/offers/greenhouse-gamma-1/apply", json={"a_medida": True}, headers=auth)
    assert r.status_code == 200, r.text
    tid = r.json()["adaptacion"]["id"]
    assert r.json()["adaptacion"]["solicitar_despues"] is True
    asyncio.run(am.adaptar(tid))
    t = client.get(f"/api/v1/me/career/tailored/{tid}").json()
    assert t["idioma"] == "es" and t["oferta"]["empresa"] == "Gamma"
    r = client.post(f"/api/v1/me/career/tailored/{tid}/approve", json={}, headers=auth)
    assert r.status_code == 200, r.text
    run = r.json()["solicitud"]
    assert run["estado"] == "en_cola" and run["url"] == "https://boards.greenhouse.io/gamma/jobs/1"
    docs = r.json()["documentos"]
    assert run["documento"] == docs["cv"]["sha256"] and run["carta"] == docs["carta"]["sha256"]
    # el agente de la solicitud recibe la carta y su texto
    with dbm.session_scope() as s:
        rr = s.get(ApplicationRun, run["id"])
        app = s.get(JobApplication, rr.application_id)
        cv = s.query(CareerDocument).filter_by(sha256=rr.document_sha).one()
        carta = s.query(CareerDocument).filter_by(sha256=rr.payload["carta_sha"]).one()
        texto = ap._prompt(rr, app, cv, ap.perfil(s), carta)
    assert carta.sha256 in texto and "Me interesa Gamma" in texto


def test_borrar_la_candidatura_borra_sus_adaptaciones(client, auth, cand):
    poner_maestro(client, auth)
    client.post(f"/api/v1/me/career/applications/{cand}/tailor", json={"descripcion": "x"}, headers=auth)
    assert client.delete(f"/api/v1/me/career/applications/{cand}", headers=auth).status_code == 200
    with dbm.session_scope() as s:
        assert s.query(TailoredDocs).count() == 0
