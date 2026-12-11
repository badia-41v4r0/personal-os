"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { Bars } from "@/components/cc/charts";
import { CheckInCard, type CheckInView } from "@/components/cc/checkin-card";
import { usePanel } from "@/components/cc/shell";
import { PorConfigurar } from "@/components/cc/por-configurar";
import { Cabecera, Cartas, Breves, PORTADA_CSS, Programacion, Quieto, Seccion, TitularVista, type Breve, type Fila } from "@/components/cc/inicio/portada";
import { citasManana, edicionPorHora, entrenoHoy, hhmm, sumarDias, terminada, titularManana, titularNoche, type AgendaItem, type DatosTitular, type Edicion, type EventoManana } from "@/components/cc/inicio/titular";
import { visible } from "@/lib/instancia";
import { ErrorState, Loading } from "@/components/cc/states";
import { useApi } from "@/lib/hooks";
import { asistente } from "@/lib/asistente";

type Home = {
  saludo: string; nombre: string; fecha: string; foco: string[]; agenda: AgendaItem[]; agenda_error: string | null;
  gym: { sesiones: number; planificadas: number; volumen: number; series: number; volumen_pct: number | null; series_pct: number | null; por_dia: { dia: string; volumen: number }[] };
  estudios: { entregas_semana: number; proxima: { fecha: string; texto: string } | null };
  carrera: { pipeline: Record<string, number>; candidaturas: number; ofertas_nuevas: number };
  tareas: { pendientes: number; atrasadas: number };
  preocupa: { alertas: number; avisos: number };
  objetivos: { id: number; titulo: string; progreso: number | null }[] | null;
  finanzas: { ahorro: string; gastos: string; ingresos: string } | null;
  checkin: CheckInView;
  estado_general: { dias: number; checkins: number; de: number; animo: number | null; energia: number | null; sueno: number | null; habitos_hoy: [number, number] } | null;
  insights: { tipo: "aviso" | "siguiente" | "bien"; titulo: string; texto: string; fuente: string; url: string }[];
};

const INSIGHT: Record<string, string> = { aviso: "border-(--p-red)", siguiente: "border-(--p-ink-3)", bien: "border-(--p-green)" };

const signed = (n: number) => `${n > 0 ? "+" : ""}${n.toLocaleString("es-ES")} %`;
const aDate = (iso: string) => { const [y, m, d] = iso.split("-").map(Number); return new Date(y, m - 1, d); };
const diaDelAnio = (d: Date) => Math.floor((d.getTime() - new Date(d.getFullYear(), 0, 0).getTime()) / 86400000);

