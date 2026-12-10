"""Ofertas de empleo en la web pública (sin IA, sin cuenta y solo con la biblioteca estándar).

- `ficha_linkedin(id)`: la página pública de una oferta de LinkedIn (la que se ve sin iniciar sesión): título, empresa,
  lugar, descripción, modalidad y si se solicita fuera de LinkedIn («externa») o dentro («Solicitud sencilla»).
- Tableros públicos de los ATS más comunes (Greenhouse, Lever, Ashby, Workable, SmartRecruiters, Personio, Recruitee):
  `tablero(ats, slug)` lista sus ofertas con el enlace directo al formulario.
- `buscar_formulario(empresa, titulo)`: busca la misma oferta en el tablero de la empresa (adivinando su nombre corto en
  cada ATS) y devuelve el enlace del formulario. Es lo que permite solicitar una oferta vista en LinkedIn.

Lo usan el radar (`ofertas.py`) y el backend (`modules/applications.py`, que lo importa desde `collectors/`).
"""
import difflib
import html
import json
import re
import unicodedata
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET

AGENTE = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130 Safari/537.36"
# Webs de empleo donde solicitar exige una cuenta del propio portal: el ordenador aislado no puede (pasa a manual)
CON_CUENTA = ("linkedin.com", "infojobs.net", "indeed.com", "glassdoor.com", "glassdoor.es", "tecnoempleo.com",
              "jobfluent.com", "welcometothejungle.com")


class Error(Exception):
    pass


