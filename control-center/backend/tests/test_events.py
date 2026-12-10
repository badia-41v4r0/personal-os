import pytest
from starlette.websockets import WebSocketDisconnect

from app import events
from tests.conftest import ORIGIN


def test_eventos_rest_y_reanudacion(client, auth):
    a = events.publish("prueba.uno", {"n": 1})
    b = events.publish("prueba.dos", {"n": 2})
    got = client.get(f"/api/v1/events?after={a['id']}").json()
    assert [e["id"] for e in got] == [b["id"]]


def test_ws_rechaza_origen_ajeno(client, auth):
    cookie = f"cc_session={client.cookies.get('cc_session')}"
    with pytest.raises(WebSocketDisconnect) as e:
        with client.websocket_connect("/api/v1/ws", headers={"Origin": "https://malo.example", "Cookie": cookie}) as ws:
            ws.receive_json()
    assert e.value.code == 4401


def test_ws_rechaza_sin_sesion(client):
    client.cookies.clear()
    with pytest.raises(WebSocketDisconnect):
        with client.websocket_connect("/api/v1/ws", headers={"Origin": ORIGIN}) as ws:
            ws.receive_json()


def test_ws_backlog_y_vivo(client, auth):
    first = events.publish("prueba.antes", {})
    cookie = f"cc_session={client.cookies.get('cc_session')}"
    with client.websocket_connect(f"/api/v1/ws?after={first['id'] - 1}",
                                  headers={"Origin": ORIGIN, "Cookie": cookie}) as ws:
        assert ws.receive_json()["type"] == "prueba.antes"
        events.publish("prueba.despues", {"x": 1})
        assert ws.receive_json()["type"] == "prueba.despues"


def test_auditoria_se_escribe_al_confirmar(client):
    """La fila (y el candado que ordena la cadena) llegan con el commit: auditar no retiene nada a mitad de petición."""
    from sqlalchemy import func, select

    from app.db import session_scope
    from app.models import AuditLog

    with session_scope() as db:
        antes = db.scalar(select(func.count()).select_from(AuditLog))
    with session_scope() as db:
        events.audit(db, "prueba", "prueba.uno", "a")
        events.audit(db, "prueba", "prueba.dos", "b")
        assert db.scalar(select(func.count()).select_from(AuditLog)) == antes  # aún no
    with pytest.raises(RuntimeError):
        with session_scope() as db:
            events.audit(db, "prueba", "prueba.deshecha", "c")
            raise RuntimeError
    with session_scope() as db:
        filas = db.scalars(select(AuditLog).order_by(AuditLog.id.desc()).limit(2)).all()
        assert [f.action for f in filas] == ["prueba.dos", "prueba.uno"]
        assert filas[0].prev_hash == filas[1].hash
        assert db.scalar(select(func.count()).select_from(AuditLog)) == antes + 2
        assert events.verify_chain(db)["ok"]
