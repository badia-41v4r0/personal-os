"use client";

// Calendario unificado: Google (sin Family), uni, tareas, trabajo, gym y vida en una sola vista.
// Solo lee de /calendar; marcar como hecho usa los mismos endpoints que las páginas de origen.

import Link from "next/link";
import { Fragment, useEffect, useMemo, useRef, useState } from "react";
import { cn } from "cn";
import { Check, ChevronLeft, ChevronRight, ExternalLink, RefreshCw, Undo2 } from "lucide-react";
import { ErrorState, Loading } from "@/components/cc/states";
import { TaskCheck } from "@/components/cc/task-check";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { post } from "@/lib/api";
import { useApi } from "@/lib/hooks";

type Item = {
  id: string; capa: string; titulo: string; dia: string; hasta: string;
  inicio: string | null; fin: string | null; hecho: boolean | null; detalle: string; enlace: string | null; clave: string | null;
};
type Resp = { desde: string; hasta: string; hoy: string; capas: string[]; items: Item[]; errores: Record<string, string> };

const CAPAS: { id: string; label: string; dot: string; chip: string }[] = [
  { id: "google", label: "Google", dot: "bg-acc", chip: "border-acc/40 bg-acc-soft" },
  { id: "uni", label: "Uni", dot: "bg-info", chip: "border-info/35 bg-info-soft" },
  { id: "tareas", label: "Tareas", dot: "bg-plum", chip: "border-plum/35 bg-plum-soft" },
  { id: "trabajo", label: "Trabajo", dot: "bg-chart-5", chip: "border-chart-5/35 bg-bad-soft" },
  { id: "gym", label: "Gym", dot: "bg-warn", chip: "border-warn/35 bg-warn-soft" },
  { id: "vida", label: "Vida", dot: "bg-faint", chip: "border-line-2 bg-fill" },
];
const CAPA = Object.fromEntries(CAPAS.map((c) => [c.id, c]));
const VISTAS = [["dia", "Día"], ["semana", "Semana"], ["mes", "Mes"], ["lista", "Lista"]] as const;
const PX_HORA = 48;  // alto de cada hora en la vista de día
const HORA_INICIAL = 7;  // hasta dónde se desplaza al abrir
type Vista = (typeof VISTAS)[number][0];
const KEY = "cc-calendar-prefs";

const iso = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
const parse = (s: string) => new Date(s + "T12:00:00");
const addDays = (d: Date, n: number) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
const lunes = (d: Date) => addDays(d, -((d.getDay() + 6) % 7));
const fmt = (s: string, o: Intl.DateTimeFormatOptions) => parse(s).toLocaleDateString("es-ES", o);
const hora = (i: Item) => (i.inicio ? (i.fin ? `${i.inicio}–${i.fin}` : i.inicio) : "");

/** Días que ocupa un elemento dentro del rango visible (los de varios días aparecen en cada uno). */
function porDia(items: Item[], desde: string, hasta: string) {
  const m = new Map<string, Item[]>();
  for (const it of items) {
    let d = it.dia < desde ? desde : it.dia;
    const fin = it.hasta > hasta ? hasta : it.hasta;
    for (let n = 0; d <= fin && n < 62; n++) {
      m.set(d, [...(m.get(d) ?? []), it]);
      d = iso(addDays(parse(d), 1));
    }
  }
  return m;
}

function Chip({ it, onClick, selected }: { it: Item; onClick?: () => void; selected?: boolean }) {
  const c = CAPA[it.capa];
  return (
    <button type="button" onClick={onClick} title={`${c.label}: ${it.titulo}`}
      className={cn("flex w-full min-w-0 items-center gap-1 rounded border px-1 py-0.5 text-left text-[11px] leading-tight", c.chip, it.hecho && "opacity-50 line-through", selected && "ring-1 ring-primary")}>
      {it.inicio && <span className="shrink-0 tabular-nums text-muted-foreground">{it.inicio}</span>}
      <span className="truncate">{it.titulo}</span>
    </button>
  );
}

