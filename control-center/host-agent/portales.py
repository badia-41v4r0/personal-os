"""Cuentas en portales de empleo (Workday, SuccessFactors…) para las solicitudes. Solo el Host Agent las conoce.

- Una cuenta por portal (el host exacto: `acme.wd3.myworkdayjobs.com`), con el email del perfil y una contraseña que se
  genera aquí. Se guardan en `secrets/portales.json` (600). El agente nunca ve la contraseña: pide que se rellene en
  unos campos de tipo contraseña (`vc_form_credentials`) y el Host Agent la escribe directamente en el navegador.
- Al panel solo llega la lista (portal, email, fecha). La contraseña solo sale con «Ver contraseña» (auditado).
- El agente puede pulsar botones para avanzar por un formulario de varias páginas (`vc_form_click`), pero solo los
  que dicen claramente que avanzan o entran (Siguiente, Crear cuenta, Iniciar sesión…). Enviar, confirmar, pagar o
  borrar nunca: el envío final lo hace el sistema tras la aprobación del usuario.
"""
import json
import os
import re
import secrets
import string
import unicodedata
from datetime import datetime, timezone
from pathlib import Path

HOST_RE = re.compile(r"^(?=.{4,253}$)([a-z0-9-]{1,63}\.)+[a-z]{2,63}$")
EMAIL_RE = re.compile(r"^[^@\s]{1,64}@[^@\s]{1,190}\.[a-z]{2,24}$", re.I)

# Botones que avanzan o entran. Se comparan con el texto entero del botón, normalizado (minúsculas, sin tildes).
AVANZAR = {
    "next", "siguiente", "continue", "continuar", "save and continue", "save & continue", "guardar y continuar",
    "next step", "siguiente paso", "back", "atras", "anterior", "previous", "add", "add another", "anadir", "agregar",
    "anadir otro", "agregar otro", "close", "cerrar", "reject all", "rechazar todo", "rechazar todas", "only necessary",
    "solo necesarias", "use my last application", "autofill with resume", "rellenar con el cv", "apply manually",
    "solicitar manualmente", "aplicar manualmente", "verify", "verificar",
}
ENTRAR = {
    "create account", "crear cuenta", "crear una cuenta", "registrarse", "registrate", "register", "sign up",
    "sign in", "iniciar sesion", "inicia sesion", "log in", "login", "acceder", "entrar",
}
# «Solicitar» abre el formulario en la página de la oferta, pero en otras webs es el envío: solo sin nada rellenado
SOLICITAR = {"apply", "apply now", "solicitar", "solicitar ahora", "aplicar", "aplicar ahora", "inscribirme", "inscribirse",
             "apply for this job", "solicitar empleo", "postularme", "postular"}
NUNCA = re.compile(r"\b(submit|enviar|envia|send|presentar|finalizar|finish|complete|completar|confirm|confirmar|pay|pagar|"
                   r"delete|eliminar|borrar|withdraw|retirar|accept offer|aceptar oferta)\b")


def normalizar(texto: str) -> str:
    t = "".join(c for c in unicodedata.normalize("NFKD", str(texto or "").lower()) if not unicodedata.combining(c))
    return " ".join(re.sub(r"[^a-z0-9&]+", " ", t).split())


def puede_pulsar(boton: dict, campos: list[dict], cuentas: bool) -> str:
    """'' si el agente puede pulsar ese botón; si no, el motivo."""
    t = normalizar(boton.get("texto", ""))
    if not t:
        return "Ese botón no tiene texto: no sé qué hace"
    if NUNCA.search(t):
        return "Ese botón envía o confirma: lo pulsa el sistema cuando el usuario apruebe la solicitud"
    if t in AVANZAR:
        return ""
    if t in ENTRAR:
        return "" if cuentas else "El usuario no ha permitido crear cuentas ni iniciar sesión en portales"
    if t in SOLICITAR:
        rellenos = [c for c in campos if c.get("tipo") not in ("checkbox", "radio") and c.get("valor") not in ("", [], None)]
        return "" if not rellenos else "Con campos rellenados, «%s» puede ser el envío: no lo pulses" % boton.get("texto", "")
    return "Solo puedes pulsar botones que avanzan o entran (Siguiente, Continuar, Crear cuenta, Iniciar sesión…)"


def campos_credenciales(campos: list[dict], email_ref: str | None, password_refs: list[str]) -> str:
    """'' si las referencias son válidas: el email en un campo de texto o email, la contraseña solo en campos password."""
    por_ref = {c["ref"]: c for c in campos}
    if not password_refs or len(password_refs) > 2 or len(set(password_refs)) != len(password_refs):
        return "Indica uno o dos campos de contraseña (la contraseña y su confirmación)"
    for ref in password_refs:
        if por_ref.get(ref, {}).get("tipo") != "password":
            return f"{ref} no es un campo de contraseña"
    if email_ref is not None and por_ref.get(email_ref, {}).get("tipo") not in ("email", "text"):
        return f"{email_ref} no es un campo de texto o email"
    return ""


class Almacen:
    """secrets/portales.json: {host: {email, password, creada}}. Escrito de forma atómica con permisos 600."""

    def __init__(self, secrets_dir: Path):
        self.f = Path(secrets_dir) / "portales.json"

    def _leer(self) -> dict:
        try:
            d = json.loads(self.f.read_text(encoding="utf-8"))
            return d if isinstance(d, dict) else {}
        except (OSError, ValueError):
            return {}

    def _escribir(self, d: dict) -> None:
        self.f.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        tmp = self.f.with_name(self.f.name + ".tmp")
        fd = os.open(tmp, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
        with os.fdopen(fd, "w", encoding="utf-8") as f:
            json.dump(d, f, ensure_ascii=False, indent=1)
        os.chmod(tmp, 0o600)
        tmp.replace(self.f)

    @staticmethod
    def host(h: str) -> str:
        h = str(h or "").lower().strip(".")
        if not HOST_RE.match(h):
            raise ValueError("Portal no válido")
        return h

    def lista(self) -> list[dict]:
        return [{"portal": h, "email": c.get("email", ""), "creada": c.get("creada", "")} for h, c in sorted(self._leer().items())]

    def cuenta(self, host: str, email: str) -> tuple[dict, bool]:
        """La cuenta del portal (la crea si no existe). Devuelve (cuenta con contraseña, si es nueva)."""
        host = self.host(host)
        if not EMAIL_RE.match(email or ""):
            raise ValueError("Falta un email válido en el perfil para crear la cuenta")
        d = self._leer()
        if host in d:
            return d[host], False
        d[host] = {"email": email, "password": generar(), "creada": datetime.now(timezone.utc).isoformat(timespec="seconds")}
        self._escribir(d)
        return d[host], True

    def revelar(self, host: str) -> dict:
        c = self._leer().get(self.host(host))
        if c is None:
            raise KeyError("No hay cuenta en ese portal")
        return {"portal": host, "email": c.get("email", ""), "password": c.get("password", "")}

    def olvidar(self, host: str) -> bool:
        d = self._leer()
        if d.pop(self.host(host), None) is None:
            return False
        self._escribir(d)
        return True


def generar() -> str:
    """Contraseña de 20 caracteres que cumple las reglas habituales (mayúscula, minúscula, número y símbolo)."""
    letras = string.ascii_letters + string.digits
    base = [secrets.choice(letras) for _ in range(16)]
    base += [secrets.choice(string.ascii_uppercase), secrets.choice(string.ascii_lowercase), secrets.choice(string.digits),
             secrets.choice("!#%*+-=?@")]
    secrets.SystemRandom().shuffle(base)
    return "".join(base)
