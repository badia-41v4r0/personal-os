"""Apps nativas: entrar con contraseña o con código, token Bearer, dispositivos y esquema OpenAPI."""
import pytest
from starlette.websockets import WebSocketDisconnect

from tests.conftest import ORIGIN, PW

APP = {"device_name": "iPhone de Ana", "platform": "ios"}


def _login_app(client, **extra):
    r = client.post("/api/v1/auth/app/login", json={"username": "ana", "password": PW, **APP, **extra})
    assert r.status_code == 200, r.text
    return r.json()


def _bearer(tok):
    return {"Authorization": f"Bearer {tok}"}


def test_info_publica(client):
    r = client.get("/api/v1/info")
    assert r.status_code == 200
    assert r.json()["producto"] == "Personal OS" and r.json()["api"] == 1


def test_login_app_da_token_sin_cookie(client):
    r = client.post("/api/v1/auth/app/login", json={"username": "ana", "password": PW, **APP})
    assert r.status_code == 200
    assert "set-cookie" not in r.headers
    tok = r.json()["token"]
    client.cookies.clear()
    assert client.get("/api/v1/auth/me", headers=_bearer(tok)).json()["username"] == "ana"


def test_login_app_mala_contrasena(client):
    r = client.post("/api/v1/auth/app/login", json={"username": "ana", "password": "mal", **APP})
    assert r.status_code == 401


def test_login_app_plataforma_desconocida(client):
    r = client.post("/api/v1/auth/app/login", json={"username": "ana", "password": PW, "device_name": "x", "platform": "android"})
    assert r.status_code == 422


def test_bearer_sin_csrf_ni_origin(client):
    tok = _login_app(client)["token"]
    client.cookies.clear()
    r = client.post("/api/v1/auth/app/codigo", headers=_bearer(tok))
    assert r.status_code == 200


def test_token_de_app_no_vale_como_cookie_ni_al_reves(client, auth):
    tok = _login_app(client)["token"]
    cookie = client.cookies.get("cc_session")
    client.cookies.clear()
    client.cookies.set("cc_session", tok)
    assert client.get("/api/v1/auth/me").status_code == 401
    client.cookies.clear()
    assert client.get("/api/v1/auth/me", headers=_bearer(cookie)).status_code == 401


def test_bearer_invalido_no_cae_a_la_cookie(client, auth):
    # Con Authorization presente manda el Bearer, aunque haya cookie válida
    assert client.get("/api/v1/auth/me", headers=_bearer("no-vale")).status_code == 401


def test_emparejar_con_codigo(client, auth):
    codigo = client.post("/api/v1/auth/app/codigo", headers=auth).json()["codigo"]
    assert len(codigo) == 9 and codigo[4] == "-"
    client.cookies.clear()
    r = client.post("/api/v1/auth/app/canjear", json={"codigo": codigo.lower().replace("-", ""), **APP})
    assert r.status_code == 200
    assert client.get("/api/v1/auth/me", headers=_bearer(r.json()["token"])).status_code == 200
    # un solo uso
    assert client.post("/api/v1/auth/app/canjear", json={"codigo": codigo, **APP}).status_code == 401


def test_codigos_al_azar_anulan_los_pendientes(client, auth):
    codigo = client.post("/api/v1/auth/app/codigo", headers=auth).json()["codigo"]
    for _ in range(5):
        assert client.post("/api/v1/auth/app/canjear", json={"codigo": "AAAA-AAAA", **APP}).status_code == 401
    assert client.post("/api/v1/auth/app/canjear", json={"codigo": codigo, **APP}).status_code == 401


def test_codigo_caducado(client, auth, monkeypatch):
    from app.api import dispositivos
    codigo = client.post("/api/v1/auth/app/codigo", headers=auth).json()["codigo"]
    t = dispositivos.time.monotonic() + dispositivos.CODIGO_SEGUNDOS + 1
    monkeypatch.setattr(dispositivos.time, "monotonic", lambda: t)
    assert client.post("/api/v1/auth/app/canjear", json={"codigo": codigo, **APP}).status_code == 401