function Fila({ it, onChanged, hora: conHora = false }: { it: Item; onChanged: () => void; hora?: boolean }) {
  const c = CAPA[it.capa];
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState<string | null>(null);
  async function alternar() {
    if (!it.clave) return;
    setBusy(true);
    setErr(null);
    try { await post("/me/education/check", { clave: it.clave, hecho: !it.hecho }); onChanged(); }
    catch (e) { setErr(e instanceof Error ? e.message : String(e)); onChanged(); }
    finally { setBusy(false); }
  }
  const marca = "mt-0.5 size-[22px] before:-inset-3";
  return (
    <li className="flex items-stretch gap-3 py-2.5 text-sm">
      {conHora && <span className="w-11 shrink-0 pt-0.5 text-[13px] font-medium tabular-nums text-muted-foreground">{it.inicio ?? ""}</span>}
      <span className={cn("w-1 shrink-0 rounded-full", c.dot, it.hecho && "opacity-40")} aria-hidden />
      <div className="min-w-0 flex-1">
        <div className={cn("font-medium break-words", it.hecho && "font-normal text-muted-foreground line-through")}>{it.titulo}</div>
        {err && <div role="alert" className="text-xs text-destructive">{err}</div>}
        <div className="text-xs text-muted-foreground">
          <span className="font-medium">{c.label}</span>
          {hora(it) && !conHora && ` · ${hora(it)}`}{conHora && it.fin && ` · hasta ${it.fin}`}{!hora(it) && it.capa === "google" && " · todo el día"}
          {it.detalle && ` · ${it.detalle}`}
        </div>
      </div>
      {it.capa === "tareas" ? (
        <span className="-my-1 grid min-w-8 shrink-0 place-items-center"><TaskCheck texto={it.titulo} hecho={!!it.hecho} onDone={onChanged} className={marca} /></span>
      ) : it.capa === "uni" && it.clave ? (
        <span className="-my-1 grid min-w-8 shrink-0 place-items-center">
          <button type="button" onClick={alternar} disabled={busy} aria-label={it.hecho ? `Deshacer «${it.titulo}»` : `Marcar «${it.titulo}» como hecho`}
            title={err ?? (it.hecho ? "Deshacer" : "Marcar como hecho")}
            className={cn("relative inline-flex shrink-0 items-center justify-center rounded-[5px] ring-1 ring-border before:absolute before:content-[''] hover:ring-success", marca, err && "ring-destructive")}>
            {it.hecho ? <Undo2 className="size-3.5" /> : <Check className="size-3.5 text-success opacity-0 hover:opacity-100 focus-visible:opacity-100" />}
          </button>
        </span>
      ) : null}
      {it.enlace && <Link href={it.enlace} aria-label={`Abrir ${c.label}`} className="-my-2 -mr-2 grid size-11 shrink-0 place-items-center text-muted-foreground hover:text-acc-ink active:text-acc-ink"><ExternalLink className="size-4" /></Link>}
    </li>
  );
}

const DIAS_CORTOS = ["L", "M", "X", "J", "V", "S", "D"];
/** Tira de la semana (como en Cabina): un botón por día con puntos de color de lo que hay. */
function Tira({ desde, sel, hoy, dias, onSel }: { desde: string; sel: string; hoy: string; dias: Map<string, Item[]>; onSel: (d: string) => void }) {
  return (
    <div className="grid grid-cols-7 gap-1" role="group" aria-label="Días de la semana">
      {DIAS_CORTOS.map((l, n) => {
        const d = iso(addDays(parse(desde), n));
        const caps = [...new Set((dias.get(d) ?? []).map((i) => i.capa))].slice(0, 3);
        const on = d === sel;
        return (
          <button key={d} type="button" onClick={() => onSel(d)} aria-pressed={on} aria-label={fmt(d, { weekday: "long", day: "numeric", month: "long" })}
            className={cn("flex min-h-[4.5rem] min-w-0 flex-col items-center justify-center gap-0.5 rounded-2xl py-1.5 transition-colors", on ? "bg-foreground text-background" : "hover:bg-fill active:bg-fill")}>
            <span className={cn("text-[11px] font-medium", on ? "text-background/70" : "text-muted-foreground")}>{l}</span>
            <span className={cn("text-lg leading-tight font-semibold tabular-nums", !on && d === hoy && "text-acc-ink")}>{parse(d).getDate()}</span>
            <span className="flex h-1.5 items-center gap-0.5" aria-hidden>{caps.map((cp) => <span key={cp} className={cn("size-1.5 rounded-full", CAPA[cp].dot)} />)}</span>
          </button>
        );
      })}
    </div>
  );
}

