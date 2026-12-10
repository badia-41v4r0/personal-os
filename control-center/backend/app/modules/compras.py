"""Compras: cosas que el usuario quiere comprar, ordenadas en un árbol libre de carpetas.

Cualquier carpeta puede tener subcarpetas y cosas (Airsoft; Ropa → Gym, Outfit verano; Muebles → Salón). Cada cosa
tiene precio por unidad, cantidad, enlace, tienda, talla o variante, prioridad y estado (pendiente, comprado,
descartado). Los totales de una carpeta suman lo pendiente de ella y de todas sus subcarpetas, por moneda.
"""
from collections import defaultdict
from datetime import date
from decimal import Decimal
from urllib.parse import urlsplit

from fastapi import APIRouter, Depends, HTTPException, Request
from fastapi.responses import FileResponse
from pydantic import BaseModel, Field
from sqlalchemy import func, select
from sqlalchemy.orm import Session

from .. import events
from ..core import memory
from ..db import get_db, utcnow
from ..models import ShopFolder, ShopItem
from ..security import Principal, current_principal, require_admin
from . import compras_enlace as enlace

router = APIRouter(prefix="/api/v1/me/compras", dependencies=[Depends(current_principal)])
# Guarda en la base ANTES de responder: con el alcance por defecto («request») el commit llega después de enviar la
# respuesta, y la web, que relee justo después de cada cambio, a veces veía la lista sin el cambio.
DB = Depends(get_db, scope="function")

STATUSES = ("pendiente", "comprado", "descartado")
PRIORITIES = ("alta", "normal", "baja")
MAX_DEPTH = 6  # niveles de carpetas; de sobra para Ropa → Outfits → Boda


def _line(text, n: int) -> str:
    return " ".join(str(text or "").split())[:n]


def _money(x: Decimal | None) -> float | None:
    return None if x is None else float(x)


def _url(u: str) -> str:
    u = (u or "").strip()
    if not u:
        return ""
    p = urlsplit(u)
    if p.scheme not in ("http", "https") or not p.hostname:
        raise ValueError("El enlace tiene que empezar por http:// o https://")
    return u[:2000]


def store_from_url(u: str) -> str:
    host = (urlsplit(u).hostname or "").lower()
    return host[4:] if host.startswith("www.") else host


# ---------- carpetas ----------


def _folders(db: Session) -> dict[int, ShopFolder]:
    return {f.id: f for f in db.scalars(select(ShopFolder))}


def _children(fs: dict[int, ShopFolder]) -> dict[int | None, list[int]]:
    ch: dict[int | None, list[int]] = defaultdict(list)
    for f in sorted(fs.values(), key=lambda f: (f.position, f.id)):
        ch[f.parent_id].append(f.id)
    return ch


def descendants(fs: dict[int, ShopFolder], fid: int) -> list[int]:
    """La carpeta y todas las de debajo."""
    ch, out, pila = _children(fs), [], [fid]
    while pila:
        x = pila.pop()
        out.append(x)
        pila.extend(ch.get(x, []))
    return out


def depth(fs: dict[int, ShopFolder], fid: int | None) -> int:
    n = 0
    while fid is not None:
        n += 1
        fid = fs[fid].parent_id
    return n


def path(fs: dict[int, ShopFolder], fid: int) -> list[str]:
    out = []
    x: int | None = fid
    while x is not None:
        out.append(fs[x].name)
        x = fs[x].parent_id
    return out[::-1]


def _height(fs: dict[int, ShopFolder], fid: int) -> int:
    """Niveles que ocupa la carpeta con lo que tiene debajo (1 si no tiene subcarpetas)."""
    ch = _children(fs)

    def h(x):
        return 1 + max((h(c) for c in ch.get(x, [])), default=0)
    return h(fid)


def _check_name(db: Session, name: str, parent_id: int | None, skip: int | None = None) -> str:
    name = _line(name, 120)
    if not name:
        raise ValueError("Falta el nombre")
    q = select(ShopFolder).where(func.lower(ShopFolder.name) == name.lower(),
                                 ShopFolder.parent_id.is_(None) if parent_id is None else ShopFolder.parent_id == parent_id)
    if any(f.id != skip for f in db.scalars(q)):
        raise ValueError(f"Ya hay una carpeta «{name}» ahí")
    return name


