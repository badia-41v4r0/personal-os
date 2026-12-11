"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { Bell, Check, CheckCheck, ChevronRight, CircleCheck, CircleX, Paperclip, ShieldAlert, Sparkles, TriangleAlert, Undo2 } from "lucide-react";
import { cn } from "cn";
import { PageHeader, usePanel } from "@/components/cc/shell";
import { ErrorState, Loading } from "@/components/cc/states";
import { Button } from "@/components/ui/button";
import { api, post } from "@/lib/api";
import { clock, timeAgo } from "@/lib/format";
import { useApi } from "@/lib/hooks";
import { asistente } from "@/lib/asistente";
import { DetalleAccion, DetalleAviso, DetallePasada, DetallePropuesta, DetalleSolicitud, Kbd } from "./detalle";
import { type ActionItem, type Approvals, type Aviso, type Cap, ETIQUETA, type Fila, type Requests, type Tab, TONO, areaDe, datosDe } from "./tipos";

// Bandeja como pantalla de triage: primero lo que espera tu decisión (con lo que pasa si apruebas o rechazas), luego lo que hay que leer.
// En pantallas anchas (del propio contenedor, no de la ventana) lista y detalle van lado a lado; en estrechas, lista y detalle por separado.

const TABS: [Tab, string][] = [["decidir", "Por decidir"], ["avisos", "Avisos"], ["solicitudes", "Solicitudes"]];
const DESHACER_MS = 6000;
const ESTADO: Record<string, string> = { done: "Aprobada", error: "Con error", failed: "Con error", rejected: "Rechazada", expired: "Caducada", pending: "Pendiente" };

type Cola = { key: string; texto: string; timer: number; enviando: boolean };

function Fila_({ f, sel, onClick, oculta }: { f: Fila; sel: boolean; onClick: () => void; oculta?: boolean }) {
  const Icono = f.icono;
  return (
    <li className={cn(oculta && "hidden @3xl:list-item")}>
      <button type="button" onClick={onClick} aria-current={sel ? "true" : undefined} data-fila={f.id}
        className={cn("grid min-h-16 w-full grid-cols-[40px_1fr_auto] items-center gap-3.5 px-4 py-3 text-left outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring/60 focus-visible:ring-inset @3xl:px-5",
          sel ? "@3xl:bg-card @3xl:shadow-[inset_3px_0_0_var(--acc)]" : "hover:bg-fill/60", f.pasada && "text-muted-foreground")}>
        <span className={cn("grid size-10 place-items-center self-start rounded-xl", f.pasada ? "bg-transparent" : TONO[f.tono])}><Icono className="size-[18px]" /></span>
        <span className="min-w-0">
          <span className={cn("block text-[15.5px] leading-snug", f.nuevo ? "font-semibold" : f.pasada ? "text-[14.5px]" : "font-medium", !f.pasada && "line-clamp-2")}>{f.titulo}</span>
          <span className="block truncate text-[13px] text-muted-foreground">{f.sub}</span>
        </span>
        <span className="flex items-center gap-2 self-start pt-0.5 text-[12.5px] text-muted-foreground">
          {f.hora}
          {f.nuevo && <span className="size-2 rounded-full bg-acc" aria-label="Sin leer" />}
          <ChevronRight className="size-4 @3xl:hidden" aria-hidden />
        </span>
      </button>
    </li>
  );
}

