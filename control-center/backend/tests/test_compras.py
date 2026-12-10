"""Compras: árbol libre de carpetas, cosas con precio y totales que suman las subcarpetas."""
import json
from datetime import date

API = "/api/v1/me/compras"


def _carpeta(client, auth, nombre, padre=None, **k):
    r = client.post(f"{API}/carpetas", json={"nombre": nombre, "padre_id": padre, **k}, headers=auth)
    assert r.status_code == 200, r.text
    return r.json()


def _cosa(client, auth, carpeta, nombre, **k):
    r = client.post(f"{API}/cosas", json={"carpeta_id": carpeta, "nombre": nombre, **k}, headers=auth)
    assert r.status_code == 200, r.text
    return r.json()


def _carpetas(client):
    return {c["nombre"]: c for c in client.get(API).json()["carpetas"]}


def test_arbol_y_totales(client, auth):
    ropa = _carpeta(client, auth, "Ropa", icono="👕")
    gym = _carpeta(client, auth, "Gym", ropa["id"])
    verano = _carpeta(client, auth, "Outfit verano", ropa["id"])
    _cosa(client, auth, gym["id"], "Mallas", precio=25, cantidad=2)
    _cosa(client, auth, verano["id"], "Camisa de lino", precio=39.95, enlace="https://www.zara.com/es/camisa")
    _cosa(client, auth, verano["id"], "Gafas de sol")  # sin precio
    comprada = _cosa(client, auth, ropa["id"], "Calcetines", precio=10)
    client.patch(f"{API}/cosas/{comprada['id']}", json={"estado": "comprado"}, headers=auth)

    cs = _carpetas(client)
    assert cs["Ropa"]["total_pendiente"] == {"EUR": 89.95} and cs["Ropa"]["pendientes"] == 3
    assert cs["Ropa"]["sin_precio"] == 1 and cs["Ropa"]["comprados"] == 1 and cs["Ropa"]["subcarpetas"] == 2
    assert cs["Gym"]["total_pendiente"] == {"EUR": 50.0} and cs["Gym"]["nivel"] == 1
    assert cs["Outfit verano"]["ruta"] == ["Ropa", "Outfit verano"]
    orden = [c["nombre"] for c in client.get(API).json()["carpetas"]]
    assert orden == ["Ropa", "Gym", "Outfit verano"]

    cosas = client.get(f"{API}/cosas", params={"carpeta": verano["id"]}).json()
    assert {c["nombre"] for c in cosas} == {"Camisa de lino", "Gafas de sol"}
    assert next(c for c in cosas if c["nombre"] == "Camisa de lino")["tienda"] == "zara.com"
    assert len(client.get(f"{API}/cosas", params={"carpeta": ropa["id"], "estado": "pendiente"}).json()) == 3


def test_monedas_por_separado(client, auth):
    a = _carpeta(client, auth, "Airsoft")
    _cosa(client, auth, a["id"], "Réplica", precio=300)
    _cosa(client, auth, a["id"], "Mira", precio=80, moneda="usd")
    assert _carpetas(client)["Airsoft"]["total_pendiente"] == {"EUR": 300.0, "USD": 80.0}


def test_nombres_repetidos_solo_entre_hermanas(client, auth):
    ropa = _carpeta(client, auth, "Ropa")
    muebles = _carpeta(client, auth, "Muebles")
    _carpeta(client, auth, "Verano", ropa["id"])
    _carpeta(client, auth, "Verano", muebles["id"])
    r = client.post(f"{API}/carpetas", json={"nombre": "ropa"}, headers=auth)
    assert r.status_code == 409 and "Ya hay" in r.json()["detail"]


