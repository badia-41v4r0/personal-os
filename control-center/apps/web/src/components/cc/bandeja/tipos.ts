import type { LucideIcon } from "lucide-react";
import { Briefcase, CalendarDays, CircleDollarSign, Dumbbell, GraduationCap, Mail, Sparkles, Target } from "lucide-react";

// Tipos de lo que devuelve el backend (core/actions.py, core/notifications.py, approvals.py) y de las filas de la Bandeja.

export type Aviso = { id: number; ts: string; level: string; title: string; body: string; url: string; source?: string; read: boolean; pushed: number };
export type ActionItem = {
  id: string; capability: string; level: number; status: string; actor: string; reason: string; summary: string; payload: Record<string, unknown>;
  hash: string; tainted: boolean; result: unknown; error: string | null; created_at: string; expires_at: string | null; decided_by: string | null; reversible: boolean;
};
export type Cap = { name: string; title: string; level: number; reversible: boolean };
export type Prop = {
  nombre: string; huella: string; valida: boolean; error?: string; tipo?: string; descripcion?: string; modelo?: string; herramientas?: string[];
  sustituye?: boolean; destino?: string; archivos: Record<string, string>; impacto: string; solicitado_por: string;
};
export type Hist = { id: number; ref: string; action: string; impact: string; status: string; decided_by: string; decided_at: string; result: string };
export type Approvals = { pendientes: Prop[]; error: string | null; historial: Hist[]; archivo: { nombre: string; fecha: string; estado: string; path: string }[] };
export type Requests = { pendientes: { fecha: string; texto: string }[]; hechas: { fecha: string; texto: string; resuelta: string }[]; path: string | null };

export type Tab = "decidir" | "avisos" | "solicitudes";
export type Tono = "acc" | "warn" | "info" | "plum" | "bad" | "gris";

/** Fila de la lista: lo común a decisiones, avisos y solicitudes. */
export type Fila = {
  id: string;
  tono: Tono;
  icono: LucideIcon;
  titulo: string;
  sub: string;
  hora?: string;
  nuevo?: boolean;
  grupo: string;
  /** Ya decidida o leída: se pinta atenuada y sin botones de decisión. */
  pasada?: boolean;
  /** Solo en pantallas estrechas se enseña como tarjeta grande arriba (la primera por decidir). */
  decision?: boolean;
};

export const TONO: Record<Tono, string> = {
  acc: "bg-acc-soft text-acc-ink",
  warn: "bg-warn-soft text-warn",
  info: "bg-info-soft text-info",
  plum: "bg-plum-soft text-plum",
  bad: "bg-bad-soft text-bad",
  gris: "bg-fill text-muted-foreground",
};

export const ETIQUETA = "text-xs font-semibold tracking-[0.09em] uppercase text-muted-foreground";

const AREAS: Record<string, { nombre: string; tono: Tono; icono: LucideIcon }> = {
  finance: { nombre: "Finanzas", tono: "warn", icono: CircleDollarSign },
  gym: { nombre: "Entrenamiento", tono: "warn", icono: Dumbbell },
  uni: { nombre: "Educación", tono: "plum", icono: GraduationCap },
  career: { nombre: "Carrera", tono: "info", icono: Briefcase },
  goal: { nombre: "Objetivos", tono: "acc", icono: Target },
  agenda: { nombre: "Agenda", tono: "info", icono: CalendarDays },
  calendar: { nombre: "Agenda", tono: "info", icono: CalendarDays },
  task: { nombre: "Tareas", tono: "info", icono: CalendarDays },
  mail: { nombre: "Correo", tono: "plum", icono: Mail },
  gmail: { nombre: "Correo", tono: "plum", icono: Mail },
  email: { nombre: "Correo", tono: "plum", icono: Mail },
};

/** Apartado al que pertenece una capacidad («finance.entry.create» → Finanzas). */
export function areaDe(capability: string) {
  return AREAS[capability.split(".")[0]] ?? { nombre: "Asistente", tono: "acc" as Tono, icono: Sparkles };
}

/** Pares clave → valor legibles del payload de una acción (lo que se va a ejecutar de verdad). */
export function datosDe(payload: Record<string, unknown>): [string, string][] {
  return Object.entries(payload).map(([k, v]) => {
    const t = typeof v === "string" ? v : typeof v === "number" || typeof v === "boolean" || v == null ? String(v) : JSON.stringify(v);
    return [k.replace(/_/g, " "), t.length > 160 ? `${t.slice(0, 160)}…` : t];
  });
}

export const NIVEL_AVISO: Record<string, { texto: string; tono: Tono }> = {
  critical: { texto: "Crítico", tono: "bad" },
  action: { texto: "Requiere tu atención", tono: "acc" },
  info: { texto: "Información", tono: "gris" },
  silent: { texto: "Silencioso", tono: "gris" },
};
