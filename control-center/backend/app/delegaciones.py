"""Chat único: Jarvis orquesta y encarga trabajo a los asistentes de cada apartado.

Con el interruptor `chat.unico` (Ajustes), el panel tiene una sola conversación con Jarvis. Los asistentes de cada
apartado (Agenda, Educación, Finanzas…) dejan de tener chat propio y pasan a ser subagentes: Jarvis les encarga una
tarea con la capacidad `agente.encargar` y cada uno trabaja en su sesión, con sus propias lecturas y acciones (el
aislamiento por apartado se mantiene: Jarvis no gana permisos de nadie). Es igual para todos los motores, porque no
depende de los subagentes de cada CLI: cada encargo es un turno normal del especialista.

Cuando terminan todos los encargos de un turno de Jarvis, sus resultados vuelven a la conversación como un mensaje
del canal «encargo» y Jarvis responde con ellos. Los encargos van de uno en uno (el Host Agent solo deja dos turnos a
la vez y uno es el de Jarvis), y un turno que lee contenido de terceros contagia a sus encargos (sus acciones de
nivel 2 piden aprobación).
"""
import asyncio
import logging
import re
import unicodedata
import uuid
from dataclasses import replace

from fastapi import APIRouter, Depends, HTTPException
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from . import events
from .core import actions, modules, orchestrator
from .db import get_db, session_scope, utcnow
from .models import AgentRun, ChatSession, Delegacion, Message, RunToken
from .security import current_principal

log = logging.getLogger("cc.delegaciones")
router = APIRouter(prefix="/api/v1", dependencies=[Depends(current_principal)])
CAPACIDAD = "agente.encargar"
KIND = "delegacion"
CANAL = "encargo"
NS = uuid.UUID("0b5a3c52-2d55-4f8e-9a51-6c7f0e3d1a24")
MAX_PENDIENTES = 4   # encargos sin terminar en una conversación
MAX_RONDAS = 2       # encargos que salen de responder a otros encargos (evita bucles)
REINTENTOS = 8
ESPERA = 20          # segundos entre reintentos si el Host Agent está lleno
TAREA_MAX = 6000
RESULTADO_MAX = 6000
_cola = asyncio.Semaphore(1)
_tasks: set[asyncio.Task] = set()

ENCARGO = ("[Encargo de {{asistente}}]\n{tarea}\n\n"
           "Hazlo con lo que tienes en tu apartado y responde con el resultado para {{asistente}}: breve, con los datos que "
           "haya pedido. No puedes preguntar al usuario: si te falta algo, dilo en el resultado.")
GUIA = ("## Chat único: tus asistentes\n"
        "Eres el único chat del usuario. Cada apartado tiene su asistente, con acceso solo a lo suyo. Para algo que es de un "
        "apartado (leer sus datos o cambiar algo), encárgaselo con la acción `agente.encargar` "
        "(`{{\"asistente\": clave, \"tarea\": texto}}`): una tarea concreta y completa, porque no ve esta conversación. "
        "Puedes encargar a varios en el mismo turno. Tras encargar, dile al usuario en una frase a quién se lo has pedido y "
        "termina el turno: los resultados te llegarán en un mensaje «[Resultados de los encargos]» y entonces le respondes. "
        "Si el usuario menciona a un asistente (@clave), encárgale a él la parte que le toca.\n\nAsistentes disponibles:\n{lista}")


def chat_unico() -> bool:
    from .core.runs import ajustes
    return bool(ajustes.leer("chat").get("unico"))


def _norm(t: str) -> str:
    return "".join(c for c in unicodedata.normalize("NFD", t.lower()) if unicodedata.category(c) != "Mn")


def subagentes() -> list[dict]:
    """Los asistentes de apartado activos: clave, nombre (el de su módulo) y para qué sirven."""
    from .core.runs import AGENT_FILES, ROOT, ajustes
    act = modules.activos()
    out = []
    for clave in orchestrator.SECTIONS:
        if not modules.asistente_activo(clave, act):
            continue
        nombre = next((m.nombre for m in modules.MODULES.values() if clave in m.asistentes), clave.capitalize())
        desc = ""
        try:
            cab = (ROOT / AGENT_FILES[clave]).read_text(encoding="utf-8").split("\n---", 1)[0]
            m = re.search(r'^description:\s*"?(.*?)"?\s*$', cab, re.M)
            desc = ajustes.render(m.group(1)) if m else ""
        except (KeyError, OSError):
            pass
        out.append({"clave": clave, "nombre": nombre, "descripcion": desc})
    return out