def test_mover_carpeta_sin_ciclos_ni_demasiados_niveles(client, auth):
    a = _carpeta(client, auth, "A")
    b = _carpeta(client, auth, "B", a["id"])
    assert client.patch(f"{API}/carpetas/{a['id']}", json={"padre_id": b["id"]}, headers=auth).status_code == 422
    c = _carpeta(client, auth, "C")
    r = client.patch(f"{API}/carpetas/{b['id']}", json={"padre_id": c["id"]}, headers=auth).json()
    assert r["padre_id"] == c["id"] and r["ruta"] == ["C", "B"]
    # a la raíz con null
    assert client.patch(f"{API}/carpetas/{b['id']}", json={"padre_id": None}, headers=auth).json()["nivel"] == 0

    padre = None
    for n in range(6):
        padre = _carpeta(client, auth, f"N{n}", padre)["id"]
    r = client.post(f"{API}/carpetas", json={"nombre": "Demasiado", "padre_id": padre}, headers=auth)
    assert r.status_code == 422 and "niveles" in r.json()["detail"]
    # meter B (1 nivel) bajo N4 cabe (6), bajo N5 no (7)
    ns = _carpetas(client)
    assert client.patch(f"{API}/carpetas/{b['id']}", json={"padre_id": ns["N4"]["id"]}, headers=auth).status_code == 200
    assert client.patch(f"{API}/carpetas/{b['id']}", json={"padre_id": ns["N5"]["id"]}, headers=auth).status_code == 422


def test_borrar_carpeta_pide_que_hacer_con_lo_de_dentro(client, auth):
    ropa = _carpeta(client, auth, "Ropa")
    gym = _carpeta(client, auth, "Gym", ropa["id"])
    otra = _carpeta(client, auth, "Otra")
    _cosa(client, auth, gym["id"], "Mallas", precio=20)
    _cosa(client, auth, gym["id"], "Toalla")
    _carpeta(client, auth, "Sub", gym["id"])

    r = client.delete(f"{API}/carpetas/{gym['id']}", headers=auth)
    assert r.status_code == 409 and "2 cosas y 1 subcarpetas" in r.json()["detail"]
    assert client.delete(f"{API}/carpetas/{gym['id']}", params={"mover_a": gym["id"]}, headers=auth).status_code == 422

    assert client.delete(f"{API}/carpetas/{gym['id']}", params={"mover_a": otra["id"]}, headers=auth).json()["cosas"] == 0
    cs = _carpetas(client)
    assert "Gym" not in cs and cs["Sub"]["padre_id"] == otra["id"] and cs["Otra"]["pendientes"] == 2

    r = client.delete(f"{API}/carpetas/{otra['id']}", params={"borrar_todo": True}, headers=auth).json()
    assert r == {"ok": True, "carpetas": 2, "cosas": 2}
    assert set(_carpetas(client)) == {"Ropa"}
    assert client.delete(f"{API}/carpetas/{ropa['id']}", headers=auth).json()["carpetas"] == 1
    assert client.get(API).json() == {"carpetas": [], "cosas": []}


def test_estados_comprado_y_vuelta(client, auth):
    m = _carpeta(client, auth, "Muebles")
    c = _cosa(client, auth, m["id"], "Sofá", precio=499, prioridad="alta", variante="Gris")
    r = client.patch(f"{API}/cosas/{c['id']}", json={"estado": "comprado", "pagado": 450}, headers=auth).json()
    assert r["estado"] == "comprado" and r["comprado_el"] == date.today().isoformat() and r["pagado"] == 450.0
    r = client.patch(f"{API}/cosas/{c['id']}", json={"estado": "pendiente"}, headers=auth).json()
    assert r["comprado_el"] is None and r["pagado"] is None
    # quitar el precio con null; los campos de texto no aceptan null
    r = client.patch(f"{API}/cosas/{c['id']}", json={"precio": None, "nombre": None}, headers=auth).json()
    assert r["precio"] is None and r["nombre"] == "Sofá"


def test_validaciones(client, auth):
    m = _carpeta(client, auth, "Muebles")
    assert client.post(f"{API}/cosas", json={"carpeta_id": 999, "nombre": "x"}, headers=auth).status_code == 404
    r = client.post(f"{API}/cosas", json={"carpeta_id": m["id"], "nombre": "x", "enlace": "javascript:alert(1)"}, headers=auth)
    assert r.status_code == 422 and "http" in r.json()["detail"]
    assert client.post(f"{API}/cosas", json={"carpeta_id": m["id"], "nombre": "x", "precio": -1}, headers=auth).status_code == 422
    assert client.post(f"{API}/carpetas", json={"nombre": "x", "padre_id": 999}, headers=auth).status_code == 404
    c = _cosa(client, auth, m["id"], "Lámpara")
    assert client.patch(f"{API}/cosas/{c['id']}", json={"carpeta_id": 999}, headers=auth).status_code == 404


