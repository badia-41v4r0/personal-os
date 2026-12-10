"""Compras: rellenar una cosa a partir de su enlace (nombre, precio, moneda, tienda e imagen).

Se lee la página de la tienda una vez, al pegar el enlace, y se sacan los datos que publica para buscadores y redes
(JSON-LD `Product`, Open Graph, `itemprop="price"`). La imagen se descarga y se guarda en data/control-center/compras/,
así el panel nunca carga imágenes de fuera (la CSP lo impide) y lo guardado no depende de la tienda.

Seguridad: solo http(s) a los puertos 80 y 443, solo a direcciones públicas (nada de localhost, la red de casa ni la
de Docker), cada redirección se vuelve a comprobar, como mucho 4, con tiempo y tamaño limitados. Lo que llega de la
tienda son datos, nunca órdenes. Muchas tiendas grandes (Amazon…) no dan los datos sin JavaScript o bloquean a los
programas: entonces se rellena lo que haya y el resto queda a mano.
"""
import hashlib
import http.cookiejar
import html
import ipaddress
import json
import logging
import re
import secrets
import socket
import urllib.error
import urllib.parse
import urllib.request
from decimal import Decimal, InvalidOperation
from html.parser import HTMLParser

from ..config import get_settings

log = logging.getLogger("cc.compras")

TIMEOUT = 8
MAX_HTML = 6_000_000  # las páginas de tienda pesan mucho; de más se lee solo el principio
MAX_IMG = 4_000_000
MAX_REDIRECTS = 4
UA = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36"
IMG_TYPES = {"image/jpeg": "jpg", "image/png": "png", "image/webp": "webp", "image/gif": "gif"}
IMG_NAME = re.compile(r"^[0-9a-f]{32}\.(?:jpg|png|webp|gif)$")


class EnlaceError(RuntimeError):
    pass


def _check(url: str) -> urllib.parse.SplitResult:
    p = urllib.parse.urlsplit(url)
    if p.scheme not in ("http", "https") or not p.hostname or p.username or p.password:
        raise EnlaceError("Enlace no válido")
    if (p.port or (443 if p.scheme == "https" else 80)) not in (80, 443):
        raise EnlaceError("Solo se leen webs normales (puertos 80 y 443)")
    try:
        infos = socket.getaddrinfo(p.hostname, None, proto=socket.IPPROTO_TCP)
    except (socket.gaierror, UnicodeError) as e:
        raise EnlaceError("No encuentro esa web") from e
    for info in infos:
        ip = ipaddress.ip_address(info[4][0].split("%")[0])
        if not ip.is_global or ip.is_multicast:
            raise EnlaceError("Ese enlace apunta a una dirección interna: no se lee")
    return p


class _NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k):
        return None


def _opener():
    # Cookies solo durante esta lectura: hay tiendas que redirigen a sí mismas hasta que les devuelves la suya
    return urllib.request.build_opener(_NoRedirect, urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))


def fetch(url: str, accept: str, limit: int, truncar: bool = False) -> tuple[bytes, str, str]:
    """(contenido, tipo, url final). Sigue redirecciones a mano para comprobar cada destino."""
    opener = _opener()
    for _ in range(MAX_REDIRECTS + 1):
        _check(url)
        req = urllib.request.Request(url, headers={"User-Agent": UA, "Accept": accept, "Accept-Language": "es-ES,es;q=0.9,en;q=0.5"})
        try:
            with opener.open(req, timeout=TIMEOUT) as r:  # noqa: S310  (destino comprobado en _check)
                data = r.read(limit + 1)
                if len(data) > limit and truncar:
                    data = data[:limit]
                elif len(data) > limit:
                    raise EnlaceError("La página es demasiado grande")
                return data, r.headers.get_content_type(), url
        except urllib.error.HTTPError as e:
            if e.code in (301, 302, 303, 307, 308) and e.headers.get("Location"):
                url = urllib.parse.urljoin(url, e.headers["Location"])
                continue
            raise EnlaceError(f"La tienda respondió {e.code}" + (" (no deja leer la página a programas)" if e.code in (401, 403, 429, 503) else "")) from e
        except (OSError, ValueError) as e:
            raise EnlaceError("La tienda no responde") from e
    raise EnlaceError("Demasiadas redirecciones")


