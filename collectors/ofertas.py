"""Radar de ofertas (sin IA): alertas de empleo de LinkedIn en Gmail y tableros públicos de empresas, puntuadas con tus reglas.

- Reglas editables en Jarvis/Sistema/ofertas.md (puestos, descartes, lugares, tableros, reclutadores).
- Alertas de LinkedIn: enlaces limpios https://www.linkedin.com/jobs/view/<id>/ (el del correo lleva un token que inicia
  sesión). Las que prometen por el título se completan con su ficha pública (`empleo.ficha_linkedin`): descripción,
  modalidad (remoto, híbrido), si se solicita fuera de LinkedIn y si sigue abierta.
- Tableros (sección «Tableros»): ofertas de Greenhouse, Lever, Ashby, Workable, SmartRecruiters, Personio o Recruitee de
  las empresas que elijas, con el enlace directo al formulario (son las que el agente puede rellenar sin más).
- Vistas en Sistema/ofertas-vistas.json (id -> datos y fecha en que se vio por primera vez).
- Genera Jarvis/Areas/Ofertas.md con las de los últimos 14 días.

Uso: python3 ofertas.py [--dias N] [--sin-gmail]   (por defecto 2; build.py lo llama cada mañana)
"""
import re
import sys
import time
from datetime import date, timedelta

import empleo
from lib import JARVIS, SISTEMA, fecha_corta, load_json, save_json, write_atomic

REGLAS = SISTEMA / "ofertas.md"
VISTAS = SISTEMA / "ofertas-vistas.json"
SALIDA = JARVIS / "Areas" / "Ofertas.md"
MINIMO = 2
MAX_FICHAS = 40  # fichas de LinkedIn por pasada (una por segundo): solo las que prometen por el título
DIAS_DESCRIPCION = 14  # la descripción se guarda mientras la oferta se enseña; luego se quita (la vault se sincroniza)
SEPARADOR = re.compile(r"\n-{10,}\n")
ENLACE = re.compile(r"linkedin\.com/comm/jobs/view/(\d+)")


def reglas() -> dict:
    secciones, actual = {}, None
    for linea in REGLAS.read_text(encoding="utf-8").splitlines():
        if linea.startswith("## "):
            actual = linea[3:].split("(")[0].strip().lower()
            secciones[actual] = []
        elif actual and linea.startswith("- "):
            # los nombres cortos de los tableros distinguen mayúsculas (SmartRecruiters): se guardan tal cual
            v = linea[2:].strip()
            secciones[actual].append(v if actual == "tableros" else v.lower())
    return secciones


def tableros(r: dict) -> list[tuple[str, str]]:
    """«- greenhouse: anthropic» → ("greenhouse", "anthropic"). Lo que no se entiende se ignora."""
    out = []
    for t in r.get("tableros", []):
        ats, _, slug = t.partition(":")
        ats, slug = ats.strip().lower(), slug.strip()
        if ats in empleo.TABLEROS and re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_-]{0,80}", slug):
            out.append((ats, slug))
    return out


def _patron(terminos):
    """Inicio de palabra; los términos cortos (tam, fde) también deben acabar en límite de palabra."""
    partes = [re.escape(t) + (r"\b" if len(t) <= 4 else "") for t in terminos if t]
    return re.compile(r"\b(" + "|".join(partes) + ")", re.I) if partes else re.compile(r"(?!)")


def puntuar(o: dict, r: dict) -> int:
    titulo, lugar, desc = o["titulo"], o.get("lugar", ""), o.get("descripcion", "")
    if _patron(r.get("descartar", [])).search(titulo) or o.get("cerrada"):
        return -9
    objetivo = _patron(r.get("puestos objetivo", []))
    if objetivo.search(titulo):
        p = 4
    elif _patron(r.get("puestos cercanos", [])).search(titulo):
        p = 2 + (1 if _patron(r.get("extra ia", [])).search(titulo) else 0)
        if desc and objetivo.search(desc):  # cercano por el título, pero la descripción habla de lo que buscas
            p += 1
    else:
        p = 1 if desc and len(objetivo.findall(desc)) >= 2 else 0
    if o.get("modalidad") == "remoto" or _patron(r.get("lugar bueno", [])).search(lugar):
        p += 1
    elif lugar and not _patron(r.get("lugar neutro", [])).search(lugar):
        p -= 2
    return p