def test_mover_y_ordenar_cosas(client, auth):
    a = _carpeta(client, auth, "A")
    b = _carpeta(client, auth, "B")
    x = _cosa(client, auth, a["id"], "X")
    y = _cosa(client, auth, a["id"], "Y")
    assert client.post(f"{API}/orden", json={"cosas": [y["id"], x["id"]]}, headers=auth).status_code == 200
    assert [c["nombre"] for c in client.get(f"{API}/cosas", params={"carpeta": a["id"]}).json()] == ["Y", "X"]
    assert client.patch(f"{API}/cosas/{x['id']}", json={"carpeta_id": b["id"]}, headers=auth).json()["carpeta_id"] == b["id"]
    assert client.post(f"{API}/orden", json={"cosas": [y["id"], x["id"]]}, headers=auth).status_code == 422
    assert client.post(f"{API}/orden", json={"carpetas": [b["id"], a["id"]]}, headers=auth).status_code == 200
    assert [c["nombre"] for c in client.get(API).json()["carpetas"]] == ["B", "A"]


def test_modulo_apagado(client, auth, config_instancia):
    (config_instancia / "modulos.json").write_text(json.dumps({"activos": ["agenda"]}))
    r = client.get(API)
    assert r.status_code == 404 and "desactivado" in r.json()["detail"]


# ---------- enlace ----------

import pytest  # noqa: E402

from app import db as dbm  # noqa: E402
from app.core import actions, gateway  # noqa: E402
from app.models import ShopFolder, ShopItem  # noqa: E402
from app.modules import compras_enlace as enlace  # noqa: E402

PAGINA_LD = """<html><head><title>Ignorado</title>
<meta property="og:site_name" content="Tienda Airsoft">
<script type="application/ld+json">{"@context":"https://schema.org","@graph":[{"@type":"WebSite"},
 {"@type":"Product","name":"Botas t&aacute;cticas","image":["/img/botas.jpg"],
  "offers":{"@type":"Offer","price":"79.90","priceCurrency":"EUR"}}]}</script></head></html>"""
PAGINA_OG = """<html><head><title>Lámpara | Tienda</title><meta property="og:title" content="Lámpara de pie">
<meta property="product:price:amount" content="1.299,99"><meta property="product:price:currency" content="eur">
<meta property="og:image" content="https://cdn.ejemplo.com/l.png"></head></html>"""


def test_precio_en_varios_formatos():
    assert [float(enlace.precio(x)) for x in ("79.95", "1.299,99 €", "1,299.99", "12,5", "1.299", 79)] == [79.95, 1299.99, 1299.99, 12.5, 1299.0, 79.0]
    assert enlace.precio("gratis") is None and enlace.precio(None) is None


def test_parse_json_ld_y_open_graph():
    d = enlace.parse(PAGINA_LD, "https://www.tienda.es/p/botas")
    assert d == {"nombre": "Botas tácticas", "precio": 79.9, "moneda": "EUR", "tienda": "Tienda Airsoft",
                 "imagen_url": "https://www.tienda.es/img/botas.jpg"}
    d = enlace.parse(PAGINA_OG, "https://www.ikea.com/es/x")
    assert (d["nombre"], d["precio"], d["moneda"], d["tienda"]) == ("Lámpara de pie", 1299.99, "EUR", "ikea.com")
    assert enlace.parse("<html><title>Solo título</title>", "https://x.com/")["precio"] is None


@pytest.mark.parametrize("url", ["http://localhost/", "http://127.0.0.1:8770/api", "http://192.168.1.10/", "http://[::1]/",
                                 "http://169.254.169.254/latest/meta-data", "https://ejemplo.com:8443/", "ftp://ejemplo.com/",
                                 "http://usuario:clave@ejemplo.com/"])
def test_enlaces_internos_no_se_leen(url):
    with pytest.raises(enlace.EnlaceError):
        enlace._check(url)


