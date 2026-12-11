"""Chat único: Jarvis encarga trabajo a los asistentes de apartado y responde con sus resultados."""
import json
import time

import pytest
from fastapi import HTTPException

from app import db as dbm
from app import delegaciones
from app.core import gateway, runs
from app.models import AgentRun, ChatSession, Delegacion, Message, RunToken


@pytest.fixture()
def unico(config_instancia):
    (config_instancia / "chat.json").write_text(json.dumps({"unico": True}))
    return config_instancia


def _encargar(payload, asistente="agenda", tarea="Dime qué tareas tiene hoy"):
    """Lo que haría el MCP `pos` desde el contenedor de Jarvis."""
    run = gateway._run_of(payload["pos_token"])
    return gateway.call(gateway.CallIn(kind="action", name="agente.encargar", args={"asistente": asistente, "tarea": tarea}), run=run)["result"]


@pytest.fixture()
def motor(client, monkeypatch):
    """Jarvis encarga a Agenda; Agenda responde; con los resultados, Jarvis contesta al usuario."""
    vistos, opciones = [], {"lleno": 0, "contaminar": False}

    async def fake(payload):
        vistos.append(payload)
        p = payload["prompt"]
        if p.startswith("[Encargo"):
            if opciones["lleno"]:
                opciones["lleno"] -= 1
                raise HTTPException(429, "Hay demasiadas sesiones trabajando a la vez")
            texto = "Hoy tiene 3 tareas"
        elif p.startswith("[Resultados de los encargos]"):
            texto = "Tienes 3 tareas hoy, según Agenda"
        else:
            if opciones["contaminar"]:
                with dbm.session_scope() as db:
                    for t in db.query(RunToken).all():
                        t.tainted = True
            r = _encargar(payload)
            vistos.append({"accion": r})
            texto = "Se lo pido a Agenda"
        yield {"type": "result", "result": texto, "session_id": "12345678-1234-1234-1234-1234567890ab"}
    monkeypatch.setattr("app.sessions.hostagent_stream", fake)
    monkeypatch.setattr(runs.model_usage, "latest", lambda: {})
    monkeypatch.setattr(delegaciones, "ESPERA", 0)
    return vistos, opciones


def _crear(client, auth, asistente="jarvis", texto="hola"):
    r = client.post("/api/v1/conversaciones", json={"asistente": asistente, "texto": texto}, headers=auth)
    assert r.status_code == 200, r.text
    return r.json()["id"]


def _esperar_respuesta(cid: str) -> None:
    """Hasta que los encargos terminan y el turno de Jarvis con sus resultados también."""
    for _ in range(300):
        with dbm.session_scope() as db:
            ds = db.query(Delegacion).filter(Delegacion.conversacion_id == cid).all()
            pend = db.query(AgentRun).filter(AgentRun.session_id == cid, AgentRun.status.in_(("queued", "running"))).count()
            if ds and all(d.respuesta_run_id for d in ds) and not pend:
                return
        time.sleep(0.02)
    raise AssertionError("los encargos no terminaron")


def test_menciones():
    ms = delegaciones.menciones("Pregunta a @Agenda y a @educacion (no a @nadie ni a correo@agenda)")
    assert [m["clave"] for m in ms] == ["agenda", "tutor"]
    assert "@" not in delegaciones.aviso_menciones("hola") and "Agenda" in delegaciones.aviso_menciones("@agenda hola")


def test_jarvis_encarga_y_responde_con_el_resultado(client, auth, unico, motor):
    vistos, _ = motor
    cid = _crear(client, auth)
    r = client.post(f"/api/v1/conversaciones/{cid}/mensajes", json={"texto": "@agenda ¿qué tengo hoy?"}, headers=auth)
    assert r.status_code == 200, r.text
    _esperar_respuesta(cid)

    primero = vistos[0]
    assert "[El usuario menciona a: Agenda" in primero["prompt"] and "Chat único" in primero["system_prompt"]
    assert vistos[1]["accion"]["status"] == "done"

    encargos = client.get(f"/api/v1/conversaciones/{cid}/encargos").json()
    assert [(e["asistente"], e["estado"], e["resultado"]) for e in encargos] == [("agenda", "hecha", "Hoy tiene 3 tareas")]
    detalle = client.get(f"/api/v1/conversaciones/{cid}/encargos/{encargos[0]['id']}").json()
    assert [m["rol"] for m in detalle["mensajes"]] == ["user", "assistant"]
    assert detalle["mensajes"][0]["texto"].startswith("[Encargo de")

    conv = client.get(f"/api/v1/conversaciones/{cid}").json()
    textos = [(m["rol"], m["canal"], m["texto"][:30]) for m in conv["mensajes"]]
    assert textos[0] == ("user", "web", "@agenda ¿qué tengo hoy?")  # se guarda tal cual, sin la pista
    assert ("user", "encargo", "[Resultados de los encargos]\n\n") in textos
    assert conv["mensajes"][-1]["texto"] == "Tienes 3 tareas hoy, según Agenda"

    with dbm.session_scope() as db:  # el asistente trabaja en su propia sesión, que no sale en la lista de conversaciones
        sub = db.get(ChatSession, encargos[0]["sesion_id"])
        assert sub.kind == "delegacion" and "agenda.days" in sub.permissions["pos"]["tools"]
        assert "agente.encargar" not in sub.permissions["pos"]["capabilities"]
    assert all(c["asistente"] == "jarvis" for c in client.get("/api/v1/conversaciones").json())