def orquestador() -> orchestrator.Specialist:
    """Jarvis en el chat único: lo suyo de siempre más encargar a los asistentes de apartado."""
    lista = "\n".join(f"- `{s['clave']}` ({s['nombre']}): {s['descripcion']}" for s in subagentes()) or "- (ninguno activo)"
    base = orchestrator.DEFAULT
    return replace(base, capabilities=base.capabilities + (CAPACIDAD,), guia=GUIA.format(lista=lista))


def menciones(texto: str) -> list[dict]:
    """Los asistentes mencionados con @clave o @Nombre (sin tildes ni mayúsculas), en orden y sin repetir."""
    subs = subagentes()
    por_nombre = {_norm(s["clave"]): s for s in subs} | {_norm(s["nombre"]): s for s in subs}
    vistos, out = set(), []
    for m in re.finditer(r"(?<![\w@])@([\wÀ-ÿ-]+)", texto):
        s = por_nombre.get(_norm(m.group(1)))
        if s and s["clave"] not in vistos:
            vistos.add(s["clave"])
            out.append(s)
    return out


def aviso_menciones(texto: str) -> str:
    """Lo que se añade al mensaje para Jarvis cuando el usuario menciona asistentes (el mensaje guardado no cambia)."""
    ms = menciones(texto)
    if not ms:
        return texto
    nombres = ", ".join(f"{s['nombre']} (`{s['clave']}`)" for s in ms)
    return f"{texto}\n\n[El usuario menciona a: {nombres}. Encárgale a cada uno la parte que le toca con `agente.encargar`.]"


def _ronda(db: Session, run_id: str) -> int:
    """0 si el turno lo pidió el usuario; 1 si responde a encargos; 2 si responde a encargos de esa respuesta…"""
    n = 0
    while n <= MAX_RONDAS:
        padre = db.scalar(select(Delegacion.run_id).where(Delegacion.respuesta_run_id == run_id).limit(1))
        if padre is None:
            return n
        run_id, n = padre, n + 1
    return n


def _sesion_de(conversacion: str, asistente: str) -> str:
    return str(uuid.uuid5(NS, f"{conversacion}:{asistente}"))


def _vista(d: Delegacion) -> dict:
    return {"id": d.id, "asistente": d.asistente, "tarea": d.tarea, "estado": d.estado, "resultado": d.resultado,
            "run_id": d.run_id, "sesion_id": d.sesion_id, "creada": d.creada.isoformat() + "Z",
            "terminada": d.terminada.isoformat() + "Z" if d.terminada else None}


def _publicar(d: Delegacion, db: Session) -> None:
    events.publish("delegacion.changed", {"id": d.id, "session_id": d.conversacion_id, "estado": d.estado, "asistente": d.asistente}, db=db)


# ---------- la capacidad ----------


def encargar(p: dict, db: Session) -> dict:
    run_id = actions.RUN_ID.get()
    asistente, tarea = str(p.get("asistente") or "").strip(), str(p.get("tarea") or "").strip()
    if asistente not in orchestrator.SECTIONS or not modules.asistente_activo(asistente):
        raise ValueError(f"Asistente desconocido o desactivado. Disponibles: {', '.join(s['clave'] for s in subagentes())}")
    if not tarea:
        raise ValueError("Falta la tarea")
    if len(tarea) > TAREA_MAX:
        raise ValueError(f"La tarea es demasiado larga (máximo {TAREA_MAX} caracteres)")
    run = db.get(AgentRun, run_id) if run_id else None
    conv = db.get(ChatSession, run.session_id) if run and run.session_id else None
    if conv is None or conv.kind != "conversacion" or conv.description != "jarvis":
        raise ValueError("Solo se puede encargar desde el chat de Jarvis")
    if not chat_unico():
        raise ValueError("El chat único está desactivado")
    pendientes = db.scalar(select(func.count()).select_from(Delegacion).where(
        Delegacion.conversacion_id == conv.id, Delegacion.estado.in_(("en_cola", "trabajando"))))
    if pendientes >= MAX_PENDIENTES:
        raise ValueError(f"Ya hay {pendientes} encargos sin terminar: espera a que acaben")
    if _ronda(db, run_id) >= MAX_RONDAS:
        raise ValueError("Demasiados encargos encadenados: responde al usuario con lo que tienes")
    contaminada = bool(db.scalar(select(func.count()).select_from(RunToken).where(RunToken.run_id == run_id, RunToken.tainted.is_(True))))
    d = Delegacion(id=str(uuid.uuid4()), conversacion_id=conv.id, run_id=run_id, asistente=asistente, tarea=tarea,
                   sesion_id=_sesion_de(conv.id, asistente), contaminada=contaminada)
    db.add(d)
    db.flush()
    _publicar(d, db)
    did = d.id
    loop = events.loop()
    if loop is not None:
        loop.call_soon_threadsafe(_lanzar, did)
    return {"encargo": did, "asistente": asistente, "estado": "en_cola",
            "nota": "El resultado llegará en un mensaje aparte cuando termine. Termina tu turno."}