def test_redireccion_a_red_interna_se_corta(monkeypatch):
    import io
    import urllib.error
    from email.message import Message
    monkeypatch.setattr(enlace, "_check", lambda u: None if "tienda" in u else (_ for _ in ()).throw(enlace.EnlaceError("interna")))

    def abre(req, timeout):
        h = Message()
        h["Location"] = "http://10.0.0.5/admin"
        raise urllib.error.HTTPError(req.full_url, 302, "Found", h, io.BytesIO())
    monkeypatch.setattr(enlace, "_opener", lambda: type("O", (), {"open": staticmethod(abre)})())
    with pytest.raises(enlace.EnlaceError, match="interna"):
        enlace.fetch("https://tienda.es/p", "text/html", 1000)


@pytest.fixture()
def tienda(monkeypatch, settings):
    def fetch(url, accept, limit, truncar=False):
        if url.endswith(".jpg"):
            return b"\xff\xd8\xffjpeg", "image/jpeg", url
        if "bloquea" in url:
            raise enlace.EnlaceError("La tienda respondió 403")
        return PAGINA_LD.encode(), "text/html", url
    monkeypatch.setattr(enlace, "fetch", fetch)


def test_api_enlace_rellena_y_guarda_la_imagen(client, auth, tienda):
    r = client.post(f"{API}/enlace", json={"enlace": "https://www.tienda.es/p/botas"}, headers=auth).json()
    assert r["nombre"] == "Botas tácticas" and r["precio"] == 79.9 and enlace.IMG_NAME.match(r["imagen"])
    img = client.get(f"{API}/imagen/{r['imagen']}")
    assert img.status_code == 200 and img.headers["content-type"] == "image/jpeg"
    c = _carpeta(client, auth, "Airsoft")
    cosa = _cosa(client, auth, c["id"], r["nombre"], imagen=r["imagen"], precio=r["precio"])
    assert cosa["imagen"] == r["imagen"]
    assert client.post(f"{API}/cosas", json={"carpeta_id": c["id"], "nombre": "x", "imagen": "../../cc.db"}, headers=auth).status_code == 422
    assert client.post(f"{API}/enlace", json={"enlace": "https://bloquea.es/p"}, headers=auth).status_code == 502
    for mal in ("..%2Fcc.db", "abc.jpg", "0" * 32 + ".svg"):
        assert client.get(f"{API}/imagen/{mal}").status_code == 404


# ---------- foto subida a mano ----------

FOTOS = {
    "jpg": b"\xff\xd8\xff\xe0\x00\x10JFIF" + b"\x00" * 50,
    "png": b"\x89PNG\r\n\x1a\n" + b"\x00" * 50,
    "webp": b"RIFF\x30\x00\x00\x00WEBPVP8 " + b"\x00" * 50,
    "gif": b"GIF89a" + b"\x00" * 50,
}


def _sube(client, headers, data, tipo="application/octet-stream"):
    return client.post(f"{API}/imagen", content=data, headers=headers | {"Content-Type": tipo})


@pytest.mark.parametrize("ext", sorted(FOTOS))
def test_subir_foto_por_formato(client, auth, settings, ext):
    r = _sube(client, auth, FOTOS[ext])
    assert r.status_code == 200, r.text
    nombre = r.json()["imagen"]
    assert enlace.IMG_NAME.match(nombre) and nombre.endswith(f".{ext}")
    assert enlace.img_path(nombre).read_bytes() == FOTOS[ext]
    assert _sube(client, auth, FOTOS[ext]).json()["imagen"] == nombre  # mismo contenido, mismo archivo
    assert not [f for f in enlace.img_path(nombre).parent.iterdir() if f.name.endswith(".tmp")]
    img = client.get(f"{API}/imagen/{nombre}")
    assert img.status_code == 200 and img.content == FOTOS[ext]
    c = _carpeta(client, auth, "Fotos")
    assert _cosa(client, auth, c["id"], "Con foto", imagen=nombre)["imagen"] == nombre