def parsear(texto: str) -> list[dict]:
    """Bloques de la alerta en texto plano: título, empresa, lugar, ..., 'View job: URL'."""
    out = []
    for bloque in SEPARADOR.split(texto):
        m = ENLACE.search(bloque)
        if not m:
            continue
        lineas = [l.strip() for l in bloque.splitlines() if l.strip()]
        lineas = [l for l in lineas if not l.lower().startswith(("your job alert", "new jobs match", "view job"))]
        if len(lineas) < 2:
            continue
        out.append({"id": m[1], "titulo": _corto(lineas[0], 120), "empresa": _corto(lineas[1], 60),
                    "lugar": _corto(lineas[2], 60) if len(lineas) > 2 and not lineas[2][0].isdigit() else "",
                    "enlace": f"https://www.linkedin.com/jobs/view/{m[1]}/", "fuente": "linkedin"})
    return out


def parsear_html(cuerpo: str) -> list[dict]:
    """Alerta solo en HTML: se sacan los ids y el resto lo pone la ficha pública."""
    ids = dict.fromkeys(ENLACE.findall(cuerpo))
    return [{"id": i, "titulo": "", "empresa": "", "lugar": "", "enlace": f"https://www.linkedin.com/jobs/view/{i}/",
             "fuente": "linkedin"} for i in ids]


def _corto(s: str, n: int) -> str:
    s = " ".join(s.split())
    return s if len(s) <= n else s[: n - 1] + "…"


def completar(o: dict) -> None:
    """Añade a una oferta de LinkedIn lo de su ficha pública. Si LinkedIn no responde, se queda como estaba."""
    try:
        f = empleo.ficha_linkedin(o["id"])
    except empleo.Error:
        o["ficha"] = "error"
        return
    for k in ("titulo", "empresa", "lugar"):
        o[k] = o.get(k) or _corto(f[k], 120)
    o.update({"descripcion": f["descripcion"][:4000], "modalidad": f["modalidad"], "externa": f["externa"],
              "cerrada": f["cerrada"], "ficha": "ok"})


def _de_gmail(dias: int) -> list[dict]:
    import correo
    out = []
    for a in correo.gmail_listar(f"from:jobalerts-noreply@linkedin.com newer_than:{dias}d", 50):
        cuerpo, es_html = correo.gmail_cuerpo(correo.gmail_mensaje(a["id"]))
        cuerpo = cuerpo.replace("\r", "")
        out += parsear_html(cuerpo) if es_html else parsear(cuerpo)
    return out


def _de_tableros(r: dict, avisos: list) -> list[dict]:
    out = []
    for ats, slug in tableros(r):
        try:
            puestos = empleo.tablero(ats, slug)
        except Exception as e:  # noqa: BLE001  un tablero caído no para el radar
            avisos.append(f"Tablero {ats}:{slug}: {str(e)[:80]}")
            continue
        for p in puestos:
            out.append({"id": p["id"], "titulo": _corto(p["titulo"], 120), "empresa": _corto(p.get("empresa") or slug, 60),
                        "lugar": _corto(p["lugar"], 60), "enlace": p["enlace"], "fuente": ats, "modalidad": p["modalidad"],
                        "externa": True, "descripcion": p["descripcion"][:4000], "ficha": "ok"})
    return out