export function Bandeja() {
  const { lastEvent } = usePanel();
  const acciones = useApi<ActionItem[]>("/actions?estado=pending", 60_000);
  const hechas = useApi<ActionItem[]>("/actions?limit=40", 60_000);
  const caps = useApi<Cap[]>("/actions/capabilities");
  const aprob = useApi<Approvals>("/approvals", 60_000);
  const avisos = useApi<Aviso[]>("/notifications", 60_000);
  const solic = useApi<Requests>("/requests", 60_000);
  const [tab, setTab] = useState<Tab | null>(null);
  const [sel, setSel] = useState<string | null>(null);
  const [abierto, setAbierto] = useState(false);
  const [cola, setCola] = useState<Cola[]>([]);
  const [motivos, setMotivos] = useState<Record<string, string>>({});
  const [err, setErr] = useState<string | null>(null);
  const caja = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const t = new URLSearchParams(window.location.search).get("t") as Tab | null;
    if (t && TABS.some(([k]) => k === t)) setTab(t);
  }, []);

  // Tiempo real: los mismos eventos que ya usaba la Bandeja
  const { reload: rAcc } = acciones, { reload: rHechas } = hechas, { reload: rAprob } = aprob, { reload: rAvisos } = avisos;
  useEffect(() => {
    if (!lastEvent) return;
    if (lastEvent.type === "notification.created") { void rAvisos(); void rAcc(); void rHechas(); }
    if (lastEvent.type === "action.changed") { void rAcc(); void rHechas(); }
    if (lastEvent.type === "approval.decided") void rAprob();
  }, [lastEvent, rAvisos, rAcc, rHechas, rAprob]);

  const ocultos = useMemo(() => new Set(cola.map((c) => c.key)), [cola]);
  const capTitulo = useCallback((c: string) => caps.data?.find((x) => x.name === c)?.title ?? c, [caps.data]);

  // ---------- decidir con ventana para deshacer: la petición al servidor sale pasados unos segundos ----------
  const programar = (key: string, texto: string, ejecutar: () => Promise<unknown>) => {
    setErr(null);
    const timer = window.setTimeout(async () => {
      setCola((c) => c.map((x) => (x.key === key ? { ...x, enviando: true } : x)));
      try {
        await ejecutar();
      } catch (e) {
        setErr(e instanceof Error ? e.message : String(e));
      }
      await Promise.all([rAcc(), rHechas(), rAprob()]);
      setCola((c) => c.filter((x) => x.key !== key));
    }, DESHACER_MS);
    setCola((c) => [...c.filter((x) => x.key !== key), { key, texto, timer, enviando: false }]);
  };
  const deshacer = (key: string) => {
    const x = cola.find((c) => c.key === key);
    if (x) window.clearTimeout(x.timer);
    setCola((c) => c.filter((y) => y.key !== key));
  };
  const decidirAccion = (a: ActionItem, aprobar: boolean) =>
    programar(`a:${a.id}`, `${aprobar ? "Aprobada" : "Rechazada"}: ${a.summary}`, () => post(`/actions/${a.id}/decide`, { aprobar, hash: a.hash }));
  const decidirPropuesta = (nombre: string, huella: string, aprobar: boolean) =>
    programar(`p:${nombre}`, `${aprobar ? "Instalando" : "Rechazada"}: ${nombre}`, () =>
      aprobar ? post(`/approvals/proposals/${nombre}/approve`, { hash: huella }) : post(`/approvals/proposals/${nombre}/reject`, { motivo: motivos[nombre] ?? "" }));
  const deshacerHecha = async (a: ActionItem) => {
    setErr(null);
    try {
      await post(`/actions/${a.id}/undo`);
    } catch (e) {
      setErr(e instanceof Error ? e.message : String(e));
    }
    void rAcc();
    void rHechas();
  };
  const leer = async (id: number) => {
    try {
      await api(`/notifications/${id}/read`, { method: "POST" });
    } catch (e) {
      setErr(e instanceof Error ? e.message : String(e));
    }
    void rAvisos();
  };
  const leerTodo = async () => {
    setErr(null);
    try {
      await post("/notifications/read-all");
    } catch (e) {
      setErr(e instanceof Error ? e.message : String(e));
    }
    void rAvisos();
  };

  // ---------- filas ----------
  const decisiones = useMemo(() => {
    const as = (acciones.data ?? []).filter((a) => !ocultos.has(`a:${a.id}`)).sort((a, b) => b.created_at.localeCompare(a.created_at));
    const ps = (aprob.data?.pendientes ?? []).filter((p) => !ocultos.has(`p:${p.nombre}`));
    const f: Fila[] = [
      ...as.map((a): Fila => {
        const ar = areaDe(a.capability);
        return { id: `a:${a.id}`, tono: ar.tono, icono: ar.icono, titulo: a.summary, sub: `${ar.nombre} · ${a.reason || `lo pide ${a.actor}`}`, hora: timeAgo(a.created_at), grupo: "Por decidir", decision: true };
      }),
      ...ps.map((p): Fila => ({ id: `p:${p.nombre}`, tono: "plum", icono: Paperclip, titulo: p.nombre, sub: `Propuesta · ${p.tipo ?? "?"}${p.valida ? "" : " · no válida"}`, grupo: "Por decidir", decision: true })),
    ];
    return f;
  }, [acciones.data, aprob.data, ocultos]);

  const pasadas = useMemo(() => {
    const as = (hechas.data ?? []).filter((a) => !["pending", "executing"].includes(a.status) && !ocultos.has(`a:${a.id}`))
      .map((a) => ({ ts: a.created_at, f: { id: `ha:${a.id}`, tono: a.status === "done" ? "acc" : a.status === "rejected" ? "bad" : "warn", icono: a.status === "done" ? CircleCheck : CircleX, titulo: a.summary, sub: `${ESTADO[a.status] ?? a.status}${a.decided_by ? ` · ${a.decided_by}` : ""}`, hora: timeAgo(a.created_at), grupo: "Ya decidido", pasada: true } as Fila }));
    const hs = (aprob.data?.historial ?? []).map((h) => ({ ts: h.decided_at, f: { id: `hp:${h.id}`, tono: h.status === "done" ? "acc" : h.status === "rejected" ? "bad" : "warn", icono: h.status === "done" ? CircleCheck : CircleX, titulo: h.action, sub: `${ESTADO[h.status] ?? h.status} · ${h.decided_by}`, hora: clock(h.decided_at), grupo: "Ya decidido", pasada: true } as Fila }));
    return [...as, ...hs].sort((a, b) => b.ts.localeCompare(a.ts)).slice(0, 12).map((x) => x.f);
  }, [hechas.data, aprob.data, ocultos]);

  const filasAvisos = useMemo(() => {
    const l = [...(avisos.data ?? [])].sort((a, b) => Number(a.read) - Number(b.read));
    return l.map((n): Fila => ({
      id: `n:${n.id}`, tono: n.level === "critical" ? "bad" : n.level === "action" ? "acc" : "gris", icono: n.level === "critical" ? TriangleAlert : n.level === "action" ? Sparkles : Bell,
      titulo: n.title, sub: n.body ? n.body.split("\n")[0] : n.level === "critical" ? "Crítico" : "Aviso", hora: timeAgo(n.ts), nuevo: !n.read, pasada: n.read, grupo: n.read ? "Leídos" : "Sin leer",
    }));
  }, [avisos.data]);

  const filasSolic = useMemo(() => [
    ...(solic.data?.pendientes ?? []).map((s, i): Fila => ({ id: `s:${i}`, tono: "warn", icono: ShieldAlert, titulo: s.texto.split("\n")[0].slice(0, 120), sub: `${s.fecha} · ${asistente()}`, grupo: "Pendientes" })),
    ...(solic.data?.hechas ?? []).map((s, i): Fila => ({ id: `r:${i}`, tono: "acc", icono: CircleCheck, titulo: s.texto.split("\n")[0].slice(0, 120), sub: `${s.resuelta ?? "Resuelta"} · ${s.fecha}`, grupo: "Resueltas", pasada: true })),
  ], [solic.data]);

  const nDecidir = decisiones.length;
  const nAvisos = (avisos.data ?? []).filter((a) => !a.read).length;
  const nSolic = solic.data?.pendientes.length ?? 0;
  const num: Record<Tab, number> = { decidir: nDecidir, avisos: nAvisos, solicitudes: nSolic };
  const cargando = [acciones, aprob, avisos, solic].every((x) => x.loading && !x.data);
  // Sin pestaña elegida: «Por decidir» si hay algo esperando, si no los avisos sin leer
  const activa: Tab = tab ?? (!cargando && nDecidir === 0 && nAvisos > 0 ? "avisos" : "decidir");
  const filas = activa === "decidir" ? [...decisiones, ...pasadas] : activa === "avisos" ? filasAvisos : filasSolic;
  const selEff = filas.find((f) => f.id === sel) ?? filas[0] ?? null;
  const abiertoEff = abierto && !!filas.find((f) => f.id === sel);

  const elegirTab = (k: Tab) => {
    setTab(k);
    setSel(null);
    setAbierto(false);
    window.history.replaceState(null, "", k === "decidir" ? "/bandeja/" : `/bandeja/?t=${k}`);
  };
  const abrir = (f: Fila) => {
    setSel(f.id);
    setAbierto(true);
    if (f.id.startsWith("n:") && f.nuevo) void leer(Number(f.id.slice(2)));
  };

  // ---------- teclado: J/K moverse, A aprobar, R rechazar, Escape vuelve a la lista ----------
  const vivo = useRef({ filas, selEff, activa, decisiones, acciones: acciones.data, aprob: aprob.data, abiertoEff });
  const decidirRef = useRef({ decidirAccion, decidirPropuesta });
  useEffect(() => {
    vivo.current = { filas, selEff, activa, decisiones, acciones: acciones.data, aprob: aprob.data, abiertoEff };
    decidirRef.current = { decidirAccion, decidirPropuesta };
  });
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.metaKey || e.ctrlKey || e.altKey) return;
      const t = e.target as HTMLElement | null;
      if (t && (t.closest("input, textarea, select, [contenteditable=true], [role=dialog]") || (e.key !== "Escape" && t.closest("summary, a")))) return;
      const v = vivo.current;
      const ancho = (caja.current?.offsetWidth ?? 0) >= 768;
      const k = e.key.toLowerCase();
      if (k === "escape" && v.abiertoEff) { setAbierto(false); return; }
      if (k === "j" || k === "k") {
        if (!ancho || !v.filas.length) return;
        e.preventDefault();
        const i = Math.max(0, v.filas.findIndex((f) => f.id === v.selEff?.id));
        const n = v.filas[Math.min(v.filas.length - 1, Math.max(0, i + (k === "j" ? 1 : -1)))];
        setSel(n.id);
        caja.current?.querySelector<HTMLElement>(`[data-fila="${CSS.escape(n.id)}"]`)?.scrollIntoView({ block: "nearest" });
        return;
      }
      if ((k === "a" || k === "r") && v.activa === "decidir" && v.selEff?.decision && (ancho || v.abiertoEff)) {
        e.preventDefault();
        const aprobar = k === "a";
        if (v.selEff.id.startsWith("a:")) {
          const a = v.acciones?.find((x) => `a:${x.id}` === v.selEff?.id);
          if (a) decidirRef.current.decidirAccion(a, aprobar);
        } else {
          const p = v.aprob?.pendientes.find((x) => `p:${x.nombre}` === v.selEff?.id);
          if (p && (p.valida || !aprobar)) decidirRef.current.decidirPropuesta(p.nombre, p.huella, aprobar);
        }
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  // ---------- detalle ----------
  const atras = () => setAbierto(false);
  const detalle = () => {
    if (!selEff) {
      return (
        <div className="grid h-full min-h-60 place-items-center py-10 text-center text-sm text-muted-foreground">
          <div><CheckCheck className="mx-auto mb-2 size-6 text-acc" />{activa === "decidir" ? "Nada espera tu decisión." : activa === "avisos" ? "Todavía no hay avisos." : "No hay solicitudes."}</div>
        </div>
      );
    }
    const [tipo, ...resto] = selEff.id.split(":");
    const ref = resto.join(":");
    if (tipo === "a") {
      const a = acciones.data?.find((x) => x.id === ref);
      if (a) return <DetalleAccion a={a} titulo={capTitulo(a.capability)} pos={`${decisiones.findIndex((d) => d.id === selEff.id) + 1} de ${nDecidir}`} onDecidir={(ok) => decidirAccion(a, ok)} onAtras={atras} />;
    }
    if (tipo === "p") {
      const p = aprob.data?.pendientes.find((x) => x.nombre === ref);
      if (p) return <DetallePropuesta p={p} pos={`${decisiones.findIndex((d) => d.id === selEff.id) + 1} de ${nDecidir}`} motivo={motivos[p.nombre] ?? ""} setMotivo={(v) => setMotivos((m) => ({ ...m, [p.nombre]: v }))} onDecidir={(ok) => decidirPropuesta(p.nombre, p.huella, ok)} onAtras={atras} />;
    }
    if (tipo === "ha") {
      const a = hechas.data?.find((x) => x.id === ref);
      if (a) return <DetallePasada titulo={a.summary} estado={ESTADO[a.status] ?? a.status} tono={a.status === "done" ? "acc" : a.status === "rejected" ? "bad" : "warn"} quien={a.decided_by ?? ""} cuando={clock(a.created_at)} error={a.error}
        texto={a.result && Object.keys(a.result as object).length ? JSON.stringify(a.result, null, 2) : undefined} onDeshacer={a.status === "done" && a.reversible ? () => void deshacerHecha(a) : undefined} onAtras={atras} />;
    }
    if (tipo === "hp") {
      const h = aprob.data?.historial.find((x) => String(x.id) === ref);
      if (h) return <DetallePasada titulo={h.action} estado={ESTADO[h.status] ?? h.status} tono={h.status === "done" ? "acc" : h.status === "rejected" ? "bad" : "warn"} quien={h.decided_by} cuando={clock(h.decided_at)} error={h.status === "error" ? h.result : null} texto={h.status !== "error" ? h.impact : undefined} onAtras={atras} />;
    }
    if (tipo === "n") {
      const a = avisos.data?.find((x) => String(x.id) === ref);
      if (a) return <DetalleAviso a={a} onLeer={() => void leer(a.id)} onAtras={atras} />;
    }
    if (tipo === "s" || tipo === "r") {
      const s = tipo === "s" ? solic.data?.pendientes[Number(ref)] : solic.data?.hechas[Number(ref)];
      if (s) return <DetalleSolicitud texto={s.texto} fecha={s.fecha} resuelta={tipo === "r" ? (solic.data?.hechas[Number(ref)]?.resuelta || "sí") : null} ruta={solic.data?.path ?? null} onAtras={atras} />;
    }
    return null;
  };

  const errores = [acciones.error, aprob.error, avisos.error, solic.error, aprob.data?.error ? `No se pudieron leer las propuestas: ${aprob.data.error}` : null, err].filter(Boolean) as string[];
  const primera = decisiones[0];
  const primeraAcc = primera?.id.startsWith("a:") ? acciones.data?.find((x) => `a:${x.id}` === primera.id) : undefined;
  const primeraProp = primera?.id.startsWith("p:") ? aprob.data?.pendientes.find((x) => `p:${x.nombre}` === primera.id) : undefined;
  const mostrarDestacada = activa === "decidir" && !abiertoEff && primera;

  return (
    <div ref={caja} className="@container">
      <div className={cn(abiertoEff && "hidden @3xl:block")}>
        <PageHeader title="Bandeja" description={`Nada sale sin tu OK. Lo que espera tu decisión y lo que ${asistente()} te avisa, en un solo sitio.`} />
      </div>
      <div className="@3xl:grid @3xl:grid-cols-[minmax(300px,380px)_minmax(0,1fr)] @3xl:items-start">
        <section aria-label="Lista" className={cn("min-w-0 @3xl:border-r @3xl:border-border", abiertoEff && "hidden @3xl:block")}>
          <div role="tablist" aria-label="Bandeja" className="flex gap-1 rounded-full bg-fill p-1 @3xl:mx-4">
            {TABS.map(([k, l]) => (
              <button key={k} type="button" role="tab" id={`tab-${k}`} aria-selected={activa === k} tabIndex={activa === k ? 0 : -1} onClick={() => elegirTab(k)}
                onKeyDown={(e) => {
                  if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
                  const i = TABS.findIndex(([x]) => x === k);
                  const n = TABS[(i + (e.key === "ArrowRight" ? 1 : TABS.length - 1)) % TABS.length][0];
                  elegirTab(n);
                  requestAnimationFrame(() => document.getElementById(`tab-${n}`)?.focus());
                }}
                className={cn("flex min-h-11 flex-1 items-center justify-center gap-1.5 rounded-full px-2 text-[13.5px] outline-none focus-visible:ring-2 focus-visible:ring-ring/60 @3xl:min-h-9", activa === k ? "bg-card font-semibold shadow-card" : "text-muted-foreground hover:text-foreground")}>
                {l}
                {num[k] > 0 && <span className={cn("text-xs", k === "decidir" ? "font-bold text-acc-ink" : "")}>{num[k]}</span>}
              </button>
            ))}
          </div>
          <div className="mt-3 space-y-3 px-1 @3xl:px-4">{errores.map((m, i) => <ErrorState key={i} message={m} />)}</div>
          {cargando && <div className="px-1 pt-4 @3xl:px-5"><Loading rows={5} /></div>}

          {mostrarDestacada && (
            <article className="mt-4 rounded-3xl bg-card shadow-card @3xl:hidden" aria-label="Primera petición">
              <div className="flex items-center gap-2 px-[18px] pt-4">
                <span className="size-2 rounded-full bg-acc" />
                <span className={ETIQUETA}>{primeraAcc ? areaDe(primeraAcc.capability).nombre : "Propuesta"}</span>
                <span className="flex-1" />
                <span className="text-[12.5px] font-semibold text-muted-foreground">1 de {nDecidir}</span>
              </div>
              <h2 className="px-[18px] pt-2 text-xl leading-tight font-semibold tracking-tight">{primera.titulo}</h2>
              <p className="mx-[18px] mt-3 rounded-2xl bg-fill px-3.5 py-3 text-[14.5px] leading-snug break-words text-muted-foreground">
                <span className="line-clamp-3">{primeraAcc ? (datosDe(primeraAcc.payload).slice(0, 3).map(([k, v]) => `${k}: ${v}`).join(" · ") || capTitulo(primeraAcc.capability)) : (primeraProp?.descripcion || primeraProp?.impacto)}</span>
              </p>
              {(primeraAcc?.reason || primeraProp) && (
                <p className="flex gap-1.5 px-[18px] pt-2.5 text-[13.5px] text-muted-foreground"><Sparkles className="mt-0.5 size-3.5 shrink-0 text-acc-ink" />{primeraAcc?.reason || `Pide ${primeraProp?.solicitado_por}`}</p>
              )}
              <div className="grid grid-cols-[1fr_1.3fr_52px] gap-2 p-4">
                <Button variant="secondary" onClick={() => (primeraAcc ? decidirAccion(primeraAcc, false) : primeraProp && decidirPropuesta(primeraProp.nombre, primeraProp.huella, false))} className="h-12 rounded-full bg-fill text-[15px]">Rechazar</Button>
                {primeraAcc ? (
                  <Button onClick={() => decidirAccion(primeraAcc, true)} className="h-12 rounded-full bg-acc text-[15px] text-white hover:bg-acc/90 dark:text-[#10140F]"><Check className="size-4" /> Aprobar</Button>
                ) : (
                  <Button onClick={() => abrir(primera)} className="h-12 rounded-full bg-acc text-[15px] text-white hover:bg-acc/90 dark:text-[#10140F]">Revisar</Button>
                )}
                <Button variant="secondary" aria-label="Ver el detalle" onClick={() => abrir(primera)} className="h-12 rounded-full bg-fill px-0"><ChevronRight className="size-5" /></Button>
              </div>
            </article>
          )}

          {activa === "avisos" && nAvisos > 0 && (
            <div className="flex justify-end px-1 pt-3 @3xl:px-5">
              <Button variant="secondary" onClick={() => void leerTodo()} className="h-11 rounded-full bg-fill px-4 @3xl:h-9"><CheckCheck className="size-4" /> Marcar todo como leído</Button>
            </div>
          )}
          {activa === "decidir" && !cargando && nDecidir === 0 && (
            <p className="mt-4 flex items-center gap-2 rounded-2xl bg-acc-soft px-4 py-3.5 text-sm text-acc-ink @3xl:mx-4"><CheckCheck className="size-4" /> Nada espera tu decisión.</p>
          )}

          <ul className="mt-2" role="list">
            {filas.map((f, i) => {
              const cab = f.grupo !== filas[i - 1]?.grupo;
              return (
                <div key={f.id} className="contents">
                  {cab && (
                    <li role="presentation" className={cn(ETIQUETA, "px-4 pt-5 pb-1.5 @3xl:px-5", f.grupo === "Por decidir" && mostrarDestacada && nDecidir === 1 && "hidden @3xl:block")}>
                      <span className="@3xl:hidden">{f.grupo === "Por decidir" ? "En cola" : f.grupo}</span>
                      <span className="hidden @3xl:inline">{f.grupo}</span>
                    </li>
                  )}
                  <Fila_ f={f} sel={selEff?.id === f.id} onClick={() => abrir(f)} oculta={mostrarDestacada && i === 0} />
                </div>
              );
            })}
          </ul>

          {activa === "decidir" && (aprob.data?.archivo.length ?? 0) > 0 && (
            <details className="mt-3 px-4 pb-2 text-xs text-muted-foreground @3xl:px-5">
              <summary className="flex min-h-11 cursor-pointer items-center">Archivo de bin/aprobar ({aprob.data?.archivo.length})</summary>
              <ul className="space-y-1">{aprob.data?.archivo.map((x) => <li key={x.path} className="flex justify-between gap-2"><span className="truncate" title={x.path}>{x.nombre}</span><span className="shrink-0">{x.estado} · {x.fecha}</span></li>)}</ul>
            </details>
          )}
          <p className="hidden items-center gap-3 border-t border-border px-5 py-3 text-[12.5px] text-muted-foreground @3xl:flex">
            <span><kbd className="rounded-md bg-fill px-1.5 font-sans">J</kbd> <kbd className="rounded-md bg-fill px-1.5 font-sans">K</kbd> moverse</span>
            {activa === "decidir" && <><span><kbd className="rounded-md bg-fill px-1.5 font-sans">A</kbd> aprobar</span><span><kbd className="rounded-md bg-fill px-1.5 font-sans">R</kbd> rechazar</span></>}
          </p>
        </section>

        <section aria-label="Detalle" aria-live="polite" className={cn("min-w-0 pt-1 @3xl:sticky @3xl:top-4 @3xl:max-h-[calc(100dvh-2rem)] @3xl:overflow-y-auto @3xl:px-8 @3xl:pt-3 @3xl:pb-6", !abiertoEff && "hidden @3xl:block")}>
          {detalle()}
        </section>
      </div>

      <div className="pointer-events-none fixed inset-x-4 bottom-36 z-40 flex flex-col items-center gap-2 @3xl:bottom-20" role="status" aria-live="polite">
        {cola.filter((c) => !c.enviando).slice(-2).map((c) => (
          <div key={c.key} className="pointer-events-auto flex h-14 w-full max-w-md items-center gap-2 rounded-[18px] bg-foreground pr-2 pl-4 text-sm text-background shadow-[0_14px_30px_rgba(30,24,18,0.3)]">
            <span className="min-w-0 flex-1 truncate">{c.texto}</span>
            <button type="button" onClick={() => deshacer(c.key)} className="inline-flex h-11 items-center gap-1.5 rounded-xl px-3 font-semibold text-[#B9DCC5] outline-none hover:bg-white/10 focus-visible:ring-2 focus-visible:ring-ring dark:text-[#3F6151] dark:hover:bg-black/10">
              <Undo2 className="size-4" /> Deshacer
            </button>
          </div>
        ))}
      </div>
    </div>
  );
}