def test_dispositivos_y_revocar(client, auth):
    app = _login_app(client)
    lista = client.get("/api/v1/auth/dispositivos").json()
    tipos = {d["tipo"]: d for d in lista}
    assert tipos["app"]["nombre"] == "iPhone de Ana" and tipos["app"]["plataforma"] == "ios"
    assert tipos["navegador"]["actual"] is True
    r = client.delete(f"/api/v1/auth/dispositivos/{app['device_id']}", headers=auth)
    assert r.status_code == 200
    assert client.get("/api/v1/auth/me", headers=_bearer(app["token"])).status_code == 401


def test_no_se_revoca_la_de_otro(client, auth):
    from app import db
    from app.models import AuthSession, User
    from app.security import hash_password
    with db.session_scope() as s:
        u = User(username="otro", password_hash=hash_password(PW))
        s.add(u)
        s.flush()
        s.add(AuthSession(user_id=u.id, token_hash="h" * 64, csrf_token="c", expires_at=db.utcnow(), kind="app"))
        s.flush()
        sid = s.query(AuthSession).filter_by(user_id=u.id).one().id
    assert client.delete(f"/api/v1/auth/dispositivos/{sid}", headers=auth).status_code == 404


def test_cambiar_contrasena_cierra_las_apps(client, auth):
    tok = _login_app(client)["token"]
    r = client.post("/api/v1/auth/cuenta", json={"actual": PW, "nueva": "otra-contraseña-bien-larga"}, headers=auth)
    assert r.status_code == 200
    assert client.get("/api/v1/auth/me", headers=_bearer(tok)).status_code == 401


def test_websocket_con_bearer(client):
    from app import events
    tok = _login_app(client)["token"]
    client.cookies.clear()
    e = events.publish("prueba.app", {"x": 1})
    with client.websocket_connect(f"/api/v1/ws?after={e['id'] - 1}", headers=_bearer(tok)) as ws:
        assert ws.receive_json()["type"] == "prueba.app"


def test_websocket_bearer_malo(client):
    with pytest.raises(WebSocketDisconnect):
        with client.websocket_connect("/api/v1/ws", headers=_bearer("no-vale")) as ws:
            ws.receive_json()


def test_openapi_al_dia():
    """Si falla: `python -m app.cli openapi` y commit del archivo (las apps generan su cliente de él)."""
    from app import cli
    assert cli.OPENAPI.read_text() == cli.openapi_json()


def test_puente_abre_el_panel_con_sesion(client, auth):
    """La app enseña una pantalla del panel en su vista web sin volver a pedir la contraseña."""
    assert client.post("/api/v1/auth/app/puente", json={"ruta": "/finanzas/"}, headers=auth).status_code == 403  # no desde el navegador
    tok = _login_app(client)["token"]
    client.cookies.clear()
    url = client.post("/api/v1/auth/app/puente", json={"ruta": "/finanzas/"}, headers=_bearer(tok)).json()["url"]
    r = client.get(url, follow_redirects=False)
    assert r.status_code == 303 and r.headers["location"] == "/finanzas/" and "cc_session" in r.cookies
    assert client.get("/api/v1/auth/me").status_code == 200  # sesión de navegador normal (con CSRF)
    client.cookies.clear()
    assert client.get(url, follow_redirects=False).status_code == 401  # un solo uso
    url = client.post("/api/v1/auth/app/puente", json={"ruta": "//malo.example"}, headers=_bearer(tok)).json()["url"]
    assert client.get(url, follow_redirects=False).headers["location"] == "/"
    nombres = [d["nombre"] for d in client.get("/api/v1/auth/dispositivos", headers=_bearer(tok)).json()]
    assert "iPhone de Ana (vista web)" in nombres
