"use client";

// Piezas de la portada de Inicio («el periódico»): papel, tinta y un único rojo. Solo se usa aquí. Los colores son
// variables --p-* definidas en .portada (claro: papel; oscuro: el mismo periódico de noche) y la composición responde
// al ancho de la propia página (container queries), no al de la pantalla, para que cuadre con el chat acoplado.

import Link from "next/link";
import { useState, type ReactNode } from "react";
import { ArrowRight, ChevronDown, Check } from "lucide-react";
import type { Edicion, Trozo } from "./titular";

export const PORTADA_CSS = `
.portada{--p-paper:#F4EEE1;--p-paper-2:#EAE2CF;--p-paper-3:#E2D8C2;--p-ink:#1B1915;--p-ink-2:#47423A;--p-ink-3:#655E53;
  --p-rule:#1B1915;--p-rule-soft:#CDC2AA;--p-red:#AE2418;--p-red-soft:#F2DDD3;--p-green:#3F6151;--p-on-red:#fff;color-scheme:light}
@media (prefers-color-scheme: dark){.portada{--p-paper:#1B1915;--p-paper-2:#25221D;--p-paper-3:#2F2B25;--p-ink:#F1EBDD;--p-ink-2:#CFC6B5;--p-ink-3:#A39A89;
  --p-rule:#8E8573;--p-rule-soft:#3A352D;--p-red:#E7806E;--p-red-soft:#3A221D;--p-green:#8FBA9F;--p-on-red:#1B1915;color-scheme:dark}}
.portada *{font-variant-numeric:lining-nums}
`;

const H_SEC = "font-portada-sans text-[13px] font-extrabold tracking-[0.12em] uppercase";
const ENLACE = "inline-flex min-h-11 items-center gap-0.5 text-xs font-semibold text-(--p-red) hover:underline";

/** Cabecera de sección: título en versalitas y, a la derecha, un enlace al área. */
export function Seccion({ titulo, enlace, children, plegable, resumen }: {
  titulo: ReactNode; enlace?: { href: string; texto: string }; children: ReactNode; plegable?: boolean; resumen?: ReactNode;
}) {
  const [abierta, setAbierta] = useState(!plegable);
  return (
    <section className="min-w-0">
      <div className="flex items-center justify-between gap-2">
        {plegable ? (
          <button type="button" aria-expanded={abierta} onClick={() => setAbierta((o) => !o)} className={`${H_SEC} flex min-h-11 min-w-0 flex-1 items-center gap-2 text-left @3xl:pointer-events-none @3xl:min-h-8`}>
            <span>{titulo}</span>
            {resumen && !abierta && <span className="ml-auto truncate font-normal tracking-normal text-(--p-ink-3) normal-case @3xl:hidden">{resumen}</span>}
            <ChevronDown className={`size-4 shrink-0 text-(--p-ink-3) transition-transform @3xl:hidden ${abierta ? "rotate-180" : ""} ${resumen && !abierta ? "" : "ml-auto"}`} />
          </button>
        ) : <h2 className={`${H_SEC} flex min-h-11 items-center @3xl:min-h-8`}>{titulo}</h2>}
        {enlace && <Link href={enlace.href} className={ENLACE}>{enlace.texto}<ArrowRight className="size-3" /></Link>}
      </div>
      <div className="border-t border-(--p-rule)" />
      <div className={plegable && !abierta ? "hidden @3xl:block" : ""}>{children}</div>
    </section>
  );
}

/** Cabecera del periódico: fecha, cabecera, edición y el cambio de edición. */
export function Cabecera({ fecha, nombre, titulo, edicion, hora, numero, onEdicion }: {
  fecha: Date; nombre: string; titulo: string; edicion: Edicion; hora: string; numero: number; onEdicion: (e: Edicion) => void;
}) {
  const dia = fecha.toLocaleDateString("es-ES", { weekday: "short" }).replace(".", "");
  const resto = fecha.toLocaleDateString("es-ES", { day: "numeric", month: "short" }).replace(".", "");
  const larga = fecha.toLocaleDateString("es-ES", { weekday: "long", day: "numeric", month: "long", year: "numeric" });
  const otra: Edicion = edicion === "manana" ? "noche" : "manana";
  return (
    <header>
      <div className="flex items-center justify-between @3xl:grid @3xl:grid-cols-[1fr_auto_1fr]">
        <div className="w-16 text-[11px] leading-tight font-semibold tracking-[0.06em] text-(--p-ink-2) uppercase @3xl:w-auto @3xl:text-xs @3xl:tracking-normal @3xl:normal-case">
          <span className="@3xl:hidden">{dia}.<br />{resto}.</span>
          <span className="hidden @3xl:inline">{larga[0].toUpperCase() + larga.slice(1)}</span>
        </div>
        <h1 className="font-portada py-2 text-center text-[34px] leading-none font-black tracking-tight italic @3xl:py-3 @3xl:text-[clamp(40px,5.2cqw,58px)]">{titulo}</h1>
        <div className="flex w-16 justify-end @3xl:w-auto">
          <Link href="/ajustes/" aria-label={`${nombre}: tus ajustes`} className="font-portada grid size-9 place-items-center rounded-full bg-(--p-ink) text-[13px] font-bold text-(--p-paper)">{nombre.slice(0, 1).toUpperCase() || "·"}</Link>
        </div>
      </div>
      <div className="border-t-[3px] border-(--p-rule) [border-top-style:double]" />
      <div className="flex items-center justify-between gap-3 border-b border-(--p-rule) text-[10.5px] tracking-[0.06em] text-(--p-ink-3)">
        <span className="py-2">Edición de la {edicion === "manana" ? "mañana" : "noche"} · {hora}</span>
        <span className="hidden py-2 @sm:inline">Nº {numero}</span>
        <button type="button" onClick={() => onEdicion(otra)} className="-my-1 min-h-11 px-1 py-2 font-semibold text-(--p-ink-2) underline underline-offset-4 hover:text-(--p-ink)">
          Ver la de la {otra === "manana" ? "mañana" : "noche"}
        </button>
      </div>
    </header>
  );
}