def test_reintenta_si_el_host_agent_esta_lleno(client, auth, unico, motor):
    _, opciones = motor
    opciones["lleno"] = 2
    cid = _crear(client, auth)
    client.post(f"/api/v1/conversaciones/{cid}/mensajes", json={"texto": "¿qué tengo hoy?"}, headers=auth)
    _esperar_respuesta(cid)
    e = client.get(f"/api/v1/conversaciones/{cid}/encargos").json()[0]
    assert e["estado"] == "hecha"
    with dbm.session_scope() as db:  # los intentos fallidos no dejan rastro
        assert db.query(Message).filter(Message.session_id == e["sesion_id"]).count() == 2


def test_contenido_de_terceros_contagia_al_encargo(client, auth, unico, motor):
    vistos, opciones = motor
    opciones["contaminar"] = True
    cid = _crear(client, auth)
    client.post(f"/api/v1/conversaciones/{cid}/mensajes", json={"texto": "mira el correo y apúntalo"}, headers=auth)
    _esperar_respuesta(cid)
    with dbm.session_scope() as db:
        assert db.query(Delegacion).one().contaminada is True


def test_sin_chat_unico_no_se_encarga(client, auth, motor):
    vistos, _ = motor
    cid = _crear(client, auth)
    client.post(f"/api/v1/conversaciones/{cid}/mensajes", json={"texto": "¿qué tengo hoy?"}, headers=auth)
    for _ in range(200):
        if any("accion" in v for v in vistos):
            break
        time.sleep(0.02)
    accion = next(v["accion"] for v in vistos if "accion" in v)
    assert accion["status"] == "denied"  # Jarvis sin chat único no tiene la capacidad


def test_con_chat_unico_los_apartados_quedan_para_leer(client, auth, config_instancia, motor):
    vieja = _crear(client, auth, "tutor", "¿Cuándo entrego la PEC2?")
    (config_instancia / "chat.json").write_text(json.dumps({"unico": True}))
    assert client.get("/api/v1/instancia").json()["chat_unico"] is True
    r = client.post("/api/v1/conversaciones", json={"asistente": "agenda", "texto": "hola"}, headers=auth)
    assert r.status_code == 409
    assert client.get(f"/api/v1/conversaciones/{vieja}").status_code == 200
    r = client.post(f"/api/v1/conversaciones/{vieja}/mensajes", json={"texto": "otra"}, headers=auth)
    assert r.status_code == 409


def test_limites(client, auth, unico, monkeypatch):
    """Máximo de encargos pendientes y de rondas encadenadas."""
    monkeypatch.setattr(runs.model_usage, "latest", lambda: {})
    monkeypatch.setattr(runs.events, "loop", lambda: None)  # nada se ejecuta: todo se queda en cola
    cid = _crear(client, auth)
    r = client.post(f"/api/v1/conversaciones/{cid}/mensajes", json={"texto": "hola"}, headers=auth)
    run_id = r.json()["run_id"]
    token = gateway.issue_token(run_id, "jarvis", [], ["agente.encargar"])
    payload = {"pos_token": token}
    for _ in range(delegaciones.MAX_PENDIENTES):
        assert _encargar(payload)["status"] == "done"
    r = _encargar(payload)
    assert r["status"] == "failed" and "sin terminar" in r["error"]
    with dbm.session_scope() as db:  # este turno responde a encargos que respondían a otros: no puede encargar más
        db.query(Delegacion).update({"estado": "hecha"})
        db.add(Delegacion(id="a", conversacion_id=cid, run_id="r0", asistente="agenda", respuesta_run_id="r1", estado="hecha"))
        db.add(Delegacion(id="b", conversacion_id=cid, run_id="r1", asistente="agenda", respuesta_run_id=run_id, estado="hecha"))
    r = _encargar(payload)
    assert r["status"] == "failed" and "encadenados" in r["error"]
