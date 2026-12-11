"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { Suspense } from "react";
import { ArrowLeft } from "lucide-react";
import { AreaHeader, Pestanas } from "@/components/cc/pagina";
import { Loading } from "@/components/cc/states";
import { CoachTab } from "@/components/gym/coach";
import { HistoryTab, WorkoutDetail } from "@/components/gym/history";
import { OverviewTab } from "@/components/gym/overview";
import { ExerciseDetail, ProgressTab } from "@/components/gym/progress";
import { RecoveryTab } from "@/components/gym/recovery";
import { RoutinesTab } from "@/components/gym/routines";
import { TrainingTab } from "@/components/gym/training";
import type { ExIndex } from "@/components/gym/common";
import { useApi } from "@/lib/hooks";

import { RegisterTab } from "@/components/gym/register";
import { asistente } from "@/lib/asistente";

const TABS = [
  ["overview", "Resumen"], ["registrar", "Registrar"], ["training", "Entreno de hoy"], ["progress", "Progreso"], ["recovery", "Recuperación"],
  ["history", "Historial"], ["routines", "Rutinas"], ["coach", "Coach"],
] as const;
type Tab = (typeof TABS)[number][0];

function GymInner() {
  const params = useSearchParams();
  const router = useRouter();
  const w = params.get("w");
  const e = params.get("e");
  // Compatibilidad: ?w= y ?e= sin pestaña abren Historial y Progreso
  const tab = (params.get("tab") as Tab | null) ?? (w ? "history" : e ? "progress" : "overview");
  const exercises = useApi<ExIndex[]>(e ? "/gym/exercises" : null);
  const home = useApi<{ gym: { sesiones: number; planificadas: number } }>("/home", 120000);
  const g = home.data?.gym;
  const detalle = (tab === "history" && w) || (tab === "progress" && e);
  const title = tab === "history" && w ? `Sesión ${w.slice(0, 10)}` : tab === "progress" && e ? exercises.data?.find((x) => x.id === e)?.nombre ?? "Ejercicio" : "Entrenamiento";
  return (
    <>
      <AreaHeader
        href="/entrenamiento/"
        title={title}
        summary={detalle ? undefined : `Entrenas con Hevy como siempre; ${asistente()} planifica, analiza y te propone. Los entrenos salen de Areas/Gym.md.`}
        cifra={!detalle && g?.planificadas ? { valor: `${g.sesiones} / ${g.planificadas}`, etiqueta: "sesiones" } : null}
        actions={detalle && <button onClick={() => router.back()} className="inline-flex min-h-11 items-center gap-1 rounded-full px-3 text-sm text-muted-foreground hover:bg-muted hover:text-foreground active:bg-muted"><ArrowLeft className="size-4" /> Volver</button>}
      />
      <Pestanas label="Secciones del gym" actual={tab} items={TABS.map(([k, l]) => ({ key: k, label: l, href: `/entrenamiento/?tab=${k}` }))} />
      <div>
        {tab === "overview" && <OverviewTab />}
        {tab === "registrar" && <RegisterTab />}
        {tab === "training" && <TrainingTab />}
        {tab === "progress" && (e ? <ExerciseDetail key={e} id={e} /> : <ProgressTab />)}
        {tab === "recovery" && <RecoveryTab />}
        {tab === "history" && (w ? <WorkoutDetail key={w} id={w} /> : <HistoryTab />)}
        {tab === "routines" && <RoutinesTab />}
        {tab === "coach" && <CoachTab />}
      </div>
    </>
  );
}

export default function GymPage() {
  return (
    <Suspense fallback={<Loading rows={6} />}>
      <GymInner />
    </Suspense>
  );
}