def create_folder(db: Session, *, nombre: str, padre_id: int | None = None, icono: str = "", color: str = "",
                  actor: str = "") -> ShopFolder:
    fs = _folders(db)
    if padre_id is not None and padre_id not in fs:
        raise LookupError("La carpeta de arriba no existe")
    if depth(fs, padre_id) >= MAX_DEPTH:
        raise ValueError(f"Como mucho {MAX_DEPTH} niveles de carpetas")
    name = _check_name(db, nombre, padre_id)
    pos = max((f.position for f in fs.values() if f.parent_id == padre_id), default=-1) + 1
    f = ShopFolder(name=name, parent_id=padre_id, icon=_line(icono, 16), color=_line(color, 16), position=pos)
    db.add(f)
    db.flush()
    events.audit(db, actor or "panel", "compras.folder.create", " / ".join(path({**fs, f.id: f}, f.id))[:255])
    return f


def update_folder(db: Session, f: ShopFolder, cambios: dict, actor: str = "") -> dict:
    """nombre, icono, color o padre_id (mover). Devuelve lo que había antes."""
    fs = _folders(db)
    antes = {"nombre": f.name, "icono": f.icon, "color": f.color, "padre_id": f.parent_id}
    padre = cambios.get("padre_id", f.parent_id)
    if "padre_id" in cambios and padre != f.parent_id:
        if padre is not None and padre not in fs:
            raise LookupError("La carpeta de destino no existe")
        if padre in descendants(fs, f.id):
            raise ValueError("No se puede meter una carpeta dentro de sí misma")
        if depth(fs, padre) + _height(fs, f.id) > MAX_DEPTH:
            raise ValueError(f"Como mucho {MAX_DEPTH} niveles de carpetas")
    if "nombre" in cambios or "padre_id" in cambios:
        f.name = _check_name(db, cambios.get("nombre", f.name), padre, skip=f.id)
    if padre != f.parent_id:
        f.parent_id = padre
        f.position = max((x.position for x in fs.values() if x.parent_id == padre and x.id != f.id), default=-1) + 1
    if "icono" in cambios:
        f.icon = _line(cambios["icono"], 16)
    if "color" in cambios:
        f.color = _line(cambios["color"], 16)
    f.updated_at = utcnow()
    events.audit(db, actor or "panel", "compras.folder.update", f.name, **{k: str(v)[:80] for k, v in cambios.items()})
    return antes


def delete_folder(db: Session, f: ShopFolder, *, mover_a: int | None = None, borrar_todo: bool = False, actor: str = "") -> dict:
    """Si tiene algo dentro hay que decir qué hacer: moverlo a otra carpeta (subcarpetas y cosas) o borrarlo todo."""
    fs = _folders(db)
    ids = descendants(fs, f.id)
    n_cosas = db.scalar(select(func.count()).select_from(ShopItem).where(ShopItem.folder_id == f.id)) or 0
    subs = [x for x in fs.values() if x.parent_id == f.id]
    if (n_cosas or subs) and not borrar_todo:
        if mover_a is None:
            raise ValueError(f"Tiene {n_cosas} cosas y {len(subs)} subcarpetas: elige a qué carpeta moverlas o bórralo todo")
        if mover_a not in fs or mover_a in ids:
            raise ValueError("Elige otra carpeta de destino")
        for s in subs:
            if depth(fs, mover_a) + _height(fs, s.id) > MAX_DEPTH:
                raise ValueError(f"Como mucho {MAX_DEPTH} niveles de carpetas")
            update_folder(db, s, {"padre_id": mover_a}, actor)
        for i in db.scalars(select(ShopItem).where(ShopItem.folder_id == f.id)):
            i.folder_id = mover_a
        ids = [f.id]
    borradas = 0
    for i in db.scalars(select(ShopItem).where(ShopItem.folder_id.in_(ids))):
        db.delete(i)
        borradas += 1
    db.flush()
    for fid in reversed(ids):  # de las hojas hacia arriba, una a una (la base borra en cascada si no)
        db.delete(fs[fid])
        db.flush()
    events.audit(db, actor or "panel", "compras.folder.delete", f.name, carpetas=str(len(ids)), cosas=str(borradas))
    return {"carpetas": len(ids), "cosas": borradas}


# ---------- cosas ----------


