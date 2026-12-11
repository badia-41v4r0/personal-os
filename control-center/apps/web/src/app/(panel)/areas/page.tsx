"use client";

import Link from "next/link";
import { ChevronRight, LayoutGrid, LogOut, Search } from "lucide-react";
import { cn } from "cn";
import { AreaHeader, Seccion } from "@/components/cc/pagina";
import { useRouter } from "next/navigation";
import { AJUSTES_GROUPS, NAV_GROUPS, type NavItem } from "@/components/cc/nav";
import { usePanel } from "@/components/cc/shell";
import { StatusDot } from "@/components/cc/status";
import { Button } from "@/components/ui/button";
import { visible } from "@/lib/instancia";
import { useApi } from "@/lib/hooks";
import { post, setCsrf } from "@/lib/api";
import { asistente } from "@/lib/asistente";

type Resumen = {
  gym: { sesiones: number; planificadas: number };
  estudios: { entregas_semana: number };
  carrera: { ofertas_nuevas: number };
  tareas: { pendientes: number; atrasadas: number };
  objetivos: unknown[] | null;
};

/** Color de la baldosa de cada área (los mismos tonos suaves de Calma). */
const TONO: Record<string, string> = {
  "/educacion/": "bg-plum-soft text-plum", "/entrenamiento/": "bg-warn-soft text-warn", "/salud/": "bg-bad-soft text-bad",
  "/finanzas/": "bg-acc-soft text-acc-ink", "/carrera/": "bg-info-soft text-info", "/objetivos/": "bg-acc-soft text-acc-ink",
  "/estilo-de-vida/": "bg-acc-soft text-acc-ink", "/ocio/": "bg-plum-soft text-plum", "/compras/": "bg-warn-soft text-warn", "/proyectos/": "bg-info-soft text-info",
};

const plural = (n: number, uno: string, varios: string) => `${n} ${n === 1 ? uno : varios}`;

/** Índice de «Áreas»: los apartados activos con su dato clave, y debajo Tareas, Conocimiento y todos los ajustes. */
export default function Areas() {
  const { inst, me, live } = usePanel();
  const router = useRouter();
  const home = useApi<Resumen>("/home", 120000);
  const d = home.data;
  const dato: Record<string, string | undefined> = d ? {
    "/educacion/": d.estudios.entregas_semana ? plural(d.estudios.entregas_semana, "entrega", "entregas") : undefined,
    "/entrenamiento/": d.gym.planificadas ? `${d.gym.sesiones} / ${d.gym.planificadas}` : undefined,
    "/carrera/": d.carrera.ofertas_nuevas ? plural(d.carrera.ofertas_nuevas, "nueva", "nuevas") : undefined,
    "/tareas/": d.tareas.atrasadas ? plural(d.tareas.atrasadas, "atrasada", "atrasadas") : d.tareas.pendientes ? plural(d.tareas.pendientes, "pendiente", "pendientes") : undefined,
    "/objetivos/": d.objetivos ? plural(d.objetivos.length, "activo", "activos") : undefined,
  } : {};
  const ver = (i: NavItem) => i.href !== "/" && visible(inst, i.href);
  const areas = (NAV_GROUPS.find((g) => g.label === "Tus áreas")?.items ?? []).filter(ver);
  const resto = [
    ...(NAV_GROUPS.find((g) => g.label === "Hoy")?.items ?? []).filter((i) => i.href === "/tareas/"),
    ...(NAV_GROUPS.find((g) => g.label === "Conocimiento")?.items ?? []),
  ].filter(ver);
  const logout = async () => {
    try { await post("/auth/logout"); } finally { setCsrf(null); router.replace("/login/"); }
  };

  const buscar = () => window.dispatchEvent(new KeyboardEvent("keydown", { key: "k", ctrlKey: true, bubbles: true }));
  return (
    <div className="space-y-6">
      <AreaHeader icon={LayoutGrid} title="Áreas" summary="Cada apartado de tu vida, con su asistente." />
      <button type="button" onClick={buscar} className="flex min-h-12 w-full items-center gap-3 rounded-full bg-card px-4 text-left text-sm text-muted-foreground shadow-card ring-1 ring-foreground/[0.07] active:bg-muted">
        <Search className="size-4 shrink-0" /> Busca un área, una nota o un ajuste
      </button>
      <Seccion titulo="Pulso de tus áreas" aside={<Link href="/ajustes/modulos/" className="inline-flex min-h-11 items-center gap-1 font-medium text-acc-ink lg:min-h-0">Módulos · {areas.length}</Link>}>
        <div className="grid grid-cols-2 gap-2.5 md:grid-cols-3 md:gap-3 xl:grid-cols-4">
          {areas.map(({ href, label, icon: Icon }) => (
            <Link key={href} href={href} className="flex min-h-16 min-w-0 items-center gap-3 rounded-2xl bg-card px-3 py-2.5 shadow-card ring-1 ring-foreground/[0.07] transition-colors hover:bg-muted active:bg-muted">
              <span className={cn("grid size-10 shrink-0 place-items-center rounded-xl", TONO[href] ?? "bg-acc-soft text-acc-ink")}><Icon className="size-[18px]" strokeWidth={1.7} /></span>
              <span className="min-w-0">
                <span className="block truncate text-sm font-medium">{label}</span>
                <span className="block truncate text-xs text-muted-foreground">{dato[href] ?? "\u00a0"}</span>
              </span>
            </Link>
          ))}
        </div>
      </Seccion>

      <Seccion titulo="También">
        <Lista items={resto} dato={dato} />
      </Seccion>

      <Seccion titulo="Ajustes">
        <div className="space-y-4">
          {AJUSTES_GROUPS.map((g) => (
            <div key={g.label}>
              <div className="mb-1 px-1 text-xs text-muted-foreground">{g.label}</div>
              <Lista items={g.items.filter(ver)} dato={{}} />
            </div>
          ))}
        </div>
      </Seccion>

      <div className="flex items-center justify-between rounded-xl bg-card px-4 py-3 text-sm shadow-card ring-1 ring-foreground/[0.07] lg:hidden">
        <div className="min-w-0">
          <div className="truncate font-medium">{me.username}</div>
          <div className="flex items-center gap-2 text-xs text-muted-foreground">
            <StatusDot level={live === "ws" ? "ok" : live === "poll" ? "warn" : "unknown"} pulse />
            {live === "ws" ? "Tiempo real" : live === "poll" ? "Sondeo cada 5 s" : "Conectando…"} · {asistente()}
          </div>
        </div>
        <Button variant="outline" size="sm" onClick={logout}><LogOut /> Salir</Button>
      </div>
    </div>
  );
}

function Lista({ items, dato }: { items: NavItem[]; dato: Record<string, string | undefined> }) {
  if (items.length === 0) return null;
  return (
    <div className="divide-y divide-border overflow-hidden rounded-xl bg-card shadow-card ring-1 ring-foreground/[0.07]">
      {items.map(({ href, label, icon: Icon, hint }) => (
        <Link key={href} href={href} className="flex min-h-14 items-center gap-3 px-4 py-2 text-sm active:bg-muted">
          <Icon className="size-[18px] shrink-0 text-muted-foreground" />
          <span className="min-w-0 flex-1">
            <span className="block truncate">{label}</span>
            {hint && <span className="block truncate text-[11px] text-muted-foreground">{hint}</span>}
          </span>
          {dato[href] && <span className="shrink-0 text-xs text-muted-foreground">{dato[href]}</span>}
          <ChevronRight className="size-4 shrink-0 text-muted-foreground" />
        </Link>
      ))}
    </div>
  );
}