def _get(url: str, timeout: float = 12) -> bytes:
    req = urllib.request.Request(url, headers={"User-Agent": AGENTE, "Accept-Language": "es-ES,es;q=0.9,en;q=0.8"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.read(20_000_000)
    except urllib.error.HTTPError as e:
        raise Error(f"{urllib.parse.urlparse(url).netloc} respondió {e.code}") from e
    except (urllib.error.URLError, TimeoutError, OSError) as e:
        raise Error(f"{urllib.parse.urlparse(url).netloc}: {getattr(e, 'reason', e)}") from e


def _json(url: str):
    return json.loads(_get(url))


def texto(s: str | None) -> str:
    """HTML (o HTML escapado, como el de Greenhouse) a texto llano."""
    s = html.unescape(s or "")
    s = re.sub(r"(?i)<br\s*/?>|</(p|li|div|h\d)>", "\n", s)
    s = re.sub(r"<[^>]+>", " ", s)
    s = html.unescape(s)
    s = re.sub(r"[ \t\xa0]+", " ", s)
    return re.sub(r"\n\s*\n+", "\n\n", s).strip()


def modalidad(*textos: str) -> str:
    """«remoto», «híbrido», «presencial» o «» según lo que diga el título, el lugar o la descripción."""
    t = " ".join(x or "" for x in textos).lower()
    if re.search(r"\b(h[ií]brid[oa]|hybrid)\b", t):
        return "híbrido"
    if re.search(r"\b(remote|remoto|teletrabajo|100\s?% remot|full[- ]remote|work from home|trabajo en remoto)\b", t):
        return "remoto"
    if re.search(r"\b(on[- ]?site|presencial|in[- ]office)\b", t):
        return "presencial"
    return ""


# ---------- LinkedIn ----------

def linkedin_id(url: str) -> str | None:
    u = urllib.parse.urlparse(url)
    if not (u.hostname or "").endswith("linkedin.com"):
        return None
    m = re.search(r"/jobs/view/(?:[^/]*?-)?(\d{6,})", u.path) or re.search(r"(?:currentJobId|jobId)=(\d{6,})", u.query)
    return m[1] if m else None


def _clase(page: str, clase: str) -> str:
    m = re.search(rf'class="[^"]*\b{re.escape(clase)}\b[^"]*"[^>]*>(.*?)</', page, re.S)
    return texto(m[1]) if m else ""


def ficha_linkedin(job_id: str) -> dict:
    page = _get(f"https://www.linkedin.com/jobs-guest/jobs/api/jobPosting/{job_id}").decode("utf-8", "replace")
    m = re.search(r'class="[^"]*show-more-less-html__markup[^"]*"[^>]*>(.*?)</div>', page, re.S)
    descripcion = texto(m[1]) if m else ""
    empresa = _clase(page, "topcard__org-name-link") or _clase(page, "topcard__flavor")
    titulo, lugar = _clase(page, "top-card-layout__title"), _clase(page, "topcard__flavor--bullet")
    if not titulo:
        raise Error("LinkedIn no devolvió la ficha de la oferta (¿borrada o enlace mal copiado?)")
    criterios = [texto(x) for x in re.findall(r'description__job-criteria-text[^>]*>(.*?)<', page, re.S)]
    return {"id": job_id, "titulo": titulo[:200], "empresa": empresa[:120], "lugar": lugar[:120],
            "descripcion": descripcion[:15000], "criterios": criterios[:6],
            "externa": "offsite-apply" in page or "apply-button--offsite" in page,
            "cerrada": bool(re.search(r"(?i)no longer accepting applications|ya no se aceptan solicitudes", page)),
            "modalidad": modalidad(titulo, lugar, descripcion[:3000]),
            "enlace": f"https://www.linkedin.com/jobs/view/{job_id}/"}


# ---------- tableros de los ATS ----------

def _p(ats, slug, id_, titulo, lugar, enlace, descripcion="", remoto=None):
    d = texto(descripcion)[:15000]
    return {"ats": ats, "slug": slug, "id": f"{ats}-{slug}-{id_}", "titulo": (titulo or "").strip()[:200],
            "lugar": (lugar or "").strip()[:120], "enlace": enlace, "descripcion": d,
            "modalidad": "remoto" if remoto else modalidad(titulo or "", lugar or "", d[:3000])}


def _greenhouse(slug):
    d = _json(f"https://boards-api.greenhouse.io/v1/boards/{slug}/jobs?content=true")
    return [_p("greenhouse", slug, j["id"], j.get("title"), (j.get("location") or {}).get("name"), j.get("absolute_url"),
               j.get("content")) | {"empresa": j.get("company_name") or ""} for j in d.get("jobs") or []]


def _lever(slug):
    d = _json(f"https://api.lever.co/v0/postings/{slug}?mode=json")
    return [_p("lever", slug, j["id"], j.get("text"), (j.get("categories") or {}).get("location"),
               j.get("applyUrl") or j.get("hostedUrl"), j.get("descriptionPlain") or j.get("description"),
               j.get("workplaceType") == "remote") for j in d if isinstance(j, dict)]


def _ashby(slug):
    d = _json(f"https://api.ashbyhq.com/posting-api/job-board/{slug}")
    return [_p("ashby", slug, j["id"], j.get("title"), j.get("location"), j.get("applyUrl") or j.get("jobUrl"),
               j.get("descriptionPlain"), j.get("isRemote")) for j in d.get("jobs") or [] if j.get("isListed", True)]


def _workable(slug):
    d = _json(f"https://apply.workable.com/api/v1/widget/accounts/{slug}")
    return [_p("workable", slug, j["shortcode"], j.get("title"), ", ".join(x for x in (j.get("city"), j.get("country")) if x),
               j.get("application_url") or j.get("url"), "", j.get("telecommuting")) | {"empresa": d.get("name") or ""}
            for j in d.get("jobs") or []]


def _smartrecruiters(slug):
    d = _json(f"https://api.smartrecruiters.com/v1/companies/{slug}/postings?limit=100")
    out = []
    for j in d.get("content") or []:
        loc = j.get("location") or {}
        out.append(_p("smartrecruiters", slug, j["id"], j.get("name"), ", ".join(x for x in (loc.get("city"), loc.get("country")) if x),
                      f"https://jobs.smartrecruiters.com/{slug}/{j['id']}", "", loc.get("remote"))
                   | {"empresa": (j.get("company") or {}).get("name") or ""})
    return out


def _personio(slug):
    raiz = ET.fromstring(_get(f"https://{slug}.jobs.personio.de/xml"))
    out = []
    for p in raiz.iter("position"):
        g = lambda k: (p.findtext(k) or "").strip()  # noqa: E731
        desc = " ".join(texto(v.findtext("value")) for v in p.iter("jobDescription"))
        out.append(_p("personio", slug, g("id"), g("name"), g("office"), f"https://{slug}.jobs.personio.de/job/{g('id')}", desc)
                   | {"empresa": g("subcompany")})
    return out


def _recruitee(slug):
    d = _json(f"https://{slug}.recruitee.com/api/offers/")
    return [_p("recruitee", slug, j["id"], j.get("title"), j.get("location"), j.get("careers_apply_url") or j.get("careers_url"),
               j.get("description"), j.get("remote")) | {"empresa": j.get("company_name") or ""} for j in d.get("offers") or []]


TABLEROS = {"greenhouse": _greenhouse, "lever": _lever, "ashby": _ashby, "workable": _workable,
            "smartrecruiters": _smartrecruiters, "personio": _personio, "recruitee": _recruitee}


def tablero(ats: str, slug: str) -> list[dict]:
    if ats not in TABLEROS or not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]{0,80}", slug):
        raise Error(f"Tablero no válido: {ats}:{slug}")
    return [p for p in TABLEROS[ats](slug) if p["titulo"] and (p["enlace"] or "").startswith("https://")]


# ---------- buscar la oferta en el tablero de la empresa ----------

LEGALES = r"\b(s\.?l\.?u?|s\.?a\.?u?|s\.?l\.?l|inc|llc|ltd|limited|gmbh|ag|bv|b\.v|plc|corp|corporation|co|group|grupo|spain|españa|iberia|sas|srl)\b\.?"


def _sin_acentos(s: str) -> str:
    return "".join(c for c in unicodedata.normalize("NFKD", s) if not unicodedata.combining(c))


def slugs(empresa: str) -> list[str]:
    """Nombres cortos probables de la empresa en un ATS («Hugging Face, Inc.» → huggingface, hugging-face)."""
    base = _sin_acentos(empresa.lower()).replace("&", " and ")
    base = re.sub(r"\(.*?\)", " ", base)
    sin = re.sub(LEGALES, " ", base)
    out = []
    for b in (sin, base):
        palabras = re.findall(r"[a-z0-9]+", b)
        if palabras:
            out += ["".join(palabras), "-".join(palabras)]
    return list(dict.fromkeys(s for s in out if 2 <= len(s) <= 60))


def _norm_titulo(t: str) -> str:
    t = _sin_acentos(t.lower())
    t = re.sub(r"\((?:[mfhdwx]\s*/\s*)+[mfhdwx]\)|\b[mfhdwx]/[mfhdwx](?:/[mfhdwx])?\b", " ", t)  # (m/f/d), h/m…
    return " ".join(re.findall(r"[a-z0-9+#]+", t))


def parecido(a: str, b: str) -> float:
    a, b = _norm_titulo(a), _norm_titulo(b)
    if not a or not b:
        return 0.0
    ta, tb = set(a.split()), set(b.split())
    return max(difflib.SequenceMatcher(None, a, b).ratio(), len(ta & tb) / len(ta | tb))


def _misma_empresa(p: dict, empresa: str) -> bool:
    """Si el ATS dice de qué empresa es el tablero, que se parezca (evita el «solutions engineer» de otra empresa)."""
    nombre = p.get("empresa") or ""
    if not nombre:
        return True
    a, b = slugs(nombre), slugs(empresa)
    return bool(set(a) & set(b)) or difflib.SequenceMatcher(None, a[0] if a else "", b[0] if b else "").ratio() >= 0.8


def buscar_formulario(empresa: str, titulo: str, lugar: str = "", minimo: float = 0.72) -> dict | None:
    """La oferta con ese título en el tablero público de la empresa, o None. `confianza` va de 0 a 1."""
    ciudad = _norm_titulo(lugar.split(",")[0]) if lugar else ""
    mejor = None
    for slug in slugs(empresa):
        for ats in TABLEROS:
            try:
                puestos = tablero(ats, slug)
            except (Error, ValueError, ET.ParseError, KeyError, TypeError):
                continue
            for p in puestos:
                if not _misma_empresa(p, empresa):
                    break
                c = parecido(titulo, p["titulo"])
                if ciudad and ciudad in _norm_titulo(p["lugar"]):
                    c += 0.05
                if c >= minimo and (mejor is None or c > mejor["confianza"]):
                    mejor = p | {"confianza": round(min(c, 1.0), 2)}
        if mejor:
            return mejor  # el primer nombre corto que tiene tablero es el de la empresa
    return None


def necesita_cuenta(url: str) -> bool:
    host = (urllib.parse.urlparse(url).hostname or "").lower()
    return any(host == d or host.endswith("." + d) for d in CON_CUENTA)
