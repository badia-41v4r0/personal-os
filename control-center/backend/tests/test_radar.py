"""Radar de ofertas (collectors/ofertas.py) y «Solicitar» desde el radar, sin red."""
import json
import sys
from datetime import date

import pytest

from app import db as dbm
from app.config import ROOT
from app.models import ApplicationRun, JobApplication
from app.modules import applications as ap

sys.path.insert(0, str(ROOT / "collectors"))
import ofertas  # noqa: E402

REGLAS = """# Reglas
## Puestos objetivo (+4)
- solutions engineer
- forward deployed
## Puestos cercanos (+2)
- customer success
## Descartar
- asesor
## Extra IA (+1)
- ai
## Lugar bueno (+1)
- barcelona
- remote
## Lugar neutro (0)
- spain
## Tableros (ats: nombre)
- greenhouse: Acme
- inventado: x
- lever: ../malo
## Reclutadores
- hays
"""


@pytest.fixture()
def radar(tmp_path, monkeypatch):
    (tmp_path / "ofertas.md").write_text(REGLAS)
    monkeypatch.setattr(ofertas, "REGLAS", tmp_path / "ofertas.md")
    monkeypatch.setattr(ofertas, "VISTAS", tmp_path / "vistas.json")
    monkeypatch.setattr(ofertas, "SALIDA", tmp_path / "Ofertas.md")
    monkeypatch.setattr(ofertas.time, "sleep", lambda s: None)
    return tmp_path


def test_tableros_validos(radar):
    assert ofertas.tableros(ofertas.reglas()) == [("greenhouse", "Acme")]  # conserva mayúsculas, ignora lo raro


def test_puntuar_modalidad_y_descripcion(radar):
    r = ofertas.reglas()
    madrid = {"titulo": "Solutions Engineer", "lugar": "Madrid"}
    assert ofertas.puntuar(madrid, r) == 2  # 4 - 2 por ser otra ciudad
    assert ofertas.puntuar(madrid | {"modalidad": "remoto"}, r) == 5  # en remoto, Madrid da igual
    cs = {"titulo": "Customer Success Manager", "lugar": "Barcelona"}
    assert ofertas.puntuar(cs, r) == 3
    assert ofertas.puntuar(cs | {"descripcion": "Trabajarás con el equipo de forward deployed"}, r) == 4
    assert ofertas.puntuar(cs | {"cerrada": True}, r) == -9
    otro = {"titulo": "Consultant", "lugar": "Barcelona", "descripcion": "solutions engineer... solutions engineer"}
    assert ofertas.puntuar(otro, r) == 2


def test_recoger_completa_las_que_prometen_y_lee_tableros(radar, monkeypatch):
    alertas = [{"id": "1", "titulo": "Solutions Engineer", "empresa": "Beta", "lugar": "Madrid", "enlace": "https://www.linkedin.com/jobs/view/1/", "fuente": "linkedin"},
               {"id": "2", "titulo": "Asesor financiero", "empresa": "Banco", "lugar": "Madrid", "enlace": "https://www.linkedin.com/jobs/view/2/", "fuente": "linkedin"},
               {"id": "3", "titulo": "", "empresa": "", "lugar": "", "enlace": "https://www.linkedin.com/jobs/view/3/", "fuente": "linkedin"}]
    monkeypatch.setattr(ofertas, "_de_gmail", lambda dias: [dict(a) for a in alertas])
    pedidas = []

    def ficha(jid):
        pedidas.append(jid)
        return {"titulo": "Forward Deployed Engineer" if jid == "3" else "x", "empresa": "Gamma", "lugar": "Barcelona",
                "descripcion": "Remote first", "modalidad": "remoto", "externa": jid != "3", "cerrada": False}
    monkeypatch.setattr(ofertas.empleo, "ficha_linkedin", ficha)
    monkeypatch.setattr(ofertas.empleo, "tablero", lambda ats, slug: [
        {"id": "greenhouse-Acme-9", "titulo": "Solutions Engineer", "lugar": "Barcelona", "enlace": "https://boards.greenhouse.io/acme/jobs/9",
         "modalidad": "", "descripcion": "Hola", "empresa": "Acme"},
        {"id": "greenhouse-Acme-8", "titulo": "Accountant", "lugar": "Barcelona", "enlace": "https://boards.greenhouse.io/acme/jobs/8",
         "modalidad": "", "descripcion": "", "empresa": "Acme"}])
    hoy = date(2026, 11, 26)
    res = ofertas.recoger(hoy, gmail=False)  # sin Gmail: solo tableros
    v = json.loads((radar / "vistas.json").read_text())
    assert list(v) == ["greenhouse-Acme-9"] and res["nuevas"][0]["enlace"].startswith("https://boards.greenhouse.io")
    import correo
    monkeypatch.setattr(correo, "gmail_listar", lambda q, n: [])
    res = ofertas.recoger(hoy, gmail=True)
    v = json.loads((radar / "vistas.json").read_text())
    assert pedidas == ["1", "3"]  # la descartada no gasta una petición; la del HTML sí (no trae título)
    assert v["1"]["modalidad"] == "remoto" and v["1"]["puntos"] == 5 and v["1"]["externa"] is True
    assert v["3"]["titulo"] == "Forward Deployed Engineer" and v["3"]["externa"] is False
    assert "solo en LinkedIn" in (radar / "Ofertas.md").read_text()