const minutos = (h: string) => { const [a, b] = h.split(":").map(Number); return a * 60 + b; };

/** Coloca los elementos con hora en columnas para que los solapados no se pisen. */
function disponer(items: Item[], dia: string) {
  const bloques = items.filter((i) => i.inicio).map((i) => {
    const ini = i.dia < dia ? 0 : minutos(i.inicio!);
    let fin = i.hasta > dia ? 24 * 60 : i.fin ? minutos(i.fin) : ini + 60;
    if (fin <= ini) fin = Math.min(ini + 60, 24 * 60);
    return { it: i, ini, fin, col: 0, cols: 1 };
  }).sort((a, b) => a.ini - b.ini || a.fin - b.fin);
  let grupo: typeof bloques = [];
  let tope = -1;
  const cerrar = () => { const n = Math.max(0, ...grupo.map((b) => b.col)) + 1; grupo.forEach((b) => { b.cols = n; }); grupo = []; };
  for (const b of bloques) {
    if (grupo.length && b.ini >= tope) cerrar();
    const usadas = new Set(grupo.filter((g) => g.fin > b.ini).map((g) => g.col));
    while (usadas.has(b.col)) b.col++;
    grupo.push(b);
    tope = Math.max(tope, b.fin);
  }
  cerrar();
  return bloques;
}

const duracion = (m: number) => (m >= 60 ? `${Math.floor(m / 60)} h${m % 60 ? ` ${m % 60}` : ""}` : `${m} min`);

/** Línea de tiempo del día (la de Cabina): horas a la izquierda, «ahora» y los huecos libres entre bloques. */
function Linea({ items, dia, hoy, ahora, onChanged }: { items: Item[]; dia: string; hoy: string; ahora: Date; onChanged: () => void }) {
  const horas = items.filter((i) => i.inicio).sort((a, b) => a.inicio!.localeCompare(b.inicio!));
  const min = ahora.getHours() * 60 + ahora.getMinutes();
  const marca = dia === hoy ? horas.filter((i) => minutos(i.inicio!) <= min).length : -1;
  const reloj = `${String(ahora.getHours()).padStart(2, "0")}:${String(ahora.getMinutes()).padStart(2, "0")}`;
  const ahoraFila = (k: string) => (
    <li key={k} aria-label="Hora actual" className="flex items-center gap-2 py-1" role="separator">
      <span className="size-2 shrink-0 rounded-full bg-acc" /><span className="h-px flex-1 bg-acc" /><span className="text-xs font-semibold text-acc-ink tabular-nums">{reloj}</span>
    </li>
  );
  return (
    <ul className="divide-y divide-border">
      {marca === 0 && ahoraFila("a0")}
      {horas.map((it, n) => {
        const prev = n > 0 ? horas[n - 1] : null;
        const hueco = prev?.fin ? minutos(it.inicio!) - minutos(prev.fin) : 0;
        return (
          <Fragment key={it.id}>
            {hueco >= 60 && <li className="flex items-center gap-3 py-2.5 text-xs text-muted-foreground"><span className="w-11 shrink-0 tabular-nums">{prev!.fin}</span><span>Hueco libre · {duracion(hueco)}</span></li>}
            <Fila it={it} onChanged={onChanged} hora />
            {marca === n + 1 && n + 1 < horas.length && ahoraFila(`a${n + 1}`)}
          </Fragment>
        );
      })}
      {marca === horas.length && horas.length > 0 && ahoraFila("af")}
    </ul>
  );
}