def _lanzar(did: str) -> None:
    t = asyncio.create_task(_trabajar(did))
    _tasks.add(t)
    t.add_done_callback(_tasks.discard)


def contaminado(run_id: str) -> bool:
    """El turno es de un encargo hecho desde un turno que leyó contenido de terceros."""
    with session_scope() as db:
        return bool(db.scalar(select(Delegacion.contaminada).where(Delegacion.sub_run_id == run_id).limit(1)))


async def _trabajar(did: str) -> None:
    from .core import runs
    for _ in range(50):  # la acción que lo creó confirma su transacción justo después de lanzarlo
        with session_scope() as db:
            if db.get(Delegacion, did) is not None:
                break
        await asyncio.sleep(0.1)
    with session_scope() as db:
        d = db.get(Delegacion, did)
        if d is None:
            log.warning("encargo %s desaparecido", did)
            return
        conv = db.get(ChatSession, d.conversacion_id)
        asistente, tarea, sid = d.asistente, d.tarea, d.sesion_id
        titulo = conv.name if conv else ""
    spec = orchestrator.SECTIONS[asistente]
    texto = runs.ajustes.render(ENCARGO).format(tarea=tarea)
    estado, resultado = "fallida", ""
    async with _cola:
        for intento in range(REINTENTOS):
            with session_scope() as db:
                d = db.get(Delegacion, did)
                if d.estado == "interrumpida":
                    return
            try:
                runs.ensure(spec, sid=sid, nombre=f"{spec.name} · {titulo}"[:120], kind=KIND)
                sid, run_id, route, _ = await asyncio.to_thread(runs.preparar, texto, "jarvis", specialist=spec, sid=sid, canal=CANAL, kind=KIND)
            except Exception as e:  # noqa: BLE001
                resultado = f"No se pudo preparar el encargo: {e}"[:500]
                break
            with session_scope() as db:
                d = db.get(Delegacion, did)
                d.estado, d.sub_run_id = "trabajando", run_id
                _publicar(d, db)
            await runs._execute(sid, run_id, texto, False, route)
            with session_scope() as db:
                r = db.get(AgentRun, run_id)
                st, err, res = r.status, r.error or "", r.result or ""
                lleno = st == "error" and "demasiadas sesiones" in err.lower()
                if lleno:  # el Host Agent estaba lleno: se borra el intento y se vuelve a probar
                    for m in db.scalars(select(Message).where(Message.run_id == run_id)):
                        db.delete(m)
                    db.delete(r)
            if lleno and intento < REINTENTOS - 1:
                await asyncio.sleep(ESPERA)
                continue
            estado = {"done": "hecha", "interrupted": "interrumpida"}.get(st, "fallida")
            resultado = res if st == "done" else (err or "Sin respuesta")
            break
    with session_scope() as db:
        d = db.get(Delegacion, did)
        if d.estado != "interrumpida":
            d.estado = estado
        d.resultado, d.terminada = resultado[-RESULTADO_MAX:], utcnow()
        _publicar(d, db)
    await _quizas_responder(did)