ITEM_FIELDS = {"nombre": "name", "carpeta_id": "folder_id", "enlace": "url", "tienda": "store", "precio": "price",
               "moneda": "currency", "cantidad": "quantity", "variante": "variant", "prioridad": "priority",
               "estado": "status", "comprado_el": "bought_on", "pagado": "paid", "nota": "note", "imagen": "image"}


def _clean_item(db: Session, k: str, v):
    if k == "nombre":
        v = _line(v, 300)
        if not v:
            raise ValueError("Falta el nombre")
    elif k == "carpeta_id":
        if v is None or db.get(ShopFolder, int(v)) is None:
            raise LookupError("La carpeta no existe")
        v = int(v)
    elif k == "enlace":
        v = _url(v)
    elif k == "tienda":
        v = _line(v, 120)
    elif k in ("precio", "pagado"):
        if v is not None:
            v = Decimal(str(v)).quantize(Decimal("0.01"))
            if v < 0:
                raise ValueError("El precio no puede ser negativo")
    elif k == "moneda":
        v = str(v or "EUR").upper()
        if len(v) != 3 or not v.isalpha():
            raise ValueError("Moneda no válida (EUR, USD…)")
    elif k == "cantidad":
        v = int(v)
        if not 1 <= v <= 999:
            raise ValueError("La cantidad va de 1 a 999")
    elif k == "variante":
        v = _line(v, 120)
    elif k == "prioridad":
        if v not in PRIORITIES:
            raise ValueError("Prioridad no válida (alta, normal, baja)")
    elif k == "estado":
        if v not in STATUSES:
            raise ValueError("Estado no válido (pendiente, comprado, descartado)")
    elif k == "imagen":
        v = v or ""
        if v and (not enlace.IMG_NAME.match(v) or not enlace.img_path(v).is_file()):
            raise ValueError("Imagen no válida")
    elif k == "nota":
        v = str(v or "")[:4000]
    return v


def _apply_status(i: ShopItem, estado: str, cambios: dict) -> None:
    i.status = estado
    if estado == "comprado":
        if "comprado_el" not in cambios and not i.bought_on:
            i.bought_on = date.today().isoformat()
    elif "comprado_el" not in cambios:
        i.bought_on = None
        if "pagado" not in cambios:
            i.paid = None


def create_item(db: Session, *, carpeta_id: int, nombre: str, actor: str = "", **campos) -> ShopItem:
    datos = {"carpeta_id": carpeta_id, "nombre": nombre, **{k: v for k, v in campos.items() if v is not None}}
    limpio = {k: _clean_item(db, k, v) for k, v in datos.items() if k in ITEM_FIELDS}
    i = ShopItem(status="pendiente")
    for k, v in limpio.items():
        if k != "estado":
            setattr(i, ITEM_FIELDS[k], v)
    if i.url and not i.store:
        i.store = store_from_url(i.url)[:120]
    i.position = (db.scalar(select(func.max(ShopItem.position)).where(ShopItem.folder_id == i.folder_id)) or 0) + 1
    _apply_status(i, limpio.get("estado", "pendiente"), limpio)
    db.add(i)
    db.flush()
    memory.log_event(db, "compras", f"cosa.{i.status}", i.name)
    events.audit(db, actor or "panel", "compras.item.create", i.name[:255], carpeta=str(i.folder_id))
    return i


def update_item(db: Session, i: ShopItem, cambios: dict, actor: str = "") -> dict:
    """Devuelve lo que había antes (para deshacer)."""
    limpio = {k: _clean_item(db, k, v) for k, v in cambios.items() if k in ITEM_FIELDS}
    antes = {k: getattr(i, col) for k, col in ITEM_FIELDS.items() if k in limpio}
    if "estado" in limpio:
        antes |= {"comprado_el": i.bought_on, "pagado": i.paid}
    for k, v in limpio.items():
        if k != "estado":
            setattr(i, ITEM_FIELDS[k], v)
    if "carpeta_id" in limpio and antes["carpeta_id"] != i.folder_id:
        i.position = (db.scalar(select(func.max(ShopItem.position)).where(ShopItem.folder_id == i.folder_id)) or 0) + 1
    if "estado" in limpio and limpio["estado"] != antes["estado"]:
        _apply_status(i, limpio["estado"], limpio)
        memory.log_event(db, "compras", f"cosa.{i.status}", i.name)
    i.updated_at = utcnow()
    events.audit(db, actor or "panel", "compras.item.update", i.name[:255], **{k: str(v)[:80] for k, v in cambios.items()})
    return {k: (float(v) if isinstance(v, Decimal) else v) for k, v in antes.items()}