export default function Inicio() {
  const { lastEvent, inst } = usePanel();
  const home = useApi<Home>("/home", 120000);
  const { reload } = home;
  const [ahora, setAhora] = useState(() => new Date());
  const [forzada, setForzada] = useState<Edicion | null>(null);
  const edicion = forzada ?? edicionPorHora(ahora);
  const cuenta = useApi<{ unread: number; por_decidir: number }>("/notifications/count", 60000);
  // De noche se necesita lo de mañana, que /home no trae
  const manana = useApi<{ calendario: { eventos: EventoManana[] } }>(edicion === "noche" ? "/agenda?dias=2" : null);

  useEffect(() => {
    const t = setInterval(() => setAhora(new Date()), 60000);
    return () => clearInterval(t);
  }, []);
  useEffect(() => {
    if (lastEvent?.type === "tasks.changed" || lastEvent?.type === "gym.updated") {
      reload();
    }
  }, [lastEvent, reload]);

  if (home.error) return <ErrorState message={home.error} />;
  const d = home.data;
  if (!d) return <Loading rows={8} />;

  const noche = edicion === "noche";
  const datos: DatosTitular = {
    fecha: d.fecha, ahora, foco: d.foco, agenda: d.agenda, gym: d.gym, estudios: d.estudios, tareas: d.tareas,
    habitos_hoy: d.estado_general?.habitos_hoy ?? null, manana: manana.data?.calendario?.eventos ?? null,
  };
  const titular = noche ? titularNoche(datos) : titularManana(datos);
  const preocupa = d.preocupa.alertas + d.tareas.atrasadas;
  const pctGym = d.gym.planificadas ? Math.min(100, Math.round((100 * d.gym.sesiones) / d.gym.planificadas)) : 0;
  const hoy = aDate(d.fecha);
  const ver = (href: string) => visible(inst, href);
  const euros = d.finanzas ? Number(d.finanzas.ahorro).toLocaleString("es-ES", { maximumFractionDigits: 0 }) : null;

  const breves: (Breve | null)[] = [
    ver("/entrenamiento/") ? { href: "/entrenamiento/", n: d.gym.sesiones, sub: `/${d.gym.planificadas}`, label: "entrenos esta semana" } : null,
    noche
      ? (d.estado_general && d.estado_general.habitos_hoy[1] > 0 ? { href: "/", n: d.estado_general.habitos_hoy[0], sub: `/${d.estado_general.habitos_hoy[1]}`, label: "hábitos de hoy" } : null)
      : (ver("/finanzas/") && euros ? { href: "/finanzas/", n: euros, sub: " €", label: "ahorro del mes" } : null),
    noche
      ? (ver("/tareas/") ? { href: "/tareas/", n: d.tareas.pendientes, label: d.tareas.pendientes === 1 ? "tarea pendiente" : "tareas pendientes" } : null)
      : (ver("/educacion/") ? { href: "/educacion/", n: d.estudios.entregas_semana, label: d.estudios.entregas_semana === 1 ? "entrega esta semana" : "entregas esta semana" } : null),
    noche
      ? (ver("/educacion/") ? { href: "/educacion/", n: d.estudios.entregas_semana, label: d.estudios.entregas_semana === 1 ? "entrega esta semana" : "entregas esta semana" } : null)
      : (ver("/carrera/") ? { href: "/carrera/", n: d.carrera.ofertas_nuevas, label: d.carrera.ofertas_nuevas === 1 ? "oferta nueva" : "ofertas nuevas" } : null),
  ];
  const brevesOk = breves.filter((b): b is Breve => b !== null);

  const filaAgenda = (a: AgendaItem): Fila => ({
    hora: a.hora ?? <span className="font-portada-sans text-[10px] leading-tight font-bold tracking-wide text-(--p-ink-3) uppercase">{a.tipo === "estudio" ? "Estudio" : "Todo el día"}</span>,
    titulo: a.titulo, detalle: a.fin ? `${a.hora} – ${a.fin}` : undefined,
    fuente: { texto: a.tipo === "estudio" ? "Uni" : "Agenda" },
  });
  const diaMan = aDate(sumarDias(d.fecha, 1)).toLocaleDateString("es-ES", { weekday: "long", day: "numeric" });
  const tomorrow = citasManana(datos);

  const hoyFilas: Fila[] = [
    ...(noche && entrenoHoy(datos) ? [{ hora: "", hecha: true, titulo: "Entrenamiento", detalle: "Sesión de hoy registrada", fuente: { texto: "Gym" } }] : []),
    ...d.agenda.map((a) => ({ ...filaAgenda(a), hecha: noche && terminada(a, ahora), apagada: !noche && terminada(a, ahora) })),
  ];

  const programacionHoy = ver("/agenda/") ? (
    <Seccion titulo={noche ? "Hoy, en resumen" : "Programación del día"} enlace={{ href: "/agenda/", texto: "Agenda" }}>
      {d.agenda_error && <p role="alert" className="py-3 text-sm text-(--p-red)">{d.agenda_error}</p>}
      {hoyFilas.length === 0 && !d.agenda_error && <Quieto>Nada en la agenda de hoy.</Quieto>}
      <Programacion filas={hoyFilas} />
    </Seccion>
  ) : null;

  const programacionManana = noche && ver("/agenda/") ? (
    <Seccion titulo={`Mañana, ${diaMan}`} enlace={{ href: "/agenda/", texto: "Agenda" }}>
      {manana.data == null && !manana.error && <Quieto>Mirando la agenda de mañana…</Quieto>}
      {manana.error && <Quieto>No se ha podido leer la agenda de mañana.</Quieto>}
      {manana.data && tomorrow.length === 0 && <Quieto>Nada en la agenda de mañana.</Quieto>}
      <Programacion filas={tomorrow.map((e) => ({ hora: e.inicio ?? "—", titulo: e.titulo, detalle: e.fin ? `hasta ${e.fin}` : undefined, fuente: { texto: "Agenda" } }))} />
    </Seccion>
  ) : null;

  const indice = [
    ver("/entrenamiento/") && { href: "/entrenamiento/", t: "Entrenamiento", v: `${d.gym.sesiones}/${d.gym.planificadas}` },
    ver("/educacion/") && { href: "/educacion/", t: "Estudios", v: `${d.estudios.entregas_semana} ${d.estudios.entregas_semana === 1 ? "entrega" : "entregas"}` },
    ver("/finanzas/") && { href: "/finanzas/", t: "Finanzas", v: euros ? `${euros} €` : "sin cuentas" },
    ver("/carrera/") && { href: "/carrera/", t: "Carrera", v: `${d.carrera.candidaturas} en seguimiento` },
    ver("/objetivos/") && { href: "/objetivos/", t: "Objetivos", v: d.objetivos ? `${d.objetivos.length} ${d.objetivos.length === 1 ? "activo" : "activos"}` : "ninguno" },
  ].filter(Boolean) as { href: string; t: string; v: string }[];

  return (
    <div className="portada @container font-portada-sans -mx-4 -mt-4 min-h-[calc(100dvh-8rem)] bg-(--p-paper) px-5 pt-2 pb-8 text-(--p-ink) md:mx-0 md:mt-0 md:rounded-[3px] md:border md:border-(--p-rule-soft) md:px-8 @3xl:px-10">
      <style>{PORTADA_CSS}</style>
      <Cabecera
        fecha={hoy} nombre={d.nombre} titulo={asistente()} edicion={edicion} hora={hhmm(ahora)}
        numero={diaDelAnio(hoy)} onEdicion={setForzada}
      />

      <div className="@3xl:grid @3xl:grid-cols-[minmax(0,1fr)_17.5rem] @3xl:gap-0">
        <div className="min-w-0 pt-3.5 @3xl:border-r @3xl:border-(--p-rule) @3xl:pr-8 @3xl:pt-5">
          <TitularVista kicker={titular.kicker} trozos={titular.trozos} />
          <p className="font-portada max-w-[46rem] text-[16.5px] leading-[1.42] text-(--p-ink-2) italic @3xl:text-[19px] @3xl:leading-[1.45]">{titular.dek}</p>
          <div className="mt-2 text-xs leading-snug text-(--p-ink-3)">
            {d.saludo}, <b className="text-(--p-ink)">{d.nombre}</b>. Por <b className="text-(--p-ink)">{asistente()}</b> · actualizado a las {hhmm(ahora)}
          </div>
          <div className={`mt-1 text-xs font-semibold ${preocupa === 0 ? "text-(--p-ink-3)" : "text-(--p-red)"}`}>
            {preocupa === 0 ? "Nada urgente por ahora." : [d.tareas.atrasadas ? `${d.tareas.atrasadas} ${d.tareas.atrasadas === 1 ? "tarea atrasada" : "tareas atrasadas"}` : "", d.preocupa.alertas ? `${d.preocupa.alertas} ${d.preocupa.alertas === 1 ? "alerta abierta" : "alertas abiertas"}` : ""].filter(Boolean).join(" · ")}
          </div>

          {/* Lo que falta por configurar va después del titular: la portada se lee primero */}
          <div className="mt-3 empty:hidden"><PorConfigurar /></div>

          <div className="@3xl:hidden">
            <Breves items={brevesOk} />
            {visible(inst, "/bandeja/") && <Cartas porDecidir={cuenta.data?.por_decidir ?? 0} sinLeer={cuenta.data?.unread ?? 0} />}
          </div>

          <div className="mt-3 flex flex-col @3xl:mt-5 @3xl:border-t @3xl:border-(--p-rule) @5xl:grid @5xl:grid-cols-2">
            <div className="order-1 min-w-0 @3xl:order-2 @3xl:pt-3.5 @5xl:border-l @5xl:border-(--p-rule-soft) @5xl:pl-6">
              {programacionHoy}
              {programacionManana && <div className="mt-2">{programacionManana}</div>}
            </div>
            <div className="order-2 mt-2 min-w-0 space-y-4 @3xl:order-1 @3xl:mt-4 @3xl:pt-3.5 @5xl:mt-0 @5xl:pr-6">
              <Seccion titulo="Foco del día">
                {d.foco.length === 0 ? <Quieto>Nada planificado para hoy.</Quieto> : (
                  <ul className="py-1.5">{d.foco.map((f, i) => (
                    <li key={f} className="grid grid-cols-[22px_1fr] gap-1 py-1.5 text-[14.5px] leading-snug">
                      <i className="font-portada text-[15px] font-extrabold text-(--p-red)">{i + 1}</i><span className="line-clamp-2" title={f}>{f}</span>
                    </li>
                  ))}</ul>
                )}
              </Seccion>
              <Seccion titulo={d.checkin.sugerido === "noche" || noche ? "¿Cómo ha ido el día?" : "¿Cómo amaneces?"}>
                <div className="pt-3"><CheckInCard data={d.checkin} onChange={reload} portada /></div>
              </Seccion>
            </div>
          </div>
        </div>

        <aside className="hidden pt-5 @3xl:flex @3xl:flex-col @3xl:pl-7">
          <Seccion titulo="Breves"><Breves items={brevesOk} lateral /></Seccion>
          {visible(inst, "/bandeja/") && <Cartas porDecidir={cuenta.data?.por_decidir ?? 0} sinLeer={cuenta.data?.unread ?? 0} />}
          <button
            type="button" onClick={() => window.dispatchEvent(new Event("cc:open-dock"))}
            className="mt-auto flex h-12 w-full items-center rounded-full border-[1.5px] border-(--p-ink) px-4 text-left text-sm text-(--p-ink-3) hover:bg-(--p-paper-2)"
          >
            Escribe a {asistente()}…
          </button>
        </aside>
      </div>

      <div className="mt-6 grid gap-x-8 gap-y-2 border-t-[3px] border-(--p-rule) pt-3 [border-top-style:double] @3xl:grid-cols-2 @6xl:grid-cols-3">
        {ver("/entrenamiento/") && (
          <Seccion titulo="Entrenamiento" plegable resumen={`${d.gym.sesiones} de ${d.gym.planificadas} sesiones`} enlace={{ href: "/entrenamiento/", texto: "Ver detalles" }}>
            <div className="py-3">
              <div className="text-sm"><b className="font-portada text-xl tabular-nums">{d.gym.sesiones} / {d.gym.planificadas}</b> sesiones</div>
              <div className="mt-2 h-1.5 bg-(--p-paper-3)" role="progressbar" aria-valuenow={pctGym} aria-valuemin={0} aria-valuemax={100} aria-label="Sesiones de la semana"><div className="h-full bg-(--p-ink)" style={{ width: `${pctGym}%` }} /></div>
              <div className="my-3 flex flex-wrap gap-x-6 gap-y-1 text-sm">
                <div><div className="text-xs text-(--p-ink-3)">Volumen, frente a la semana pasada</div><b className="font-portada text-lg tabular-nums">{d.gym.volumen_pct == null ? "—" : signed(d.gym.volumen_pct)}</b></div>
                <div><div className="text-xs text-(--p-ink-3)">Series</div><b className="font-portada text-lg tabular-nums">{d.gym.series_pct == null ? "—" : signed(d.gym.series_pct)}</b></div>
              </div>
              <Bars data={d.gym.por_dia} x="dia" y="volumen" unit=" kg" height={120} label="Volumen por día de esta semana" />
            </div>
          </Seccion>
        )}

        <Seccion titulo="Estado general" plegable resumen={d.estado_general ? `Ánimo ${d.estado_general.animo ?? "—"} · Sueño ${d.estado_general.sueno ?? "—"} h` : "Sin check-ins"}>
          {!d.estado_general ? <Quieto>Haz tu primer check-in y aquí verás cómo van tu ánimo, tu energía y tu sueño.</Quieto> : (
            <div className="space-y-3 py-3 text-sm">
              <p className="text-xs text-(--p-ink-3)">Últimos {d.estado_general.dias} días · {d.estado_general.checkins} check-ins</p>
              <div className="grid grid-cols-3 gap-3">
                {([["Ánimo", d.estado_general.animo, "/5"], ["Energía", d.estado_general.energia, "/5"], ["Sueño", d.estado_general.sueno, " h"]] as const).map(([k, v, u]) => (
                  <div key={k}><div className="text-xs text-(--p-ink-3)">{k}</div><b className="font-portada text-2xl tabular-nums">{v == null ? "—" : `${v.toLocaleString("es-ES")}${u}`}</b></div>
                ))}
              </div>
              {d.estado_general.habitos_hoy[1] > 0 && <p className="text-xs text-(--p-ink-3)">Hábitos de hoy: {d.estado_general.habitos_hoy[0]} de {d.estado_general.habitos_hoy[1]}</p>}
            </div>
          )}
        </Seccion>

        <Seccion titulo={`Opinión de ${asistente()}`} plegable resumen={d.insights.length ? `${d.insights.length} ${d.insights.length === 1 ? "nota" : "notas"}` : undefined}>
          {d.insights.length === 0 && <Quieto>Nada destacable ahora mismo.</Quieto>}
          <div className="space-y-2.5 py-3">
            {d.insights.map((i) => (
              <Link key={i.titulo} href={i.url} className={`block border-l-2 py-0.5 pl-3 hover:bg-(--p-paper-2) ${INSIGHT[i.tipo]}`}>
                <div className="font-portada text-[15px] leading-tight font-bold">{i.titulo}</div>
                <p className="mt-1 text-[13px] leading-snug text-(--p-ink-2)">{i.texto}</p>
                <p className="mt-1 text-[11px] text-(--p-ink-3)">Fuente: {i.fuente}</p>
              </Link>
            ))}
          </div>
        </Seccion>

        {ver("/objetivos/") && (
          <Seccion titulo="Objetivos activos" plegable resumen={d.objetivos ? `${d.objetivos.length} ${d.objetivos.length === 1 ? "activo" : "activos"}` : undefined} enlace={{ href: "/objetivos/", texto: "Ver todos" }}>
            {!d.objetivos && <Quieto>Crea tu primer objetivo para verlo aquí.</Quieto>}
            <ul className="space-y-3 py-3 text-sm">
              {d.objetivos?.map((g) => (
                <li key={g.id}>
                  <div className="flex justify-between gap-2"><span className="truncate">{g.titulo}</span><span className="text-xs text-(--p-ink-3) tabular-nums">{g.progreso == null ? "Sin hitos" : `${g.progreso} %`}</span></div>
                  {g.progreso != null && <div className="mt-1 h-1.5 bg-(--p-paper-3)"><div className="h-full bg-(--p-ink)" style={{ width: `${g.progreso}%` }} /></div>}
                </li>
              ))}
            </ul>
          </Seccion>
        )}
      </div>

      {indice.length > 0 && (
        <nav aria-label="En este número" className="mt-6 flex flex-wrap items-center gap-x-5 gap-y-1 border-t-[3px] border-(--p-rule) pt-1 text-[12.5px] text-(--p-ink-2) [border-top-style:double]">
          <b className="py-2 text-[11px] font-extrabold tracking-[0.14em] text-(--p-ink) uppercase">En este número</b>
          {indice.map((i) => (
            <Link key={i.href} href={i.href} className="inline-flex min-h-11 items-center hover:underline">{i.t}{i.v && <i className="font-portada ml-1.5 text-[13px] font-semibold text-(--p-red)">{i.v}</i>}</Link>
          ))}
        </nav>
      )}
    </div>
  );
}