async def _quizas_responder(did: str) -> None:
    """Si era el último encargo pendiente de ese turno de Jarvis, le pasa los resultados para que responda."""
    from .core import runs
    with session_scope() as db:
        d = db.get(Delegacion, did)
        hermanas = list(db.scalars(select(Delegacion).where(Delegacion.run_id == d.run_id).order_by(Delegacion.creada)))
        if any(h.estado in ("en_cola", "trabajando") for h in hermanas) or any(h.respuesta_run_id for h in hermanas):
            return
        conv = db.get(ChatSession, d.conversacion_id)
        if conv is None or conv.status == "archived":
            return
        cid = conv.id
        nombres = {s["clave"]: s["nombre"] for s in subagentes()}
        partes = [f"### {nombres.get(h.asistente, h.asistente)} ({h.estado})\nTarea: {h.tarea[:500]}\n\n{h.resultado or '(sin resultado)'}" for h in hermanas]
        ids = [h.id for h in hermanas]
    texto = "[Resultados de los encargos]\n\n" + "\n\n".join(partes) + "\n\nResponde ahora al usuario con esto."
    try:
        r = await asyncio.to_thread(runs.submit, texto, "jarvis", specialist=orquestador(), sid=cid, canal=CANAL)
    except Exception as e:  # noqa: BLE001
        log.warning("no se pudo devolver los encargos a %s: %s", cid, e)
        return
    with session_scope() as db:
        for h in db.scalars(select(Delegacion).where(Delegacion.id.in_(ids))):
            h.respuesta_run_id = r["run_id"]


async def interrumpir(cid: str) -> list[str]:
    """Para los encargos sin terminar de una conversación (al interrumpir a Jarvis)."""
    from .adapters import hostagent
    with session_scope() as db:
        pend = list(db.scalars(select(Delegacion).where(Delegacion.conversacion_id == cid, Delegacion.estado.in_(("en_cola", "trabajando")))))
        parar = []
        for d in pend:
            if d.estado == "trabajando":
                parar.append(d.sesion_id)
                r = db.get(AgentRun, d.sub_run_id) if d.sub_run_id else None
                if r and r.status in ("queued", "running"):
                    r.status, r.ended_at, r.error = "interrupted", utcnow(), "Interrumpida desde el panel"
            d.estado, d.terminada, d.respuesta_run_id = "interrumpida", utcnow(), d.respuesta_run_id or "-"
            _publicar(d, db)
        ids = [d.id for d in pend]
    for sid in parar:
        try:
            await hostagent.call(f"/v1/sessions/{sid}/stop", method="POST")
        except Exception:  # noqa: BLE001
            pass
    return ids


actions.register(actions.Capability(CAPACIDAD, 1, encargar, "Encargar una tarea al asistente de un apartado",
                                    summary=lambda p: f"Encargo a {p.get('asistente')}: {str(p.get('tarea'))[:200]}"))


# ---------- rutas ----------


@router.get("/subagentes")
def listar_subagentes():
    """Los asistentes que se pueden mencionar en el chat único (los de los apartados activos)."""
    return {"chat_unico": chat_unico(), "subagentes": subagentes()}


@router.get("/conversaciones/{cid}/encargos")
def listar(cid: str, db: Session = Depends(get_db, scope="function")):
    """Los encargos de una conversación de Jarvis, en orden."""
    c = db.get(ChatSession, cid)
    if c is None or c.kind != "conversacion":
        raise HTTPException(404, "Conversación no encontrada")
    return [_vista(d) for d in db.scalars(select(Delegacion).where(Delegacion.conversacion_id == cid).order_by(Delegacion.creada))]


@router.get("/conversaciones/{cid}/encargos/{did}")
def ver(cid: str, did: str, db: Session = Depends(get_db, scope="function")):
    """Un encargo con lo que hizo el asistente (solo lectura): sus mensajes y pasos."""
    d = db.get(Delegacion, did)
    if d is None or d.conversacion_id != cid:
        raise HTTPException(404, "Encargo no encontrado")
    msgs = db.scalars(select(Message).where(Message.session_id == d.sesion_id, Message.run_id == d.sub_run_id).order_by(Message.id)) if d.sub_run_id else []
    return {"encargo": _vista(d),
            "mensajes": [{"id": m.id, "rol": m.role, "texto": m.content, "ts": m.created_at.isoformat() + "Z"} for m in msgs]}
