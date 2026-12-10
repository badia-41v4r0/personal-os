"""Lectura de ofertas en la web pública (collectors/empleo.py), sin red: se sustituye la descarga."""
import json
import sys

import pytest

from app.config import ROOT

sys.path.insert(0, str(ROOT / "collectors"))
import empleo  # noqa: E402

FICHA = """
<section class="top-card-layout"><h2 class="top-card-layout__title font-sans topcard__title">Forward Deployed Engineer (m/f/d)</h2>
<a class="topcard__org-name-link topcard__flavor--black-link" href="x">
  HappyRobot
</a><span class="topcard__flavor topcard__flavor--bullet">
  Barcelona, Catalonia, Spain
</span>
<button class="apply-button apply-button--offsite"><span class="apply-button__offsite-apply-icon-svg"></span></button>
<div class="show-more-less-html__markup relative">We work <strong>hybrid</strong>: 3 days in the office.<br>Python &amp; clients.</div>
<span class="description__job-criteria-text description__job-criteria-text--criteria">
  Mid-Senior level
</span>
"""


@pytest.mark.parametrize("url,esperado", [
    ("https://www.linkedin.com/jobs/view/4425332643/", "4425332643"),
    ("https://es.linkedin.com/jobs/view/forward-deployed-engineer-at-happyrobot-4425332643?trk=x", "4425332643"),
    ("https://www.linkedin.com/jobs/search/?currentJobId=4425332643&keywords=fde", "4425332643"),
    ("https://www.linkedin.com/company/happyrobot/", None),
    ("https://boards.greenhouse.io/acme/jobs/4425332643", None),
])
def test_linkedin_id(url, esperado):
    assert empleo.linkedin_id(url) == esperado


def test_ficha_de_linkedin(monkeypatch):
    monkeypatch.setattr(empleo, "_get", lambda url, timeout=12: FICHA.encode())
    f = empleo.ficha_linkedin("4425332643")
    assert f["titulo"] == "Forward Deployed Engineer (m/f/d)" and f["empresa"] == "HappyRobot"
    assert f["lugar"] == "Barcelona, Catalonia, Spain" and f["externa"] and not f["cerrada"]
    assert f["modalidad"] == "híbrido" and "Python & clients." in f["descripcion"] and f["criterios"] == ["Mid-Senior level"]


def test_ficha_de_solicitud_sencilla(monkeypatch):
    monkeypatch.setattr(empleo, "_get", lambda url, timeout=12: FICHA.replace("apply-button--offsite", "").replace("offsite-apply", "").encode())
    assert empleo.ficha_linkedin("1")["externa"] is False


def test_slugs_y_parecido():
    assert empleo.slugs("Hugging Face, Inc.")[:2] == ["huggingface", "hugging-face"]
    assert empleo.slugs("Glovo (Spain) S.L.")[0] == "glovo"
    assert empleo.parecido("Forward Deployed Engineer (m/f/d)", "Forward Deployed Engineer") == 1.0
    assert empleo.parecido("Solutions Engineer", "Senior Accountant") < 0.5


def test_buscar_formulario_en_un_tablero(monkeypatch):
    def get(url, timeout=12):
        if url.startswith("https://boards-api.greenhouse.io/v1/boards/acme/"):
            return json.dumps({"jobs": [
                {"id": 1, "title": "Senior Accountant", "location": {"name": "Barcelona"}, "absolute_url": "https://boards.greenhouse.io/acme/jobs/1", "company_name": "Acme"},
                {"id": 2, "title": "Solutions Engineer", "location": {"name": "Madrid"}, "absolute_url": "https://boards.greenhouse.io/acme/jobs/2", "company_name": "Acme"},
                {"id": 3, "title": "Solutions Engineer", "location": {"name": "Barcelona, Spain"}, "absolute_url": "https://boards.greenhouse.io/acme/jobs/3", "company_name": "Acme", "content": "&lt;p&gt;Remote friendly&lt;/p&gt;"},
            ]}).encode()
        raise empleo.Error("404")
    monkeypatch.setattr(empleo, "_get", get)
    r = empleo.buscar_formulario("Acme S.L.", "Solutions Engineer (h/m)", "Barcelona, Catalonia, Spain")
    assert r["enlace"] == "https://boards.greenhouse.io/acme/jobs/3" and r["ats"] == "greenhouse" and r["modalidad"] == "remoto"
    assert empleo.buscar_formulario("Acme", "Chief Happiness Officer") is None


def test_no_coge_el_tablero_de_otra_empresa(monkeypatch):
    monkeypatch.setattr(empleo, "_get", lambda url, timeout=12: json.dumps({"jobs": [
        {"id": 1, "title": "Solutions Engineer", "location": {"name": "Barcelona"}, "absolute_url": "https://boards.greenhouse.io/x/jobs/1",
         "company_name": "Otra Empresa Distinta"}]}).encode() if "greenhouse" in url else (_ for _ in ()).throw(empleo.Error("404")))
    assert empleo.buscar_formulario("Acme", "Solutions Engineer") is None


@pytest.mark.parametrize("url,cuenta", [("https://www.infojobs.net/x", True), ("https://es.linkedin.com/jobs/view/1", True),
                                        ("https://jobs.lever.co/acme/1", False), ("https://notlinkedin.com/x", False)])
def test_necesita_cuenta(url, cuenta):
    assert empleo.necesita_cuenta(url) is cuenta


def test_modalidad():
    assert empleo.modalidad("Solutions Engineer", "Madrid", "Puesto 100% remoto") == "remoto"
    assert empleo.modalidad("SE (Hybrid)") == "híbrido" and empleo.modalidad("SE", "Madrid") == ""
