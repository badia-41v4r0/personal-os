"""Apps nativas (iPhone, Mac y Windows): cómo entran y cómo se gestionan sus sesiones.

Una app entra de dos formas, y las dos le dan un token propio (`Authorization: Bearer …`):
- con usuario y contraseña (`/auth/app/login`), con el mismo bloqueo tras fallos que el panel;
- con un código de emparejamiento de un solo uso que el usuario saca desde el panel (`/auth/app/codigo`) y que caduca a
  los 5 minutos (`/auth/app/canjear`). Así no hace falta teclear la contraseña en el móvil.
Cada app aparece en Ajustes → Tú y tu cuenta → Dispositivos, desde donde se revoca. Cambiar la contraseña las cierra todas.
"""
import hashlib
import hmac
import secrets
import threading
import time

from fastapi import APIRouter, Depends, HTTPException, Request
from fastapi.responses import RedirectResponse
from pydantic import BaseModel, Field
from sqlalchemy import select
from sqlalchemy.orm import Session

from .. import events
from ..config import ROOT, get_settings
from ..db import get_db
from ..models import AuthSession, User
from ..security import APP, COOKIE, Principal, authenticate, client_ip, create_session, current_principal

router = APIRouter(prefix="/api/v1")

API_VERSION = 1  # sube solo con cambios que rompan a las apps; lo nuevo y compatible no la cambia
PLATAFORMAS = "^(ios|macos|windows)$"
CODIGO_SEGUNDOS = 300
CODIGO_LETRAS = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"  # sin 0/O ni 1/I/L, que se confunden al teclearlas
MAX_FALLOS = 5  # tras estos canjes fallidos seguidos se anulan todos los códigos pendientes


def _version() -> str:
    f = ROOT / "VERSION"
    return f.read_text().strip() if f.exists() else "0"


@router.get("/info")
def info():
    """Pública: la app la llama al poner la dirección del servidor para saber que es un Personal OS y si lo entiende."""
    return {"producto": "Personal OS", "version": _version(), "api": API_VERSION}


class Dispositivo(BaseModel):
    device_name: str = Field(min_length=1, max_length=80)
    platform: str = Field(pattern=PLATAFORMAS)


class AppLoginIn(Dispositivo):
    username: str = Field(min_length=1, max_length=64)
    password: str = Field(min_length=1, max_length=256)


class CanjeIn(Dispositivo):
    codigo: str = Field(min_length=8, max_length=16)


def _sesion_app(db: Session, user: User, body: Dispositivo, request: Request, via: str) -> dict:
    ip = client_ip(request)
    token, sess = create_session(db, user, request.headers.get("user-agent", ""), ip, kind=APP,
                                 device_name=body.device_name.strip(), platform=body.platform)
    events.audit(db, user.username, "auth.app", target=sess.device_name, via=via, plataforma=body.platform, ip=ip)
    return {"token": token, "username": user.username, "role": user.role, "device_id": sess.id,
            "expires_at": sess.expires_at.isoformat() + "Z", "must_change_password": bool(user.must_change_password),
            "api": API_VERSION}


@router.post("/auth/app/login")
def app_login(body: AppLoginIn, request: Request, db: Session = Depends(get_db, scope="function")):
    user = authenticate(db, body.username, body.password)
    if user is None:
        events.audit(db, body.username, "auth.app", outcome="denied", via="contraseña", ip=client_ip(request))
        db.commit()  # el contador de fallos y la auditoría se guardan aunque se responda 401
        raise HTTPException(401, "Usuario o contraseña incorrectos")
    return _sesion_app(db, user, body, request, "contraseña")


# ---------- códigos de emparejamiento (en memoria: el backend es un solo proceso y un código vive 5 minutos) ----------

_codigos: dict[str, tuple[int, float]] = {}  # sha256(código) → (user_id, caduca en time.monotonic())
_fallos = 0
_lock = threading.Lock()


def _normaliza(codigo: str) -> str:
    return "".join(c for c in codigo.upper() if c.isalnum())


def _sha(codigo: str) -> str:
    return hashlib.sha256(_normaliza(codigo).encode()).hexdigest()


@router.post("/auth/app/codigo")
def crear_codigo(p: Principal = Depends(current_principal)):
    """Desde el panel (o desde una app ya emparejada): un código para emparejar otro dispositivo."""
    crudo = "".join(secrets.choice(CODIGO_LETRAS) for _ in range(8))
    ahora = time.monotonic()
    with _lock:
        for k in [k for k, (_, t) in _codigos.items() if t <= ahora]:
            del _codigos[k]
        _codigos[_sha(crudo)] = (p.user.id, ahora + CODIGO_SEGUNDOS)
    return {"codigo": f"{crudo[:4]}-{crudo[4:]}", "caduca_en": CODIGO_SEGUNDOS}