function VistaDia({ items, dia, hoy, onChanged }: { items: Item[]; dia: string; hoy: string; onChanged: () => void }) {
  const caja = useRef<HTMLDivElement>(null);
  const [ahora, setAhora] = useState(() => new Date());
  const [porHoras, setPorHoras] = useState(false);
  useEffect(() => { const t = setInterval(() => setAhora(new Date()), 60_000); return () => clearInterval(t); }, []);
  useEffect(() => { if (porHoras) caja.current?.scrollTo({ top: HORA_INICIAL * PX_HORA - 8 }); }, [dia, porHoras]);
  const bloques = useMemo(() => disponer(items, dia), [items, dia]);
  const sinHora = items.filter((i) => !i.inicio);
  const min = ahora.getHours() * 60 + ahora.getMinutes();
  return (
    <Card>
      <CardContent className="space-y-3 pt-4">
        {sinHora.length > 0 && (
          <section aria-label="Sin hora">
            <h3 className="mb-1 text-xs font-semibold tracking-[0.09em] text-muted-foreground uppercase">Sin hora</h3>
            <ul className="divide-y divide-border">{sinHora.map((it) => <Fila key={it.id} it={it} onChanged={onChanged} />)}</ul>
          </section>
        )}
        <div className="flex items-center justify-between gap-2">
          <h3 className="text-xs font-semibold tracking-[0.09em] text-muted-foreground uppercase">{porHoras ? "Por horas" : "Línea de tiempo"}</h3>
          <Button variant="ghost" size="sm" className="min-h-11 lg:min-h-8" aria-pressed={porHoras} onClick={() => setPorHoras((v) => !v)}>{porHoras ? "Ver línea de tiempo" : "Ver por horas"}</Button>
        </div>
        {!porHoras && bloques.length > 0 && <Linea items={items} dia={dia} hoy={hoy} ahora={ahora} onChanged={onChanged} />}
        {porHoras && (
          <div ref={caja} className="relative max-h-[34rem] overflow-y-auto rounded-xl border border-border" role="group" aria-label="Horas del día">
            <div className="relative" style={{ height: 24 * PX_HORA }}>
              {Array.from({ length: 24 }, (_, h) => (
                <div key={h} className="absolute inset-x-0 border-t border-border/60" style={{ top: h * PX_HORA }}>
                  <span className="absolute -top-2 left-1 bg-card px-0.5 text-[10px] tabular-nums text-muted-foreground">{String(h).padStart(2, "0")}:00</span>
                </div>
              ))}
              <div className="absolute inset-y-0 right-1 left-12">
                {bloques.map(({ it, ini, fin, col, cols }) => {
                  const c = CAPA[it.capa];
                  return (
                    <div key={it.id} title={`${c.label}: ${it.titulo} ${hora(it)}`}
                      className={cn("absolute overflow-hidden rounded-lg border px-1.5 py-0.5 text-[11px] leading-tight", c.chip, it.hecho && "opacity-50")}
                      style={{ top: (ini / 60) * PX_HORA, height: Math.max(((fin - ini) / 60) * PX_HORA - 2, 18), left: `${(col / cols) * 100}%`, width: `calc(${100 / cols}% - 2px)` }}>
                      <div className={cn("truncate font-medium", it.hecho && "line-through")}>{it.titulo}</div>
                      <div className="truncate text-muted-foreground">{hora(it)}{it.detalle && ` · ${it.detalle}`}</div>
                    </div>
                  );
                })}
                {dia === hoy && (
                  <div className="pointer-events-none absolute inset-x-0 z-10 border-t-2 border-acc" style={{ top: (min / 60) * PX_HORA }} aria-label="Hora actual">
                    <span className="absolute -top-1 -left-1 size-2 rounded-full bg-acc" />
                  </div>
                )}
              </div>
            </div>
          </div>
        )}
        {bloques.length === 0 && sinHora.length === 0 && <p className="py-4 text-center text-sm text-muted-foreground">Nada este día con las capas activas.</p>}
      </CardContent>
    </Card>
  );
}

