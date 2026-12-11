"use client";

import Link from "next/link";
import { BookOpen, RefreshCw, Sparkles } from "lucide-react";
import { cn } from "cn";
import { usePanel } from "@/components/cc/shell";
import { AreaHeader, Seccion } from "@/components/cc/pagina";
import { preguntarAlChat } from "@/components/cc/chat/chat-flotante";
import { ErrorState, Loading } from "@/components/cc/states";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { TaskCheck } from "@/components/cc/task-check";
import { UnifiedCalendar } from "@/components/cc/unified-calendar";
import { useApi } from "@/lib/hooks";
import { asistente } from "@/lib/asistente";

type Evento = { id: string; calendario: string; titulo: string; lugar: string; dia: string; hasta: string; inicio: string | null; fin: string | null; de_jarvis: boolean };
type Tarea = { texto: string; fecha: string | null; area: string; atrasada?: boolean };
type Correo = { id?: string; de?: string; asunto?: string; fecha?: string; [k: string]: unknown };
type Agenda = {
  hoy: string;
  calendario: { eventos: Evento[]; error: string | null };
  correo: Record<string, { mensajes?: Correo[]; error?: string }>;
  uni: { bloques?: string[]; objetivos?: { asignatura: string; detalle: string }[]; entregas?: { fecha: string; hora: string; texto: string; hecho: boolean }[]; eventos?: { fecha: string; texto: string }[] };
  tareas: { hoy?: Tarea[]; proximas?: Tarea[]; sin_fecha?: Tarea[]; hechas_hoy?: Tarea[] };
  briefings: { path: string; name: string }[];
  diario: { path: string; name: string }[];
  digest: { path: string; mtime: string | null };
};

const CUENTA: Record<string, string> = { gmail: "Gmail", secundaria: "Segunda cuenta", zoho: "Zoho Mail" };

/** «Diciembre · semana 50» (semana ISO). */
function semanaActual(d = new Date()) {
  const t = new Date(Date.UTC(d.getFullYear(), d.getMonth(), d.getDate()));
  t.setUTCDate(t.getUTCDate() + 4 - (t.getUTCDay() || 7));
  const n = Math.ceil(((t.getTime() - Date.UTC(t.getUTCFullYear(), 0, 1)) / 86400000 + 1) / 7);
  const mes = d.toLocaleDateString("es-ES", { month: "long" });
  return `${mes[0].toUpperCase()}${mes.slice(1)} · semana ${n}`;
}

function TareaRow({ t, onDone }: { t: Tarea; onDone?: () => void }) {
  const AREA = usePanel().inst?.areas ?? {};
  return (
    <li className="flex items-start justify-between gap-2 py-2.5 text-sm">
      <span className="flex min-w-0 items-start gap-2.5"><TaskCheck texto={t.texto} onDone={onDone} className="mt-0.5 size-[22px] before:-inset-3" /><span className={cn("min-w-0", t.atrasada && "text-warning")}>{t.texto}</span></span>
      <span className="flex shrink-0 items-center gap-1.5">
        <Badge variant="outline" className="h-5 text-[10px] font-normal">{AREA[t.area] ?? t.area}</Badge>
        {t.fecha && <span className="text-xs text-muted-foreground">{t.fecha.slice(5)}</span>}
      </span>
    </li>
  );
}

export default function AgendaPage() {
  const a = useApi<Agenda>("/agenda?dias=7", 300_000);
  return (
    <>
      <AreaHeader
        href="/agenda/"
        title="Agenda"
        summary={<><span className="font-medium text-foreground/80">{semanaActual()}</span> · Google (sin Family), uni, tareas, trabajo, gym y vida en un calendario.</>}
        actions={<>
          <Button variant="outline" className="h-11 rounded-full px-4 lg:h-8" onClick={() => preguntarAlChat("agenda", "Con mi agenda y mis tareas, dime qué debería hacer hoy y en qué orden.")}><Sparkles /> Planificar mi día</Button>
          <Button variant="outline" className="h-11 rounded-full px-4 lg:h-8" onClick={() => a.reload()}><RefreshCw /> Actualizar resumen</Button>
        </>}
      />
      <UnifiedCalendar />
      {a.error && <div className="mt-6"><ErrorState message={a.error} /></div>}
      {!a.data && !a.error && <div className="mt-6"><Loading rows={8} /></div>}
      {a.data && (
        <div className="mt-8 grid gap-6 md:grid-cols-2 xl:grid-cols-3">
          <Seccion titulo="Tareas de hoy" aside={<Link href="/tareas/" className="inline-flex min-h-11 items-center px-1 text-primary hover:underline lg:min-h-0">Todas</Link>}>
            <Card><CardContent>
              {!a.data.tareas.hoy?.length && <p className="text-sm text-muted-foreground">Nada para hoy.</p>}
              <ul className="divide-y divide-border">{a.data.tareas.hoy?.map((t, i) => <TareaRow key={i} t={t} onDone={a.reload} />)}</ul>
              {(a.data.tareas.hechas_hoy?.length ?? 0) > 0 && <p className="mt-2 text-xs text-success">{a.data.tareas.hechas_hoy!.length} hechas hoy</p>}
            </CardContent></Card>
          </Seccion>

          <Seccion titulo="Correo sin leer (24 h)">
            <Card><CardContent className="space-y-3">
              {Object.keys(a.data.correo).length === 0 && <p className="text-sm text-muted-foreground">Sin cuentas conectadas.</p>}
              {Object.entries(a.data.correo).map(([cuenta, v]) => (
                <div key={cuenta}>
                  <div className="mb-1 text-xs font-medium">{CUENTA[cuenta] ?? cuenta}</div>
                  {v.error && <p className="text-xs text-destructive">{v.error}</p>}
                  {v.mensajes?.length === 0 && <p className="text-xs text-muted-foreground">Nada sin leer.</p>}
                  <ul className="space-y-1.5">
                    {v.mensajes?.map((m, i) => (
                      <li key={String(m.id ?? i)} className="text-xs">
                        <div className="truncate text-sm">{String(m.asunto ?? m.subject ?? "(sin asunto)")}</div>
                        <div className="truncate text-muted-foreground">{String(m.de ?? m.from ?? "")}</div>
                      </li>
                    ))}
                  </ul>
                </div>
              ))}
              <p className="text-[11px] text-muted-foreground">Contenido externo: se muestra como dato. Para leer o responder, pídeselo a {asistente()} (solo borradores).</p>
            </CardContent></Card>
          </Seccion>

          <Seccion titulo="Resúmenes">
            <Card><CardContent className="space-y-3 text-sm">
              <Link href={`/conocimiento/?p=${encodeURIComponent(a.data.digest.path)}`} className="flex min-h-11 items-center gap-2 hover:text-primary"><BookOpen className="size-4" /> Digest de hoy</Link>
              {[["Briefings", a.data.briefings], ["Diario", a.data.diario]].map(([t, list]) => (
                <div key={t as string}>
                  <div className="mb-1 text-xs text-muted-foreground">{t as string}</div>
                  {(list as { path: string; name: string }[]).length === 0 && <p className="text-xs text-muted-foreground">Ninguno</p>}
                  <ul>
                    {(list as { path: string; name: string }[]).map((x) => (
                      <li key={x.path}><Link href={`/conocimiento/?p=${encodeURIComponent(x.path)}`} className="flex min-h-11 items-center text-sm hover:text-primary lg:min-h-8">{x.name}</Link></li>
                    ))}
                  </ul>
                </div>
              ))}
            </CardContent></Card>
          </Seccion>
        </div>
      )}
    </>
  );
}
