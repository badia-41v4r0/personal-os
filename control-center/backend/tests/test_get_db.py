"""La sesión de la base se cierra (y hace commit) antes de responder, no después."""
from pathlib import Path

APP = Path(__file__).resolve().parents[1] / "app"


def test_ninguna_ruta_usa_get_db_con_el_alcance_por_defecto():
    malas = [f"{f.relative_to(APP)}" for f in APP.rglob("*.py") if "Depends(get_db)" in f.read_text(encoding="utf-8")]
    assert malas == [], 'Usa Depends(get_db, scope="function"): ' + ", ".join(malas)


def test_el_cambio_se_ve_al_releer_justo_despues(client, auth):
    # Lo que fallaba: crear y releer al momento (como hace la web) a veces no veía lo creado
    for n in range(20):
        r = client.post("/api/v1/me/compras/carpetas", json={"nombre": f"C{n}"}, headers=auth)
        assert r.status_code == 200
        assert any(c["nombre"] == f"C{n}" for c in client.get("/api/v1/me/compras").json()["carpetas"])
