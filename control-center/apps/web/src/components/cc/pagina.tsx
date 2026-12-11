"use client";

// Piezas comunes de las páginas de cada área (diseño Calma): cabecera con icono, cifra clave, secciones y pestañas.
// Las páginas siguen siendo suyas: esto solo ordena la cabecera, los grupos y el espaciado.

import Link from "next/link";
import { usePathname } from "next/navigation";
import { createElement } from "react";
import type { LucideIcon } from "lucide-react";
import { cn } from "cn";
import { NAV, tituloDe } from "./nav";

/** Icono del apartado según su ruta en el menú. */
function iconoDe(href: string): LucideIcon | undefined {
  return NAV.find((i) => i.href === href)?.icon;
}

/**
 * Cabecera de un área: icono en baldosa salvia, título, resumen de una línea, cifra clave (opcional) y acciones.
 * En el móvil el título ya lo dice la barra superior, así que ahí solo se ve el resumen junto al icono.
 */
export function AreaHeader({ href, title, summary, cifra, actions, icon }: {
  href?: string; title: string; summary?: React.ReactNode; cifra?: { valor: string; etiqueta?: string } | null;
  actions?: React.ReactNode; icon?: LucideIcon;
}) {
  const path = usePathname();
  const Icon: LucideIcon | undefined = icon ?? (href ? iconoDe(href) : undefined);
  const repetido = tituloDe(path) === title;
  return (
    <header className="mb-4 lg:mb-6">
      <div className="flex items-center gap-3">
        {Icon && <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-acc-soft text-acc-ink" aria-hidden>{createElement(Icon, { className: "size-5", strokeWidth: 1.7 })}</span>}
        <div className="min-w-0 flex-1">
          <h1 className={cn("text-xl font-semibold tracking-tight lg:text-2xl", repetido && "sr-only lg:not-sr-only")}>{title}</h1>
          {summary && <div className="text-sm text-muted-foreground">{summary}</div>}
        </div>
        {cifra && (
          <div className="shrink-0 text-right">
            <div className="text-lg leading-tight font-semibold tabular-nums">{cifra.valor}</div>
            {cifra.etiqueta && <div className="text-xs text-muted-foreground">{cifra.etiqueta}</div>}
          </div>
        )}
        {actions && <div className="hidden shrink-0 items-center gap-2 sm:flex">{actions}</div>}
      </div>
      {actions && <div className="mt-3 flex flex-wrap items-center gap-2 sm:hidden">{actions}</div>}
    </header>
  );
}

/** Grupo de una página: título en versalitas, algo a la derecha (enlace, cifra) y el contenido debajo. */
export function Seccion({ titulo, aside, children, className }: { titulo?: string; aside?: React.ReactNode; children: React.ReactNode; className?: string }) {
  return (
    <section aria-label={titulo} className={cn("space-y-2.5", className)}>
      {(titulo || aside) && (
        <div className="flex min-h-6 items-center justify-between gap-3 px-1">
          {titulo ? <h2 className="text-xs font-semibold tracking-[0.09em] text-muted-foreground uppercase">{titulo}</h2> : <span />}
          {aside && <div className="text-xs text-muted-foreground">{aside}</div>}
        </div>
      )}
      {children}
    </section>
  );
}

export type Pestana = { key: string; label: string; href?: string; badge?: React.ReactNode };

/**
 * Pestañas de una página: píldoras sobre fondo suave, con desplazamiento lateral en el móvil.
 * Con `href` son enlaces; sin él, botones que llaman a `onSelect`.
 */
export function Pestanas({ label, items, actual, onSelect, className }: { label: string; items: Pestana[]; actual: string; onSelect?: (k: string) => void; className?: string }) {
  return (
    <nav aria-label={label} className={cn("-mx-4 mb-4 overflow-x-auto px-4 [scrollbar-width:none] lg:mx-0 lg:px-0 [&::-webkit-scrollbar]:hidden", className)}>
      <div className="inline-flex min-w-full gap-1 rounded-full bg-fill p-1 lg:min-w-0">
        {items.map((t) => {
          const on = t.key === actual;
          const cls = cn(
            "inline-flex min-h-11 shrink-0 items-center justify-center gap-1.5 rounded-full px-4 text-sm whitespace-nowrap transition-colors",
            on ? "bg-card font-medium text-foreground shadow-card" : "text-muted-foreground hover:text-foreground active:bg-card/60",
          );
          return t.href ? (
            <Link key={t.key} href={t.href} aria-current={on ? "page" : undefined} className={cls}>{t.label}{t.badge}</Link>
          ) : (
            <button key={t.key} type="button" aria-current={on ? "page" : undefined} onClick={() => onSelect?.(t.key)} className={cls}>{t.label}{t.badge}</button>
          );
        })}
      </div>
    </nav>
  );
}

/** Insignia numérica para una pestaña. */
export function Cuenta({ n }: { n: number }) {
  return <span className="rounded-full bg-acc px-1.5 text-[10px] leading-4 font-semibold text-white tabular-nums">{n}</span>;
}
