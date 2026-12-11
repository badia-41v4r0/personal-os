"""Resumen para los widgets y la vista rápida de las apps: lo justo, ligero y sin datos inventados.

Los widgets de iOS se refrescan cuando el sistema quiere (a veces horas después), así que cada dato lleva la hora a
la que se calculó y la app enseña «hace X» si es viejo. Los apartados apagados no aparecen.
"""
import asyncio
from datetime import datetime, timezone

from fastapi import APIRouter, Depends
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from . import agenda as agenda_mod
from .core import modules
from .db import get_db
from .models import Action, Notification
from .modules import home
from .security import current_principal

router = APIRouter(prefix="/api/v1", dependencies=[Depends(current_principal)])
MAX = 3


@router.get("/resumen")
async def resumen(db: Session = Depends(get_db, scope="function")):
    """Próximos eventos de hoy, tareas, entregas y lo que espera al usuario (avisos sin leer y decisiones)."""
    ahora = datetime.now(timezone.utc).astimezone(home.TZ)
    hoy, act = ahora.date(), modules.activos()
    out: dict = {"generado": ahora.isoformat(timespec="minutes"), "saludo": home.saludo(ahora.hour),
                 "nombre": home.ajustes.nombre_usuario(), "fecha": hoy.isoformat()}
    uni = agenda_mod.uni_semana() if "educacion" in act else {}
    if "agenda" in act:
        loop = asyncio.get_running_loop()
        cal = await loop.run_in_executor(None, agenda_mod._cached, "cal0", lambda: agenda_mod.calendario(0))
        hora = ahora.strftime("%H:%M")
        eventos = [e for e in home.agenda_hoy(cal["eventos"], {}, hoy) if e["hora"] and (e["fin"] or e["hora"]) >= hora]
        out["agenda"] = {"proximos": eventos[:MAX], "quedan": len(eventos), "error": cal["error"]}
    tareas = agenda_mod.tasks()["pendientes"]
    out["tareas"] = {"pendientes": len(tareas), "atrasadas": sum(1 for t in tareas if t["atrasada"]),
                     "foco": home.foco(uni, tareas, hoy)}
    if "educacion" in act:
        out["estudios"] = home.estudios_resumen(uni, hoy)
    out["avisos"] = {"sin_leer": db.scalar(select(func.count()).select_from(Notification).where(Notification.read_at.is_(None))),
                     "por_decidir": db.scalar(select(func.count()).select_from(Action).where(Action.status == "pending"))}
    return out