@router.post("/auth/app/canjear")
def canjear_codigo(body: CanjeIn, request: Request, db: Session = Depends(get_db, scope="function")):
    global _fallos
    clave, ahora = _sha(body.codigo), time.monotonic()
    with _lock:
        hallado = next((k for k in _codigos if hmac.compare_digest(k, clave)), None)
        uid = None
        if hallado and _codigos[hallado][1] > ahora:
            uid = _codigos.pop(hallado)[0]
            _fallos = 0
        else:
            _fallos += 1
            if _fallos >= MAX_FALLOS:  # alguien prueba códigos al azar: ninguno pendiente sigue valiendo
                _codigos.clear()
                _fallos = 0
    user = db.get(User, uid) if uid else None
    if user is None:
        events.audit(db, "anónimo", "auth.app", outcome="denied", via="código", ip=client_ip(request))
        db.commit()
        raise HTTPException(401, "Código incorrecto o caducado")
    return _sesion_app(db, user, body, request, "código")


# ---------- puente: la app abre una pantalla del panel ya con sesión ----------
# Lo que la app aún no tiene en nativo (los apartados) lo enseña con el panel dentro de la app. Para no pedir otra vez
# la contraseña, la app pide un enlace de un solo uso (1 minuto) que abre una sesión de navegador en su vista web.

PUENTE_SEGUNDOS = 60
_puentes: dict[str, tuple[int, str, float]] = {}  # sha256(código) → (user_id, nombre del dispositivo, caduca)


def _ruta(ruta: str) -> str:
    return ruta if ruta.startswith("/") and not ruta.startswith("//") and "\\" not in ruta and len(ruta) <= 255 else "/"


class PuenteIn(BaseModel):
    ruta: str = Field(default="/", max_length=255)


@router.post("/auth/app/puente")
def crear_puente(body: PuenteIn, p: Principal = Depends(current_principal)):
    """Solo desde una app: un enlace de un solo uso para abrir `ruta` del panel con sesión."""
    if p.session.kind != APP:
        raise HTTPException(403, "Solo para las apps")
    crudo = secrets.token_urlsafe(32)
    ahora = time.monotonic()
    with _lock:
        for k in [k for k, (_, _, t) in _puentes.items() if t <= ahora]:
            del _puentes[k]
        _puentes[hashlib.sha256(crudo.encode()).hexdigest()] = (p.user.id, p.session.device_name, ahora + PUENTE_SEGUNDOS)
    from urllib.parse import quote
    return {"url": f"/api/v1/auth/puente/{crudo}?ruta={quote(_ruta(body.ruta))}", "caduca_en": PUENTE_SEGUNDOS}


@router.get("/auth/puente/{codigo}")
def usar_puente(codigo: str, request: Request, ruta: str = "/", db: Session = Depends(get_db, scope="function")):
    with _lock:
        fila = _puentes.pop(hashlib.sha256(codigo.encode()).hexdigest(), None)
    user = db.get(User, fila[0]) if fila and fila[2] > time.monotonic() else None
    if user is None:
        events.audit(db, "anónimo", "auth.puente", outcome="denied", ip=client_ip(request))
        db.commit()
        raise HTTPException(401, "Enlace caducado: vuelve a abrirlo desde la app")
    token, sess = create_session(db, user, request.headers.get("user-agent", ""), client_ip(request), device_name=f"{fila[1]} (vista web)"[:80])
    events.audit(db, user.username, "auth.puente", target=sess.device_name, ip=client_ip(request))
    s = get_settings()
    r = RedirectResponse(_ruta(ruta), status_code=303)
    r.set_cookie(COOKIE, token, httponly=True, secure=s.cookie_secure, samesite="strict", max_age=s.session_hours * 3600, path="/")
    return r


# ---------- dispositivos ----------

@router.get("/auth/dispositivos")
def dispositivos(p: Principal = Depends(current_principal), db: Session = Depends(get_db, scope="function")):
    """Sesiones abiertas del usuario: las apps y los navegadores, la actual marcada."""
    filas = db.scalars(select(AuthSession).where(AuthSession.user_id == p.user.id).order_by(AuthSession.last_seen.desc()))
    return [{"id": s.id, "tipo": s.kind or "navegador", "nombre": s.device_name or _navegador(s.user_agent),
             "plataforma": s.platform, "creada": s.created_at.isoformat() + "Z", "ultimo_uso": s.last_seen.isoformat() + "Z",
             "caduca": s.expires_at.isoformat() + "Z", "actual": s.id == p.session.id} for s in filas]


def _navegador(ua: str) -> str:
    ua = ua or ""
    nombre = next((n for k, n in (("Edg/", "Edge"), ("Firefox/", "Firefox"), ("Chrome/", "Chrome"), ("Safari/", "Safari")) if k in ua), "Navegador")
    sistema = next((n for k, n in (("iPhone", "iPhone"), ("Android", "Android"), ("Mac OS X", "Mac"), ("Windows", "Windows"), ("Linux", "Linux")) if k in ua), "")
    return f"{nombre} en {sistema}" if sistema else nombre


@router.delete("/auth/dispositivos/{sid}")
def revocar(sid: int, request: Request, p: Principal = Depends(current_principal), db: Session = Depends(get_db, scope="function")):
    s = db.get(AuthSession, sid)
    if s is None or s.user_id != p.user.id:
        raise HTTPException(404, "No existe esa sesión")
    nombre = s.device_name or _navegador(s.user_agent)
    db.delete(s)
    events.audit(db, p.name, "auth.revocar", target=nombre, tipo=s.kind or "navegador", ip=client_ip(request))
    return {"ok": True}