def delete_item(db: Session, i: ShopItem, actor: str = "") -> None:
    events.audit(db, actor or "panel", "compras.item.delete", i.name[:255])
    db.delete(i)


def reorder(db: Session, model, ids: list[int]) -> None:
    """Pone las posiciones en el orden dado (hermanos de una misma carpeta)."""
    objs = {o.id: o for o in db.scalars(select(model).where(model.id.in_(ids)))}
    if len(objs) != len(set(ids)):
        raise LookupError("Alguno no existe")
    padres = {o.parent_id if model is ShopFolder else o.folder_id for o in objs.values()}
    if len(padres) > 1:
        raise ValueError("Solo se ordenan los de una misma carpeta")
    for n, oid in enumerate(ids):
        objs[oid].position = n


# ---------- vistas ----------


def item_view(i: ShopItem) -> dict:
    total = None if i.price is None else i.price * i.quantity
    return {"id": i.id, "carpeta_id": i.folder_id, "nombre": i.name, "enlace": i.url, "tienda": i.store,
            "precio": _money(i.price), "moneda": i.currency, "cantidad": i.quantity, "total": _money(total),
            "variante": i.variant, "imagen": i.image, "prioridad": i.priority, "estado": i.status,
            "comprado_el": i.bought_on, "pagado": _money(i.paid), "nota": i.note, "posicion": i.position,
            "creado": i.created_at.isoformat() if i.created_at else None,
            "actualizado": i.updated_at.isoformat() if i.updated_at else None}


def folders_view(db: Session) -> list[dict]:
    """Carpetas en orden de árbol (padre antes que hijas) con lo pendiente propio y el total con subcarpetas."""
    fs = _folders(db)
    propio: dict[int, dict] = defaultdict(lambda: {"pendientes": 0, "sin_precio": 0, "comprados": 0, "totales": defaultdict(Decimal)})
    for i in db.scalars(select(ShopItem).where(ShopItem.status != "descartado")):
        p = propio[i.folder_id]
        if i.status == "comprado":
            p["comprados"] += 1
            continue
        p["pendientes"] += 1
        if i.price is None:
            p["sin_precio"] += 1
        else:
            p["totales"][i.currency] += i.price * i.quantity
    ch = _children(fs)
    out = []

    def visita(fid: int, nivel: int) -> dict:
        f = fs[fid]
        own = propio[fid]
        acc = {"pendientes": own["pendientes"], "sin_precio": own["sin_precio"], "comprados": own["comprados"],
               "totales": defaultdict(Decimal, own["totales"])}
        fila = {"id": f.id, "padre_id": f.parent_id, "nombre": f.name, "icono": f.icon, "color": f.color,
                "posicion": f.position, "nivel": nivel, "ruta": path(fs, fid), "subcarpetas": len(ch.get(fid, [])),
                "cosas": own["pendientes"] + own["comprados"]}
        out.append(fila)
        for c in ch.get(fid, []):
            sub = visita(c, nivel + 1)
            for k in ("pendientes", "sin_precio", "comprados"):
                acc[k] += sub[k]
            for m, v in sub["totales"].items():
                acc["totales"][m] += v
        fila |= {"pendientes": acc["pendientes"], "sin_precio": acc["sin_precio"], "comprados": acc["comprados"],
                 "total_pendiente": {m: float(v) for m, v in sorted(acc["totales"].items())}}
        return acc

    for raiz in ch.get(None, []):
        visita(raiz, 0)
    return out


def items_listing(db: Session, carpeta_id: int | None = None, estado: str | None = None, con_subcarpetas: bool = True) -> list[dict]:
    q = select(ShopItem)
    if carpeta_id is not None:
        fs = _folders(db)
        if carpeta_id not in fs:
            raise LookupError("La carpeta no existe")
        ids = descendants(fs, carpeta_id) if con_subcarpetas else [carpeta_id]
        q = q.where(ShopItem.folder_id.in_(ids))
    if estado:
        q = q.where(ShopItem.status == estado)
    orden = {"alta": 0, "normal": 1, "baja": 2}
    items = sorted(db.scalars(q), key=lambda i: (i.folder_id, orden.get(i.priority, 1), i.position, i.id))
    return [item_view(i) for i in items]


