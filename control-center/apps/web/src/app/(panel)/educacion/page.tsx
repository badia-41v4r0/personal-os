"use client";

import Link from "next/link";
import { useSearchParams } from "next/navigation";
import { Suspense } from "react";
import { FolderOpen } from "lucide-react";
import { AreaHeader, Cuenta, Pestanas } from "@/components/cc/pagina";
import { ErrorState, Loading } from "@/components/cc/states";
import { ArchivosTab } from "@/components/edu/archivos";
import { AsignaturasTab } from "@/components/edu/asignaturas";
import type { Overview } from "@/components/edu/common";
import { CrucesTab } from "@/components/edu/cruces";
import { HoyTab } from "@/components/edu/hoy";
import { PlanTab } from "@/components/edu/plan";
import { RepasoTab } from "@/components/edu/repaso";
import { useApi } from "@/lib/hooks";

const TABS = [["hoy", "Hoy"], ["asignaturas", "Asignaturas"], ["plan", "Plan"], ["repaso", "Repaso"], ["cruces", "Cruces"], ["archivos", "Archivos"]] as const;
type Tab = (typeof TABS)[number][0];

function EducacionInner() {
  const params = useSearchParams();
  const tab = (TABS.find(([k]) => k === params.get("tab"))?.[0] ?? "hoy") as Tab;
  const o = useApi<Overview>("/education/overview");
  return (
    <>
      <AreaHeader
        href="/educacion/"
        title="Educación"
        summary="Tu plan, tus entregas y lo que te prepara el tutor. Marcar aquí cuenta igual que en el Panel de Obsidian."
        actions={<Link href="/educacion/?tab=archivos" className="inline-flex min-h-11 items-center gap-1.5 rounded-full bg-fill px-4 text-sm hover:bg-line-2/50 active:bg-line-2/50"><FolderOpen className="size-4" />Ver archivos</Link>}
      />
      <Pestanas label="Secciones de Educación" actual={tab} items={TABS.map(([k, l]) => ({
        key: k, label: l, href: `/educacion/?tab=${k}`,
        badge: k === "repaso" && o.data && o.data.asignaturas.some((a) => a.tarjetas_hoy > 0) ? <Cuenta n={o.data.asignaturas.reduce((s, a) => s + a.tarjetas_hoy, 0)} />
          : k === "hoy" && o.data && o.data.canvas_nuevos > 0 ? <span aria-label="Cambios en Canvas" className="size-2 rounded-full bg-warn" /> : undefined,
      }))} />
      {tab === "archivos" ? <ArchivosTab ruta={params.get("ruta") ?? ""} /> : (
        <>
          {o.error && <ErrorState message={o.error} />}
          {o.loading && !o.data && <Loading rows={6} />}
          {o.data && tab === "hoy" && <HoyTab o={o.data} reloadOverview={o.reload} />}
          {o.data && tab === "asignaturas" && <AsignaturasTab asignaturas={o.data.asignaturas} />}
          {o.data && tab === "plan" && <PlanTab hoy={o.data.hoy} />}
          {tab === "repaso" && <RepasoTab />}
          {tab === "cruces" && <CrucesTab />}
        </>
      )}
    </>
  );
}

export default function EducacionPage() {
  return <Suspense fallback={<Loading rows={6} />}><EducacionInner /></Suspense>;
}