def test_subir_foto_mira_el_contenido_no_el_tipo(client, auth):
    svg = b'<svg xmlns="http://www.w3.org/2000/svg"><script>alert(1)</script></svg>'
    for mal, tipo in ((svg, "image/svg+xml"), (svg, "image/png"), (b"<html><body>hola</body></html>", "image/jpeg"),
                      (b"%PDF-1.7", "image/png"), (b"RIFF\x00\x00\x00\x00WAVEfmt ", "image/webp")):
        r = _sube(client, auth, mal, tipo)
        assert r.status_code == 422 and "JPG" in r.json()["detail"], r.text
    assert _sube(client, auth, b"").status_code == 422
    # con el tipo de imagen que diga el navegador también vale si el contenido lo es
    assert _sube(client, auth, FOTOS["png"], "image/png").status_code == 200


def test_subir_foto_demasiado_grande(client, auth):
    r = _sube(client, auth, FOTOS["jpg"] + b"\x00" * enlace.MAX_IMG)
    assert r.status_code == 413 and "4 MB" in r.json()["detail"]
    justa = FOTOS["jpg"] + b"\x00" * (enlace.MAX_IMG - len(FOTOS["jpg"]))
    assert _sube(client, auth, justa).status_code == 200


def test_subir_foto_exige_sesion_y_csrf(client, auth):
    assert _sube(client, {"Origin": auth["Origin"]}, FOTOS["jpg"]).status_code in (401, 403)
    assert _sube(client, auth | {"Origin": "https://evil.example"}, FOTOS["jpg"]).status_code in (401, 403)
    client.post("/api/v1/auth/logout", headers=auth)
    assert _sube(client, auth, FOTOS["jpg"]).status_code == 401


# ---------- Jarvis ----------


def _accion(cap, p):
    return actions.request(cap, p, actor="jarvis", reason="prueba")


def test_jarvis_no_crea_carpetas_sin_permiso(client):
    r = _accion("compras.add", {"carpeta": "Ropa / Gym", "nombre": "Mallas"})
    assert r["status"] == "failed" and "Pregunta" in str(r)
    r = _accion("compras.add", {"carpeta": "Ropa / Gym", "nombre": "Mallas", "precio": 25, "crear_carpeta": True})
    assert r["status"] == "done"
    with dbm.session_scope() as s:
        assert {f.name for f in s.query(ShopFolder)} == {"Ropa", "Gym"}
    actions.undo(r["id"], "usuario")
    with dbm.session_scope() as s:
        assert s.query(ShopItem).count() == 0 and s.query(ShopFolder).count() == 0


def test_jarvis_anade_con_enlace_y_lee_totales(client, auth, tienda):
    c = _carpeta(client, auth, "Airsoft")
    r = _accion("compras.add", {"carpeta": "airsoft", "enlace": "https://www.tienda.es/p/botas", "cantidad": 2})
    assert r["status"] == "done"
    with dbm.session_scope() as s:
        i = s.query(ShopItem).one()
        assert (i.name, float(i.price), i.quantity, i.store, i.folder_id) == ("Botas tácticas", 79.9, 2, "Tienda Airsoft", c["id"])
        leido = gateway.TOOLS["compras.list"]({"carpeta": "Airsoft"}, s)
    assert leido["carpetas"][0]["total_pendiente"] == {"EUR": 159.8} and leido["cosas"][0]["nombre"] == "Botas tácticas"


def test_jarvis_marca_comprado_mueve_y_deshace(client, auth):
    a = _carpeta(client, auth, "Muebles")
    b = _carpeta(client, auth, "Salón", a["id"])
    i = _cosa(client, auth, a["id"], "Sofá", precio=499)
    r = _accion("compras.update", {"id": i["id"], "estado": "comprado", "pagado": 450, "carpeta": "Muebles / Salón"})
    assert r["status"] == "done"
    with dbm.session_scope() as s:
        x = s.get(ShopItem, i["id"])
        assert (x.status, float(x.paid), x.folder_id) == ("comprado", 450.0, b["id"])
    actions.undo(r["id"], "usuario")
    with dbm.session_scope() as s:
        x = s.get(ShopItem, i["id"])
        assert (x.status, x.paid, x.bought_on, x.folder_id, float(x.price)) == ("pendiente", None, None, a["id"], 499.0)