def test_la_descripcion_se_quita_pasados_14_dias(radar, monkeypatch):
    (radar / "vistas.json").write_text(json.dumps({"1": {"id": "1", "titulo": "Solutions Engineer", "empresa": "B", "lugar": "Barcelona",
                                                         "enlace": "https://www.linkedin.com/jobs/view/1/", "visto": "2026-11-01",
                                                         "descripcion": "larga", "ficha": "ok"}}))
    monkeypatch.setattr(ofertas.empleo, "tablero", lambda ats, slug: [])
    ofertas.recoger(date(2026, 11, 26), gmail=False)
    assert "descripcion" not in json.loads((radar / "vistas.json").read_text())["1"]


# ---------- «Solicitar» desde el radar ----------

@pytest.fixture()
def vault_vistas(tmp_path):
    from app.config import get_settings
    f = get_settings().vault / "Jarvis/Sistema/ofertas-vistas.json"
    f.parent.mkdir(parents=True, exist_ok=True)
    f.write_text(json.dumps({
        "4123456789": {"id": "4123456789", "titulo": "FDE", "empresa": "Acme", "lugar": "Barcelona", "enlace": "https://www.linkedin.com/jobs/view/4123456789/",
                "puntos": 5, "visto": date.today().isoformat(), "ficha": "ok", "externa": True, "descripcion": "Python", "modalidad": "híbrido"},
        "greenhouse-acme-9": {"id": "greenhouse-acme-9", "titulo": "SE", "empresa": "Acme", "lugar": "Barcelona", "fuente": "greenhouse",
                              "enlace": "https://boards.greenhouse.io/acme/jobs/9", "puntos": 5, "visto": date.today().isoformat()}}))
    return f


def subir_cv(client, auth):
    d = client.post("/api/v1/me/career/documents?nombre=cv.txt", content=b"Experiencia: IA", headers=auth | {"Content-Type": "application/octet-stream"})
    assert d.status_code == 200, d.text


def test_solicitar_desde_el_radar(client, auth, vault_vistas, monkeypatch):
    monkeypatch.setattr(ap, "_bombear", lambda: None)
    assert client.post("/api/v1/me/career/offers/4123456789/apply", json={}, headers=auth).status_code == 422  # sin CV
    subir_cv(client, auth)
    r = client.post("/api/v1/me/career/offers/4123456789/apply", json={}, headers=auth)
    assert r.status_code == 200, r.text
    assert r.json()["estado"] == "en_cola" and r.json()["url"] == "https://www.linkedin.com/jobs/view/4123456789/"
    with dbm.session_scope() as s:
        app = s.query(JobApplication).one()
        assert (app.company, app.role, app.link) == ("Acme", "FDE", "https://www.linkedin.com/jobs/view/4123456789/")
        run = s.query(ApplicationRun).one()
        assert run.payload["oferta"]["descripcion"] == "Python" and run.payload["oferta"]["externa"] is True
    assert client.post("/api/v1/me/career/offers/4123456789/apply", json={}, headers=auth).status_code == 409  # ya en marcha
    r = client.post("/api/v1/me/career/offers/greenhouse-acme-9/apply", json={}, headers=auth)
    assert r.status_code == 200 and r.json()["dominios"][0] == "greenhouse.io"
    assert client.post("/api/v1/me/career/offers/nada/apply", json={}, headers=auth).status_code == 404
    o = client.get("/api/v1/me/career").json()["ofertas"]
    assert {x["fuente"] for x in o} == {"linkedin", "greenhouse"} and any(x["modalidad"] == "híbrido" for x in o)