def recoger(hoy: date, dias: int = 2, gmail: bool = True) -> dict:
    r = reglas()
    vistas = load_json(VISTAS, {})
    avisos: list[str] = []
    alertas = _de_gmail(dias) if gmail else []
    fichas = 0
    for o in alertas:
        if o["id"] in vistas:
            continue
        # Solo se pide la ficha de las que prometen por el título (o de las que no lo traen: alertas en HTML)
        if fichas < MAX_FICHAS and (not o["titulo"] or puntuar(o | {"lugar": ""}, r) >= MINIMO):
            if fichas:
                time.sleep(1)
            completar(o)
            fichas += 1
        if o["titulo"]:
            o["visto"] = hoy.isoformat()
            vistas[o["id"]] = o
    # Las recientes que se vieron sin ficha (antes de existir, o LinkedIn no respondió) se completan con lo que sobre
    desde = (hoy - timedelta(days=DIAS_DESCRIPCION)).isoformat()
    for v in sorted(vistas.values(), key=lambda v: v["visto"], reverse=True):
        if fichas >= MAX_FICHAS:
            break
        if (v.get("fuente", "linkedin") == "linkedin" and v.get("ficha") != "ok" and v["visto"] >= desde
                and puntuar(v | {"lugar": ""}, r) >= MINIMO):
            if fichas:
                time.sleep(1)
            completar(v)
            fichas += 1
    for o in _de_tableros(r, avisos):
        # De los tableros solo se guarda lo que pasa el filtro: tienen cientos de ofertas y se leen enteros cada día
        if o["id"] not in vistas and puntuar(o, r) >= MINIMO:
            o["visto"] = hoy.isoformat()
            vistas[o["id"]] = o
    limite = (hoy - timedelta(days=60)).isoformat()
    sin_desc = (hoy - timedelta(days=DIAS_DESCRIPCION)).isoformat()
    vistas = {k: v for k, v in vistas.items() if v["visto"] >= limite}
    for v in vistas.values():
        if v["visto"] < sin_desc:
            v.pop("descripcion", None)

    recientes = [v for v in vistas.values() if v["visto"] >= sin_desc]
    for v in recientes:  # si cambian las reglas, se repuntúa
        v["puntos"] = puntuar(v, r)
    for v in vistas.values():
        v.setdefault("puntos", puntuar(v, r))
    save_json(VISTAS, vistas)
    buenas = sorted([v for v in recientes if v["puntos"] >= MINIMO], key=lambda v: (v["visto"], v["puntos"]), reverse=True)
    nuevas = sorted([v for v in buenas if v["visto"] == hoy.isoformat()], key=lambda v: -v["puntos"])
    escribir(hoy, buenas, len(recientes))

    reclutadores = []
    if gmail:
        import correo
        rec = _patron(r.get("reclutadores", []))
        reclutadores = [c for c in correo.gmail_listar("newer_than:2d in:inbox -from:linkedin.com -category:promotions -category:social", 30)
                        if rec.search(c["de"]) or rec.search(c["asunto"])]
    return {"nuevas": nuevas, "reclutadores": reclutadores, "avisos": avisos}


def como(v: dict) -> str:
    if v.get("fuente", "linkedin") != "linkedin":
        return f"formulario ({v['fuente']})"
    if v.get("externa") is False:
        return "solo en LinkedIn"
    return "web de la empresa" if v.get("externa") else ""


def escribir(hoy: date, buenas: list, total: int):
    L = ["# 💼 Ofertas (radar)", "",
         f"_Generado por `collectors/ofertas.py` el {hoy.isoformat()}; no lo edites (las reglas están en [[Sistema/ofertas]])._",
         f"_Últimos 14 días: {len(buenas)} de {total} ofertas (alertas de LinkedIn y tableros) pasan el filtro._", "",
         "| Visto | Pts | Puesto | Empresa | Lugar | Modalidad | Se solicita | ID |", "|---|---|---|---|---|---|---|---|"]
    for v in buenas:
        esc = lambda s: (s or "").replace("|", "/")  # noqa: E731
        L.append(f"| {fecha_corta(date.fromisoformat(v['visto']))} | {v['puntos']} | [{esc(v['titulo'])}]({v['enlace']}) "
                 f"| {esc(v['empresa'])} | {esc(v['lugar'])} | {v.get('modalidad', '')} | {como(v)} | {v['id']} |")
    if not buenas:
        L.append("| | | Nada que pase el filtro | | | | | |")
    write_atomic(SALIDA, "\n".join(L) + "\n")


if __name__ == "__main__":
    dias = int(sys.argv[sys.argv.index("--dias") + 1]) if "--dias" in sys.argv else 2
    res = recoger(date.today(), dias, gmail="--sin-gmail" not in sys.argv)
    for v in res["nuevas"]:
        print(f"{v['puntos']:>2}  {v['titulo']} · {v['empresa']} · {v['lugar']} · {v.get('modalidad', '')} · {como(v)}")
    print(f"\n{len(res['nuevas'])} nuevas hoy · reclutadores: {[c['de'] + ' — ' + c['asunto'] for c in res['reclutadores']]}")
    for a in res["avisos"]:
        print("aviso:", a)