export function UnifiedCalendar() {
  const hoy = iso(new Date());
  const [vista, setVista] = useState<Vista>("dia");
  const [ancla, setAncla] = useState(hoy);
  const [sel, setSel] = useState(hoy);
  const [capas, setCapas] = useState<string[]>(CAPAS.map((c) => c.id));
  const [canvas, setCanvas] = useState(false);

  useEffect(() => {
    try {
      const p = JSON.parse(localStorage.getItem(KEY) ?? "{}");
      if (Array.isArray(p.capas)) setCapas(p.capas.filter((c: string) => CAPA[c]));
      if (typeof p.canvas === "boolean") setCanvas(p.canvas);
      if (VISTAS.some(([v]) => v === p.vista)) setVista(p.vista);
    } catch { /* sin almacenamiento: valores por defecto */ }
  }, []);
  useEffect(() => {
    try { localStorage.setItem(KEY, JSON.stringify({ capas, canvas, vista })); } catch { /* opcional */ }
  }, [capas, canvas, vista]);

  // Rango que se pide: el del día se pide con su semana entera para que la tira de días tenga sus puntos
  const { desde, hasta, titulo } = useMemo(() => {
    const a = parse(ancla);
    if (vista === "dia") {
      const l = lunes(a);
      return { desde: iso(l), hasta: iso(addDays(l, 6)), titulo: fmt(ancla, { weekday: "long", day: "numeric", month: "long" }) };
    }
    if (vista === "semana") {
      const l = lunes(a);
      return { desde: iso(l), hasta: iso(addDays(l, 6)), titulo: `${fmt(iso(l), { day: "numeric", month: "short" })} – ${fmt(iso(addDays(l, 6)), { day: "numeric", month: "short", year: "numeric" })}` };
    }
    const ini = new Date(a.getFullYear(), a.getMonth(), 1, 12);
    const fin = new Date(a.getFullYear(), a.getMonth() + 1, 0, 12);
    return { desde: iso(lunes(ini)), hasta: iso(addDays(lunes(fin), 6)), titulo: fmt(iso(ini), { month: "long", year: "numeric" }) };
  }, [ancla, vista]);

  const q = `/calendar?desde=${desde}&hasta=${hasta}&capas=${capas.join(",")}&canvas=${canvas}`;
  const r = useApi<Resp>(capas.length ? q : null, 300_000);
  const dias = useMemo(() => porDia(r.data?.items ?? [], desde, hasta), [r.data, desde, hasta]);
  const mesActual = parse(ancla).getMonth();

  const mover = (n: number) => {
    const a = parse(ancla);
    const nuevo = vista === "dia" ? addDays(a, n) : vista === "semana" ? addDays(a, 7 * n) : new Date(a.getFullYear(), a.getMonth() + n, 1, 12);
    setAncla(iso(nuevo));
    if (vista === "dia") setSel(iso(nuevo));
  };
  const alternarCapa = (id: string) => setCapas((c) => (c.includes(id) ? c.filter((x) => x !== id) : [...c, id]));
  const diasRango = useMemo(() => {
    const out: string[] = [];
    for (let d = desde; d <= hasta; d = iso(addDays(parse(d), 1))) out.push(d);
    return out;
  }, [desde, hasta]);
  const detalle = dias.get(sel) ?? [];
  const conTira = vista === "dia" || vista === "semana";
  const elegirDia = (d: string) => { setSel(d); if (vista === "dia") setAncla(d); };

  return (
    <div className="space-y-3">
      <div className="flex items-center gap-2">
        <div className="flex shrink-0 items-center gap-1">
          <Button variant="outline" size="icon" className="size-11 rounded-full lg:size-8" onClick={() => mover(-1)} aria-label="Anterior"><ChevronLeft /></Button>
          <Button variant="outline" className="h-11 rounded-full px-4 lg:h-8 lg:px-3" onClick={() => { setAncla(hoy); setSel(hoy); }}>Hoy</Button>
          <Button variant="outline" size="icon" className="size-11 rounded-full lg:size-8" onClick={() => mover(1)} aria-label="Siguiente"><ChevronRight /></Button>
        </div>
        <h2 className="min-w-0 flex-1 basis-0 text-base leading-tight font-semibold first-letter:uppercase">{titulo}</h2>
        <Button variant="ghost" size="icon" className="size-11 rounded-full lg:size-8" onClick={() => r.reload()} aria-label="Actualizar"><RefreshCw /></Button>
      </div>

      <div className="flex rounded-full bg-fill p-1" role="tablist" aria-label="Vista">
        {VISTAS.map(([v, l]) => (
          <button key={v} type="button" role="tab" aria-selected={vista === v} onClick={() => { if (v === "dia") setAncla(sel); setVista(v); }}
            className={cn("min-h-11 flex-1 rounded-full px-3 text-sm transition-colors lg:min-h-9", vista === v ? "bg-card font-medium text-foreground shadow-card" : "text-muted-foreground hover:text-foreground")}>{l}</button>
        ))}
      </div>

      {conTira && <div className={cn(vista === "semana" && "md:hidden")}><Tira desde={desde} sel={vista === "dia" ? ancla : sel} hoy={hoy} dias={dias} onSel={elegirDia} /></div>}

      <div className="-mx-4 flex items-center gap-1.5 overflow-x-auto px-4 [scrollbar-width:none] lg:mx-0 lg:flex-wrap lg:px-0 [&::-webkit-scrollbar]:hidden" aria-label="Capas">
        {CAPAS.map((c) => {
          const on = capas.includes(c.id);
          return (
            <button key={c.id} type="button" onClick={() => alternarCapa(c.id)} aria-pressed={on}
              className={cn("inline-flex min-h-11 shrink-0 items-center gap-1.5 rounded-full border px-3.5 text-xs lg:min-h-8", on ? "border-line-2 bg-card" : "border-dashed text-muted-foreground opacity-60")}>
              <span className={cn("size-2 rounded-full", c.dot)} aria-hidden />{c.label}
            </button>
          );
        })}
        <label className="ml-1 inline-flex min-h-11 shrink-0 items-center gap-2 text-xs whitespace-nowrap text-muted-foreground lg:min-h-8" title="Sus entregas ya salen en Uni; activarlo las duplica">
          <input type="checkbox" className="size-4 accent-primary" checked={canvas} onChange={(e) => setCanvas(e.target.checked)} /> Incluir calendario de Canvas
        </label>
      </div>

      {r.error && <ErrorState message={r.error} />}
      {Object.entries(r.data?.errores ?? {}).map(([k, m]) => <ErrorState key={k} message={`${CAPA[k]?.label ?? k}: ${m}`} />)}
      {!capas.length && <p className="text-sm text-muted-foreground">Activa al menos una capa.</p>}
      {!r.data && !r.error && capas.length > 0 && <Loading rows={8} />}

      {r.data && (
        <div className={cn("grid gap-3", vista !== "dia" && "lg:grid-cols-[1fr_20rem]")}>
          <div>
            {vista === "dia" && <VistaDia items={dias.get(ancla) ?? []} dia={ancla} hoy={hoy} onChanged={r.reload} />}
            {vista === "mes" && (
              <div className="hidden md:block">
                <div className="grid grid-cols-7 gap-px overflow-hidden rounded-xl border border-border bg-border text-xs shadow-card">
                  {["Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom"].map((n) => <div key={n} className="bg-muted px-2 py-1.5 font-medium text-muted-foreground">{n}</div>)}
                  {diasRango.map((d) => {
                    const its = dias.get(d) ?? [];
                    return (
                      <div key={d} onClick={() => setSel(d)}
                        className={cn("min-h-24 min-w-0 cursor-pointer space-y-0.5 bg-card p-1", parse(d).getMonth() !== mesActual && "bg-muted/40 text-muted-foreground", d === sel && "ring-2 ring-inset ring-primary")}>
                        <div className={cn("px-1 text-[11px]", d === hoy && "font-bold text-acc-ink")}>{parse(d).getDate()}</div>
                        {its.slice(0, 3).map((it) => <Chip key={it.id} it={it} onClick={() => setSel(d)} />)}
                        {its.length > 3 && <div className="px-1 text-[11px] text-muted-foreground">+{its.length - 3} más</div>}
                      </div>
                    );
                  })}
                </div>
              </div>
            )}
            {vista === "semana" && (
              <div className="hidden gap-2 md:grid md:grid-cols-7">
                {diasRango.map((d) => (
                  <div key={d} onClick={() => setSel(d)} className={cn("min-w-0 cursor-pointer space-y-1 rounded-xl bg-card p-2 shadow-card ring-1 ring-foreground/[0.07]", d === sel && "ring-2 ring-primary")}>
                    <div className={cn("text-xs font-medium first-letter:uppercase", d === hoy && "text-acc-ink")}>{fmt(d, { weekday: "short", day: "numeric" })}</div>
                    {(dias.get(d) ?? []).map((it) => <Chip key={it.id} it={it} onClick={() => setSel(d)} />)}
                  </div>
                ))}
              </div>
            )}
            {/* Lista: vista elegida, o la del móvil cuando la rejilla no cabe */}
            <div className={cn(vista === "dia" && "hidden", vista !== "lista" && "md:hidden")}>
              <Card>
                <CardContent className="space-y-4 pt-4">
                  {[...dias.entries()].sort(([a], [b]) => a.localeCompare(b)).filter(([d]) => vista === "semana" || parse(d).getMonth() === mesActual).map(([d, its]) => (
                    <section key={d}>
                      <h3 className={cn("mb-1 text-xs font-semibold tracking-[0.09em] uppercase", d === hoy ? "text-acc-ink" : "text-muted-foreground")}>{d === hoy ? "Hoy · " : ""}{fmt(d, { weekday: "long", day: "numeric", month: "short" })}</h3>
                      <ul className="divide-y divide-border">{its.map((it) => <Fila key={it.id} it={it} onChanged={r.reload} hora />)}</ul>
                    </section>
                  ))}
                  {dias.size === 0 && <p className="py-6 text-center text-sm text-muted-foreground">Nada en este periodo con las capas activas.</p>}
                </CardContent>
              </Card>
            </div>
          </div>

          <Card className={cn("hidden h-fit md:block", vista === "dia" && "md:hidden")}>
            <CardContent className="pt-4">
              <div className="mb-1 flex items-center justify-between gap-2">
                <h3 className="text-sm font-medium first-letter:uppercase">{sel === hoy ? "Hoy · " : ""}{fmt(sel, { weekday: "long", day: "numeric", month: "long" })}</h3>
                <Button variant="outline" size="sm" className="rounded-full" onClick={() => { setAncla(sel); setVista("dia"); }}>Abrir el día</Button>
              </div>
              {detalle.length === 0 ? <p className="py-4 text-sm text-muted-foreground">Nada este día.</p> : (
                <ul className="divide-y divide-border">{detalle.map((it) => <Fila key={it.id} it={it} onChanged={r.reload} hora />)}</ul>
              )}
            </CardContent>
          </Card>
        </div>
      )}
    </div>
  );
}