class _Meta(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.meta: dict[str, str] = {}
        self.title = ""
        self.ld: list[str] = []
        self.itemprop: dict[str, str] = {}
        self._en: str | None = None
        self._buf: list[str] = []

    def handle_starttag(self, tag, attrs):
        a = {k.lower(): (v or "") for k, v in attrs}
        if tag == "meta":
            k = (a.get("property") or a.get("name") or "").lower()
            if k and "content" in a:
                self.meta.setdefault(k, a["content"])
            if a.get("itemprop") and "content" in a:
                self.itemprop.setdefault(a["itemprop"].lower(), a["content"])
        elif a.get("itemprop") in ("price", "pricecurrency") and "content" in a:
            self.itemprop.setdefault(a["itemprop"].lower(), a["content"])
        elif tag == "title" and not self.title:
            self._en, self._buf = "title", []
        elif tag == "script" and a.get("type", "").lower() == "application/ld+json":
            self._en, self._buf = "ld", []

    def handle_data(self, data):
        if self._en:
            self._buf.append(data)

    def handle_endtag(self, tag):
        if self._en == "title" and tag == "title":
            self.title = "".join(self._buf)
            self._en = None
        elif self._en == "ld" and tag == "script":
            self.ld.append("".join(self._buf))
            self._en = None


def precio(texto) -> Decimal | None:
    """«1.299,99 €», «1,299.99», «79.95», 79 → Decimal."""
    if texto is None:
        return None
    s = re.sub(r"[^\d.,]", "", str(texto))
    if not s or not re.search(r"\d", s):
        return None
    if "," in s and "." in s:
        dec = "," if s.rfind(",") > s.rfind(".") else "."
        s = s.replace("." if dec == "," else ",", "").replace(",", ".")
    elif "," in s:
        s = s.replace(",", ".") if re.search(r",\d{1,2}$", s) else s.replace(",", "")
    elif s.count(".") > 1 or re.search(r"\.\d{3}$", s):
        s = s.replace(".", "")
    try:
        v = Decimal(s).quantize(Decimal("0.01"))
    except InvalidOperation:
        return None
    return v if 0 <= v < 10_000_000 else None


def _productos(nodo):
    if isinstance(nodo, list):
        for x in nodo:
            yield from _productos(x)
    elif isinstance(nodo, dict):
        t = nodo.get("@type")
        tipos = t if isinstance(t, list) else [t]
        if "Product" in tipos or "ProductGroup" in tipos:
            yield nodo
        for k in ("@graph", "mainEntity", "itemListElement"):
            if k in nodo:
                yield from _productos(nodo[k])


def _url_de(x) -> str:
    if isinstance(x, list):
        x = x[0] if x else ""
    if isinstance(x, dict):
        x = x.get("url") or x.get("contentUrl") or ""
    return str(x or "")


def _oferta(offers) -> tuple[Decimal | None, str]:
    for o in offers if isinstance(offers, list) else [offers]:
        if not isinstance(o, dict):
            continue
        if o.get("@type") == "AggregateOffer" or "lowPrice" in o:
            v = precio(o.get("lowPrice") or o.get("price"))
        else:
            v = precio(o.get("price"))
            if v is None and isinstance(o.get("priceSpecification"), dict):
                v = precio(o["priceSpecification"].get("price"))
        if v is not None:
            return v, str(o.get("priceCurrency") or "")
    return None, ""


def _limpia(t, n: int) -> str:
    return " ".join(html.unescape(str(t or "")).split())[:n]


def parse(page: str, url: str) -> dict:
    p = _Meta()
    try:
        p.feed(page)
    except Exception:  # noqa: BLE001  (HTML roto: nos quedamos con lo leído)
        pass
    nombre, valor, moneda, imagen = "", None, "", ""
    for bloque in p.ld:
        try:
            datos = json.loads(bloque.strip())
        except ValueError:
            continue
        for prod in _productos(datos):
            nombre = nombre or _limpia(prod.get("name"), 300)
            imagen = imagen or _url_de(prod.get("image"))
            if valor is None:
                valor, moneda = _oferta(prod.get("offers"))
                if valor is None and isinstance(prod.get("hasVariant"), list):
                    for var in prod["hasVariant"]:
                        if isinstance(var, dict):
                            valor, moneda = _oferta(var.get("offers"))
                            if valor is not None:
                                break
    m = p.meta
    nombre = nombre or _limpia(m.get("og:title") or m.get("twitter:title") or p.title, 300)
    if valor is None:
        valor = precio(m.get("product:price:amount") or m.get("og:price:amount") or p.itemprop.get("price"))
        moneda = m.get("product:price:currency") or m.get("og:price:currency") or p.itemprop.get("pricecurrency") or ""
    imagen = imagen or m.get("og:image:secure_url") or m.get("og:image") or m.get("twitter:image") or ""
    moneda = moneda.strip().upper()
    host = (urllib.parse.urlsplit(url).hostname or "").lower().removeprefix("www.")
    return {"nombre": nombre, "precio": float(valor) if valor is not None else None,
            "moneda": moneda if re.fullmatch(r"[A-Z]{3}", moneda) else ("EUR" if valor is not None else ""),
            "tienda": _limpia(m.get("og:site_name"), 120) or host,
            "imagen_url": urllib.parse.urljoin(url, html.unescape(imagen)) if imagen else ""}


def img_path(name: str):
    return get_settings().data_dir / "compras" / name


def sniff(data: bytes) -> str:
    """Extensión según los primeros bytes (JPEG, PNG, WebP o GIF); "" si no es ninguna. El tipo que diga quien la
    manda no cuenta: así nunca se guarda un SVG o un HTML con nombre de foto."""
    if data.startswith(b"\xff\xd8\xff"):
        return "jpg"
    if data.startswith(b"\x89PNG\r\n\x1a\n"):
        return "png"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "webp"
    if data[:6] in (b"GIF87a", b"GIF89a"):
        return "gif"
    return ""


def store_image(data: bytes) -> str:
    """Guarda la imagen con el nombre de su contenido (sha256) y devuelve ese nombre; "" si no es una imagen válida."""
    ext = sniff(data) if data and len(data) <= MAX_IMG else ""
    if not ext:
        return ""
    name = f"{hashlib.sha256(data).hexdigest()[:32]}.{ext}"
    dest = img_path(name)
    if not dest.is_file():
        dest.parent.mkdir(parents=True, exist_ok=True)
        tmp = dest.with_name(f".{name}.{secrets.token_hex(4)}.tmp")
        try:
            tmp.write_bytes(data)
            tmp.replace(dest)
        finally:
            tmp.unlink(missing_ok=True)
    return name


def save_image(url: str) -> str:
    """Descarga la imagen y devuelve su nombre local (o "" si no se puede)."""
    if not url:
        return ""
    try:
        data, _tipo, _ = fetch(url, "image/avif,image/webp,image/png,image/jpeg,*/*;q=0.5", MAX_IMG)
    except EnlaceError as e:
        log.info("imagen de %s no disponible: %s", urllib.parse.urlsplit(url).hostname, e)
        return ""
    return store_image(data)


def preview(url: str) -> dict:
    """Lo que la tienda dice del producto, con la imagen ya guardada. Lanza EnlaceError si no se puede leer."""
    data, tipo, final = fetch(url, "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5", MAX_HTML, truncar=True)
    if tipo not in ("text/html", "application/xhtml+xml"):
        raise EnlaceError("El enlace no es una página web")
    m = re.search(rb"charset=[\"']?([A-Za-z0-9_-]+)", data[:4000])
    try:
        texto = data.decode(m.group(1).decode() if m else "utf-8", errors="replace")
    except LookupError:
        texto = data.decode("utf-8", errors="replace")
    d = parse(texto, final)
    d["imagen"] = save_image(d.pop("imagen_url"))
    return d