# ---------- API ----------


class FolderIn(BaseModel):
    nombre: str = Field(min_length=1, max_length=120)
    padre_id: int | None = Field(default=None, ge=1)
    icono: str = Field(default="", max_length=16)
    color: str = Field(default="", max_length=16)


class FolderPatch(BaseModel):
    nombre: str | None = Field(default=None, min_length=1, max_length=120)
    padre_id: int | None = Field(default=None, ge=1)
    icono: str | None = Field(default=None, max_length=16)
    color: str | None = Field(default=None, max_length=16)


_PRECIO = dict(default=None, ge=0, le=10_000_000)


class ItemIn(BaseModel):
    carpeta_id: int = Field(ge=1)
    nombre: str = Field(min_length=1, max_length=300)
    enlace: str = Field(default="", max_length=2000)
    tienda: str = Field(default="", max_length=120)
    precio: float | None = Field(**_PRECIO)
    moneda: str = Field(default="EUR", pattern="^[A-Za-z]{3}$")
    cantidad: int = Field(default=1, ge=1, le=999)
    variante: str = Field(default="", max_length=120)
    prioridad: str = Field(default="normal", pattern="^(alta|normal|baja)$")
    estado: str = Field(default="pendiente", pattern="^(pendiente|comprado|descartado)$")
    nota: str = Field(default="", max_length=4000)
    imagen: str = Field(default="", max_length=80)


class ItemPatch(BaseModel):
    carpeta_id: int | None = Field(default=None, ge=1)
    nombre: str | None = Field(default=None, min_length=1, max_length=300)
    enlace: str | None = Field(default=None, max_length=2000)
    tienda: str | None = Field(default=None, max_length=120)
    precio: float | None = Field(**_PRECIO)
    moneda: str | None = Field(default=None, pattern="^[A-Za-z]{3}$")
    cantidad: int | None = Field(default=None, ge=1, le=999)
    variante: str | None = Field(default=None, max_length=120)
    prioridad: str | None = Field(default=None, pattern="^(alta|normal|baja)$")
    estado: str | None = Field(default=None, pattern="^(pendiente|comprado|descartado)$")
    comprado_el: str | None = Field(default=None, pattern=r"^\d{4}-\d{2}-\d{2}$")
    pagado: float | None = Field(**_PRECIO)
    nota: str | None = Field(default=None, max_length=4000)
    imagen: str | None = Field(default=None, max_length=80)


class OrdenIn(BaseModel):
    carpetas: list[int] = Field(default_factory=list, max_length=500)
    cosas: list[int] = Field(default_factory=list, max_length=2000)


def _errores(fn, *a, **k):
    try:
        return fn(*a, **k)
    except LookupError as e:
        raise HTTPException(404, str(e)) from e
    except ValueError as e:
        raise HTTPException(409 if "Ya hay" in str(e) or "Tiene " in str(e) else 422, str(e)) from e


def _folder(db: Session, fid: int) -> ShopFolder:
    f = db.get(ShopFolder, fid)
    if f is None:
        raise HTTPException(404, "Carpeta no encontrada")
    return f


def _item(db: Session, iid: int) -> ShopItem:
    i = db.get(ShopItem, iid)
    if i is None:
        raise HTTPException(404, "No encontrado")
    return i


_NO_NULOS = {"nombre", "carpeta_id", "enlace", "tienda", "moneda", "cantidad", "variante", "prioridad", "estado", "nota", "icono", "color", "imagen"}


def _sin_nulos(d: dict) -> dict:
    """En un PATCH, null solo vale para borrar el precio, lo pagado, la fecha o sacar la carpeta a la raíz."""
    return {k: v for k, v in d.items() if v is not None or k not in _NO_NULOS}


@router.get("")
def resumen(db: Session = DB):
    return {"carpetas": folders_view(db), "cosas": items_listing(db)}


@router.get("/cosas")
def cosas(carpeta: int | None = None, estado: str | None = None, db: Session = DB):
    if estado and estado not in STATUSES:
        raise HTTPException(422, "Estado no válido")
    return _errores(items_listing, db, carpeta, estado)