/** El titular: texto a dos tintas (lo destacado va en rojo cursiva). */
export function TitularVista({ kicker, trozos }: { kicker: string; trozos: Trozo[] }) {
  return (
    <>
      <div className="font-portada-sans text-[11px] font-bold tracking-[0.16em] text-(--p-red) uppercase">{kicker}</div>
      <p role="heading" aria-level={2} className="font-portada mt-2 mb-2.5 text-[clamp(30px,5.2cqw,58px)] leading-[1.06] font-extrabold tracking-[-0.012em] text-balance">
        {trozos.map((t, i) => t.em ? <em key={i} className="font-bold text-(--p-red)">{t.t}</em> : <span key={i}>{t.t}</span>)}
      </p>
    </>
  );
}

export type Breve = { href: string; n: ReactNode; sub?: string; label: string };

/** Los «breves»: cuatro cifras, cada una abre su área. Tira de cuatro en el móvil; lista a un lado en el escritorio. */
export function Breves({ items, lateral }: { items: Breve[]; lateral?: boolean }) {
  if (items.length === 0) return null;
  if (lateral) {
    return (
      <div>
        {items.map((b) => (
          <Link key={b.label} href={b.href} className="grid min-h-14 grid-cols-[84px_1fr] items-baseline gap-3 border-b border-(--p-rule-soft) py-2.5 hover:bg-(--p-paper-2)">
            <span className="font-portada text-[28px] leading-none font-extrabold">{b.n}{b.sub && <small className="text-base font-semibold text-(--p-ink-3)">{b.sub}</small>}</span>
            <span className="text-[12.5px] leading-snug text-(--p-ink-2)">{b.label}</span>
          </Link>
        ))}
      </div>
    );
  }
  return (
    <div className="mt-3.5 grid border-y border-(--p-rule)" style={{ gridTemplateColumns: `repeat(${items.length}, minmax(0, 1fr))` }}>
      {items.map((b, i) => (
        <Link key={b.label} href={b.href} className={`min-h-16 py-2.5 pr-2 pl-2 ${i === 0 ? "pl-0" : "border-l border-(--p-rule-soft)"}`}>
          <div className="font-portada text-2xl leading-none font-extrabold">{b.n}{b.sub && <small className="text-sm font-semibold text-(--p-ink-3)">{b.sub}</small>}</div>
          <div className="mt-1.5 text-[11px] leading-tight text-(--p-ink-2)">{b.label}</div>
        </Link>
      ))}
    </div>
  );
}

/** «N cartas esperan tu firma»: lo que espera una decisión en la Bandeja. */
export function Cartas({ porDecidir, sinLeer }: { porDecidir: number; sinLeer: number }) {
  if (porDecidir <= 0) return null;
  return (
    <Link href="/bandeja/" className="mt-3.5 flex items-center gap-3 border-[1.5px] border-(--p-red) bg-(--p-red-soft) py-2.5 pr-2.5 pl-3.5">
      <span className="min-w-0 flex-1">
        <b className="font-portada block text-[17px] leading-tight font-bold">{porDecidir} {porDecidir === 1 ? "carta espera" : "cartas esperan"} tu firma</b>
        <span className="text-xs text-(--p-ink-2)">{sinLeer > 0 ? `${sinLeer} ${sinLeer === 1 ? "aviso sin leer" : "avisos sin leer"}` : "Decídelo en la Bandeja"}</span>
      </span>
      <span className="inline-flex h-11 items-center gap-1.5 rounded-[3px] bg-(--p-red) px-3 text-sm font-bold text-(--p-on-red)">Leer<ArrowRight className="size-4" /></span>
    </Link>
  );
}

export type Fila = { hora: ReactNode; titulo: string; detalle?: string; fuente?: { texto: string; rojo?: boolean }; hecha?: boolean; apagada?: boolean };

/** Lista tipo programación: hora en serif, título y detalle, y la fuente en una etiqueta. */
export function Programacion({ filas }: { filas: Fila[] }) {
  return (
    <ul>
      {filas.map((f, i) => (
        <li key={`${f.titulo}-${i}`} className={`grid min-h-[52px] grid-cols-[52px_1fr_auto] items-center gap-2.5 border-t border-(--p-rule-soft) py-2 first:border-t-0 ${f.apagada ? "opacity-55" : ""}`}>
          <span className="font-portada text-base leading-none font-bold">{f.hecha ? <Check className="size-[18px]" aria-label="Hecho" /> : f.hora}</span>
          <span className="min-w-0">
            <b className="block text-[14.5px] leading-tight font-semibold" title={f.titulo}>{f.titulo}</b>
            {f.detalle && <span className="text-xs leading-snug text-(--p-ink-3)">{f.detalle}</span>}
          </span>
          {f.fuente && <span className={`rounded-[2px] border px-1.5 py-1 text-[9.5px] leading-none font-bold tracking-[0.12em] uppercase ${f.fuente.rojo ? "border-(--p-red)/50 text-(--p-red)" : "border-(--p-rule-soft) text-(--p-ink-3)"}`}>{f.fuente.texto}</span>}
        </li>
      ))}
    </ul>
  );
}

export function Quieto({ children }: { children: ReactNode }) {
  return <p className="py-3 font-portada text-[15px] text-(--p-ink-3) italic">{children}</p>;
}
