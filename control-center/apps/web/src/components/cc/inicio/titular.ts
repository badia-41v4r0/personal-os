// Redacción de la portada de Inicio: el titular, la entradilla y el «Hoy, en resumen» salen solo de datos reales de
// /home (y, de noche, de lo que hay mañana en la agenda). Si no hay nada que contar, se dice con calma; no se inventa.

export type AgendaItem = { hora: string | null; fin: string | null; titulo: string; tipo: string };
export type EventoManana = { dia: string; inicio: string | null; fin?: string | null; titulo: string };
export type Edicion = "manana" | "noche";
export type Trozo = { t: string; em?: boolean };

export type DatosTitular = {
  fecha: string;                       // YYYY-MM-DD de hoy
  ahora: Date;
  foco: string[];
  agenda: AgendaItem[];
  gym: { sesiones: number; planificadas: number; por_dia: { dia: string; volumen: number }[] };
  estudios: { proxima: { fecha: string; texto: string } | null };
  tareas: { pendientes: number; atrasadas: number };
  habitos_hoy: [number, number] | null;
  manana: EventoManana[] | null;       // null = no se pudo saber
};

export const hhmm = (d: Date) => `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;

/** Edición por defecto: antes de las 15:00, la de la mañana. */
export const edicionPorHora = (d: Date): Edicion => (d.getHours() < 15 ? "manana" : "noche");

export function lista(xs: string[]): string {
  if (xs.length <= 1) return xs[0] ?? "";
  return `${xs.slice(0, -1).join(", ")} y ${xs[xs.length - 1]}`;
}

export function corto(s: string, n = 44): string {
  const t = s.trim().replace(/\s+/g, " ");
  if (t.length <= n) return t;
  const cut = t.slice(0, n).replace(/\s+\S*$/, "");
  return `${cut || t.slice(0, n)}…`;
}

const mayus = (s: string) => (s ? s[0].toUpperCase() + s.slice(1) : s);
const plural = (n: number, uno: string, varios: string) => `${n} ${n === 1 ? uno : varios}`;
const aDate = (iso: string) => { const [y, m, d] = iso.split("-").map(Number); return new Date(y, m - 1, d); };
const diasEntre = (desde: string, hasta: string) => Math.round((aDate(hasta).getTime() - aDate(desde).getTime()) / 86400000);

export function sumarDias(iso: string, n: number): string {
  const d = aDate(iso); d.setDate(d.getDate() + n);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
}

export function cuando(dias: number): string {
  if (dias < 0) return `venció hace ${plural(-dias, "día", "días")}`;
  if (dias === 0) return "vence hoy";
  if (dias === 1) return "vence mañana";
  return `vence en ${dias} días`;
}

/** Una cita ya ha terminado si su fin (o, sin fin, su inicio) es anterior a la hora actual. */
export const terminada = (a: { hora: string | null; fin: string | null }, ahora: Date) => !!a.hora && (a.fin ?? a.hora) < hhmm(ahora);

const aMin = (h: string) => Number(h.slice(0, 2)) * 60 + Number(h.slice(3, 5));
const deMin = (m: number) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;

/** El hueco libre más largo (≥ 1 h) entre las citas con hora de hoy, dentro de 08:00–22:00. */
export function huecoLibre(agenda: AgendaItem[]): [string, string] | null {
  const citas = agenda.filter((a) => a.hora).map((a) => [aMin(a.hora!), aMin(a.fin ?? a.hora!)] as const).sort((a, b) => a[0] - b[0]);
  if (citas.length === 0) return null;
  let mejor: [number, number] | null = null;
  let cursor = 8 * 60;
  for (const [ini, fin] of [...citas, [22 * 60, 22 * 60] as const]) {
    if (ini - cursor >= 60 && (!mejor || ini - cursor > mejor[1] - mejor[0])) mejor = [cursor, Math.min(ini, 22 * 60)];
    cursor = Math.max(cursor, fin);
  }
  return mejor ? [deMin(mejor[0]), deMin(mejor[1])] : null;
}

export function entrenoHoy(d: DatosTitular): boolean {
  const i = (aDate(d.fecha).getDay() + 6) % 7;  // lunes = 0
  return (d.gym.por_dia[i]?.volumen ?? 0) > 0;
}

function colaEntrega(d: DatosTitular): Trozo[] | null {
  const p = d.estudios.proxima;
  if (!p) return null;
  const dias = diasEntre(d.fecha, p.fecha);
  const t = corto(p.texto, 40);
  return dias <= 14 ? [{ t: `${t[0].toLowerCase()}${t.slice(1)} ` }, { t: cuando(dias), em: true }] : null;
}

export function citasManana(d: DatosTitular): EventoManana[] {
  return (d.manana ?? []).filter((e) => e.dia === sumarDias(d.fecha, 1)).sort((a, b) => (a.inicio ?? "99").localeCompare(b.inicio ?? "99"));
}

export type Titular = { kicker: string; trozos: Trozo[]; dek: string };

export function titularManana(d: DatosTitular): Titular {
  const titulos = [...new Set(d.agenda.map((a) => a.titulo))].slice(0, 2).map((t) => corto(t, 34));
  const fuente = titulos.length ? titulos : d.foco.slice(0, 2).map((t) => corto(t, 34));
  const trozos: Trozo[] = [{ t: fuente.length ? `Hoy toca ${lista(fuente)}` : "Hoy no hay nada marcado en tu día" }];
  const entrega = colaEntrega(d);
  if (entrega) trozos.push({ t: "; " }, ...entrega);
  else if (d.tareas.atrasadas > 0) trozos.push({ t: "; hay " }, { t: plural(d.tareas.atrasadas, "tarea atrasada", "tareas atrasadas"), em: true });

  const frases: string[] = [];
  const hueco = huecoLibre(d.agenda);
  if (hueco) frases.push(`Tienes libre de ${hueco[0]} a ${hueco[1]}.`);
  if (titulos.length && d.foco.length) frases.push(`En tu foco: ${lista(d.foco.slice(0, 2).map((t) => corto(t, 50)))}.`);
  if (d.gym.planificadas > 0) frases.push(`Llevas ${d.gym.sesiones} de ${d.gym.planificadas} entrenos esta semana.`);
  return { kicker: "Portada", trozos, dek: frases.slice(0, 2).join(" ") || "Un día despejado: lo que añadas aparecerá aquí." };
}

export function titularNoche(d: DatosTitular): Titular {
  const hechos: string[] = [];
  if (entrenoHoy(d)) hechos.push("entreno hecho");
  const citas = d.agenda.filter((a) => a.hora);
  const cerradas = citas.filter((a) => terminada(a, d.ahora));
  if (citas.length && cerradas.length === citas.length) hechos.push("agenda cumplida");
  else if (cerradas.length) hechos.push(`${plural(cerradas.length, "cita cumplida", "citas cumplidas")}`);
  const trozos: Trozo[] = [{ t: hechos.length ? mayus(lista(hechos)) : "Cierra el día sin prisa" }];

  const mañana = citasManana(d);
  const entrega = colaEntrega(d);
  if (mañana[0]) trozos.push({ t: "; mañana, " }, { t: `${corto(mañana[0].titulo, 36)}${mañana[0].inicio ? ` a las ${mañana[0].inicio}` : ""}`, em: true });
  else if (entrega) trozos.push({ t: "; " }, ...entrega);
  else if (d.tareas.atrasadas > 0) trozos.push({ t: "; quedan " }, { t: plural(d.tareas.atrasadas, "tarea atrasada", "tareas atrasadas"), em: true });
  else if (d.tareas.pendientes > 0) trozos.push({ t: "; quedan " }, { t: plural(d.tareas.pendientes, "tarea pendiente", "tareas pendientes"), em: true });

  const frases: string[] = [];
  if (d.tareas.pendientes > 0) frases.push(`${plural(d.tareas.pendientes, "tarea pendiente", "tareas pendientes")}${d.tareas.atrasadas ? `, ${d.tareas.atrasadas} atrasada${d.tareas.atrasadas === 1 ? "" : "s"}` : ""}.`);
  if (d.habitos_hoy && d.habitos_hoy[1] > 0) frases.push(`Hábitos de hoy: ${d.habitos_hoy[0]} de ${d.habitos_hoy[1]}.`);
  if (mañana.length > 1) frases.push(`Mañana tienes ${mañana.length} citas.`);
  if (d.gym.planificadas > 0) frases.push(`${d.gym.sesiones} de ${d.gym.planificadas} entrenos esta semana.`);
  return { kicker: "Cierre del día", trozos, dek: frases.slice(0, 2).join(" ") || "Nada pendiente: buen momento para cerrar el día." };
}