@router.post("/carpetas")
def nueva_carpeta(body: FolderIn, p: Principal = Depends(require_admin), db: Session = DB):
    f = _errores(create_folder, db, actor=p.name, **body.model_dump())
    return next(x for x in folders_view(db) if x["id"] == f.id)


@router.patch("/carpetas/{fid}")
def editar_carpeta(fid: int, body: FolderPatch, p: Principal = Depends(require_admin), db: Session = DB):
    f = _folder(db, fid)
    _errores(update_folder, db, f, _sin_nulos(body.model_dump(exclude_unset=True)), p.name)
    db.flush()
    return next(x for x in folders_view(db) if x["id"] == f.id)


@router.delete("/carpetas/{fid}")
def borrar_carpeta(fid: int, mover_a: int | None = None, borrar_todo: bool = False,
                   p: Principal = Depends(require_admin), db: Session = DB):
    f = _folder(db, fid)
    return {"ok": True, **_errores(delete_folder, db, f, mover_a=mover_a, borrar_todo=borrar_todo, actor=p.name)}


@router.post("/cosas")
def nueva_cosa(body: ItemIn, p: Principal = Depends(require_admin), db: Session = DB):
    return item_view(_errores(create_item, db, actor=p.name, **body.model_dump()))


@router.patch("/cosas/{iid}")
def editar_cosa(iid: int, body: ItemPatch, p: Principal = Depends(require_admin), db: Session = DB):
    i = _item(db, iid)
    _errores(update_item, db, i, _sin_nulos(body.model_dump(exclude_unset=True)), p.name)
    return item_view(i)


@router.delete("/cosas/{iid}")
def borrar_cosa(iid: int, p: Principal = Depends(require_admin), db: Session = DB):
    delete_item(db, _item(db, iid), p.name)
    return {"ok": True}


@router.post("/orden")
def ordenar(body: OrdenIn, p: Principal = Depends(require_admin), db: Session = DB):
    if body.carpetas:
        _errores(reorder, db, ShopFolder, body.carpetas)
    if body.cosas:
        _errores(reorder, db, ShopItem, body.cosas)
    return {"ok": True}


class EnlaceIn(BaseModel):
    enlace: str = Field(min_length=1, max_length=2000)


@router.post("/enlace")
def leer_enlace(body: EnlaceIn, p: Principal = Depends(require_admin)):
    """Datos del producto que publica la tienda (para rellenar el formulario). No guarda nada salvo la imagen."""
    try:
        url = _url(body.enlace)
        return {"enlace": url, **enlace.preview(url)}
    except ValueError as e:
        raise HTTPException(422, str(e)) from e
    except enlace.EnlaceError as e:
        raise HTTPException(502, str(e)) from e


@router.post("/imagen")
async def subir_imagen(request: Request, _: Principal = Depends(require_admin)):
    """Foto subida a mano (cuerpo binario, hasta 4 MB). Se mira el contenido, no el tipo que diga el navegador. No la
    pone en ninguna cosa: devuelve su nombre y el formulario la guarda con la cosa, igual que la del enlace."""
    demasiado = HTTPException(413, "La foto pasa de 4 MB: prueba con una más pequeña")
    if int(request.headers.get("content-length") or 0) > enlace.MAX_IMG:
        raise demasiado
    data = bytearray()
    async for chunk in request.stream():
        data += chunk
        if len(data) > enlace.MAX_IMG:
            raise demasiado
    if not data:
        raise HTTPException(422, "No ha llegado ninguna imagen")
    name = enlace.store_image(bytes(data))
    if not name:
        raise HTTPException(422, "Eso no es una foto válida: usa JPG, PNG, WebP o GIF")
    return {"imagen": name}


@router.get("/imagen/{name}")
def imagen(name: str):
    if not enlace.IMG_NAME.match(name) or not enlace.img_path(name).is_file():
        raise HTTPException(404, "Sin imagen")
    ext = name.rsplit(".", 1)[1]
    media = next(t for t, e in enlace.IMG_TYPES.items() if e == ext)
    return FileResponse(enlace.img_path(name), media_type=media,
                        headers={"Cache-Control": "private, max-age=2592000, immutable", "X-Content-Type-Options": "nosniff"})
