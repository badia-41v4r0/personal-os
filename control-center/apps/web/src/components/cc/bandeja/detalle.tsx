"use client";

import Link from "next/link";
import { Check, ChevronLeft, ExternalLink, Paperclip, ShieldAlert, Sparkles, Undo2 } from "lucide-react";
import { cn } from "cn";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { clock, timeAgo, until } from "@/lib/format";
import { rutaActual } from "@/lib/rutas";
import { asistente } from "@/lib/asistente";
import { type ActionItem, type Aviso, ETIQUETA, NIVEL_AVISO, type Prop, TONO, areaDe, datosDe } from "./tipos";

// Panel de detalle de la Bandeja: una función por tipo de elemento. Todas reciben ya lo que hay que pintar y avisan hacia arriba.

export function Kbd({ children }: { children: React.ReactNode }) {
  return <kbd className="ml-1 hidden rounded-md bg-black/10 px-1.5 py-0.5 font-sans text-[11px] font-semibold pointer-fine:inline dark:bg-white/15">{children}</kbd>;
}

function Cabecera({ icono: Icono, tono, texto, pos, onAtras }: { icono: React.ElementType; tono: keyof typeof TONO; texto: string; pos?: string; onAtras: () => void }) {
  return (
    <div className="flex items-center gap-2.5">
      <button type="button" onClick={onAtras} aria-label="Volver a la lista" className="-ml-2 grid size-11 shrink-0 place-items-center rounded-full text-muted-foreground hover:bg-fill @3xl:hidden">
        <ChevronLeft className="size-5" />
      </button>
      <span className={cn("grid size-[30px] shrink-0 place-items-center rounded-[10px]", TONO[tono])}><Icono className="size-4" /></span>
      <span className="min-w-0 flex-1 truncate text-sm font-medium text-muted-foreground">{texto}</span>
      {pos && <span className="shrink-0 text-[13px] font-semibold text-muted-foreground">{pos}</span>}
    </div>
  );
}

function Tres({ children }: { children: React.ReactNode }) {
  return <div className="mt-6 grid gap-5 text-sm leading-relaxed text-muted-foreground @xl:grid-cols-3">{children}</div>;
}
function Col({ titulo, children }: { titulo: string; children: React.ReactNode }) {
  return (
    <div>
      <div className={cn(ETIQUETA, "mb-1.5")}>{titulo}</div>
      {children}
    </div>
  );
}

function Botones({ onAprobar, onRechazar, aprobar, rechazar = "Rechazar", deshabilitado }: { onAprobar: () => void; onRechazar: () => void; aprobar: string; rechazar?: string; deshabilitado?: boolean }) {
  return (
    <div className="mt-6 grid grid-cols-[1fr_1.35fr] gap-2.5 @xl:flex @xl:flex-row-reverse @xl:justify-end">
      <Button size="lg" onClick={onAprobar} disabled={deshabilitado} className="h-12 rounded-full bg-acc px-5 text-[15px] text-white hover:bg-acc/90 dark:text-[#10140F] @xl:h-11">
        <Check className="size-4" /> {aprobar}<Kbd>A</Kbd>
      </Button>
      <Button size="lg" variant="secondary" onClick={onRechazar} className="h-12 rounded-full bg-fill px-5 text-[15px] hover:bg-fill/70 @xl:h-11">
        {rechazar}<Kbd>R</Kbd>
      </Button>
    </div>
  );
}

export function DetalleAccion({ a, titulo, pos, onDecidir, onAtras }: { a: ActionItem; titulo: string; pos: string; onDecidir: (aprobar: boolean) => void; onAtras: () => void }) {
  const area = areaDe(a.capability);
  const datos = datosDe(a.payload);
  return (
    <div>
      <Cabecera icono={area.icono} tono={area.tono} texto={`${a.actor} pide tu aprobación`} pos={pos} onAtras={onAtras} />
      <h2 className="mt-4 text-[22px] leading-tight font-semibold tracking-tight @3xl:text-[26px]">{a.summary}</h2>
      <p className="mt-1 text-sm text-muted-foreground">{titulo}{a.expires_at ? ` · caduca ${until(a.expires_at)}` : ""}</p>
      {a.tainted && (
        <div className="mt-4 flex items-start gap-2 rounded-xl bg-warn-soft px-3.5 py-3 text-sm text-warn">
          <ShieldAlert className="mt-0.5 size-4 shrink-0" /> <span>Esta ejecución ha leído contenido externo: revisa que tenga sentido antes de aprobar.</span>
        </div>
      )}
      {datos.length > 0 && (
        <dl className="mt-5 grid grid-cols-[auto_1fr] gap-x-5 gap-y-1.5 rounded-2xl bg-card p-4 text-sm shadow-card @3xl:p-5">
          {datos.slice(0, 8).map(([k, v]) => (
            <div key={k} className="contents">
              <dt className="text-muted-foreground capitalize">{k}</dt>
              <dd className="min-w-0 break-words whitespace-pre-line">{v}</dd>
            </div>
          ))}
        </dl>
      )}
      <details className="mt-3 group text-sm">
        <summary className="inline-flex min-h-11 cursor-pointer items-center text-muted-foreground hover:text-foreground">Ver los datos exactos que se ejecutarán</summary>
        <pre className="mt-1 max-h-60 overflow-auto rounded-xl bg-fill p-3 text-xs">{JSON.stringify(a.payload, null, 2)}</pre>
        <p className="mt-2 text-xs text-muted-foreground">Huella {a.hash.slice(0, 12)}…: se ejecuta exactamente esto. Si {a.actor} lo cambia antes de aprobar, no se ejecutará.</p>
      </details>
      <Botones onAprobar={() => onDecidir(true)} onRechazar={() => onDecidir(false)} aprobar="Aprobar" />
      <Tres>
        <Col titulo="Por qué">
          <span className="flex gap-1.5"><Sparkles className="mt-1 size-3.5 shrink-0 text-acc-ink" />{a.reason || `${a.actor} no ha dicho el motivo.`}</span>
        </Col>
        <Col titulo="Si apruebas">
          Se ejecuta ahora: {titulo.toLowerCase()}. {a.reversible ? "Podrás deshacerlo después." : "No se puede deshacer."}
        </Col>
        <Col titulo="Si rechazas">No se hace nada y queda anotado como rechazado; {a.actor} lo verá.{" "}
          <span className="block pt-1 text-xs">{a.level >= 3 ? "Este tipo de acción siempre pasa por aquí. " : "Pasa por aquí por salirse de lo permitido sin preguntar. "}
            <Link href="/ajustes/permisos/" className="font-semibold text-acc-ink hover:underline">Cambiar</Link></span>
        </Col>
      </Tres>
    </div>
  );
}

export function DetallePropuesta({ p, pos, motivo, setMotivo, onDecidir, onAtras }: { p: Prop; pos: string; motivo: string; setMotivo: (v: string) => void; onDecidir: (aprobar: boolean) => void; onAtras: () => void }) {
  const archivos = Object.entries(p.archivos);
  return (
    <div>
      <Cabecera icono={Paperclip} tono="plum" texto={`${p.solicitado_por} propone instalar ${p.tipo ? `un ${p.tipo}` : "algo"}`} pos={pos} onAtras={onAtras} />
      <h2 className="mt-4 text-[22px] leading-tight font-semibold tracking-tight break-words @3xl:text-[26px]">{p.nombre}</h2>
      {(p.descripcion || p.error) && <p className="mt-1 text-sm text-muted-foreground">{p.descripcion || p.error}</p>}
      <div className={cn("mt-4 flex items-start gap-2 rounded-xl px-3.5 py-3 text-sm", p.valida ? "bg-fill" : "bg-bad-soft text-bad")}>
        <ShieldAlert className="mt-0.5 size-4 shrink-0" /> <span><b>Impacto:</b> {p.impacto}</span>
      </div>
      {!p.valida && p.error && <pre className="mt-3 rounded-xl bg-fill p-3 text-xs whitespace-pre-wrap">{p.error}</pre>}
      <div className="mt-5 space-y-2">
        <div className={ETIQUETA}>Contenido que se instalará ({archivos.length} {archivos.length === 1 ? "archivo" : "archivos"})</div>
        {archivos.map(([f, c], i) => (
          <details key={f} open={i === 0} className="rounded-xl bg-card shadow-card">
            <summary className="flex min-h-11 cursor-pointer items-center px-3.5 font-mono text-xs text-muted-foreground">{f}</summary>
            <pre className="max-h-64 overflow-auto px-3.5 pb-3 font-mono text-[11px] whitespace-pre-wrap">{c}</pre>
          </details>
        ))}
      </div>
      <label className="mt-5 block">
        <span className="sr-only">Motivo si la rechazas</span>
        <Input value={motivo} onChange={(e) => setMotivo(e.target.value)} maxLength={500} placeholder={`Motivo si la rechazas (opcional; ${asistente()} lo lee)…`} className="h-11 rounded-full px-4" />
      </label>
      <Botones onAprobar={() => onDecidir(true)} onRechazar={() => onDecidir(false)} aprobar="Aprobar e instalar" deshabilitado={!p.valida} />
      <Tres>
        <Col titulo="Si apruebas">Se instala exactamente esto (huella {p.huella.slice(0, 12)}…). Si {asistente()} lo cambia antes de aprobar, no se instalará.</Col>
        <Col titulo="Si rechazas">Se archiva en Propuestas/_archivo con el motivo, que {asistente()} podrá leer.</Col>
        <Col titulo="Pide">{p.solicitado_por}{p.sustituye ? " · sustituye a uno existente" : ""}{p.destino ? ` · ${p.destino}` : ""}</Col>
      </Tres>
    </div>
  );
}

/** Acción o propuesta que ya se decidió: solo lectura (y deshacer si la acción es reversible). */
export function DetallePasada({ titulo, estado, tono, quien, cuando, texto, error, onDeshacer, onAtras }: {
  titulo: string; estado: string; tono: keyof typeof TONO; quien: string; cuando: string; texto?: string; error?: string | null; onDeshacer?: () => void; onAtras: () => void;
}) {
  return (
    <div>
      <Cabecera icono={Check} tono={tono} texto={`Ya decidido · ${estado}`} onAtras={onAtras} />
      <h2 className="mt-4 text-[22px] leading-tight font-semibold tracking-tight @3xl:text-[26px]">{titulo}</h2>
      <p className="mt-1 text-sm text-muted-foreground">{estado}{quien ? ` por ${quien}` : ""} · {cuando}</p>
      {error && <p className="mt-4 rounded-xl bg-bad-soft px-3.5 py-3 text-sm break-words text-bad">{error}</p>}
      {texto && <pre className="mt-4 max-h-60 overflow-auto rounded-xl bg-fill p-3 text-xs whitespace-pre-wrap">{texto}</pre>}
      {onDeshacer && (
        <Button size="lg" variant="secondary" onClick={onDeshacer} className="mt-5 h-12 rounded-full bg-fill px-5 @xl:h-11"><Undo2 className="size-4" /> Deshacer esta acción</Button>
      )}
    </div>
  );
}

export function DetalleAviso({ a, onLeer, onAtras }: { a: Aviso; onLeer: () => void; onAtras: () => void }) {
  const nivel = NIVEL_AVISO[a.level] ?? NIVEL_AVISO.info;
  return (
    <div>
      <Cabecera icono={Sparkles} tono={nivel.tono} texto={`${nivel.texto} · ${timeAgo(a.ts)}`} onAtras={onAtras} />
      <h2 className="mt-4 text-[22px] leading-tight font-semibold tracking-tight break-words @3xl:text-[26px]">{a.title}</h2>
      {a.body && <p className="mt-3 text-[15px] leading-relaxed break-words whitespace-pre-line text-foreground/90">{a.body}</p>}
      <p className="mt-3 text-xs text-muted-foreground">{clock(a.ts)}{a.pushed ? " · enviado al móvil" : ""}</p>
      <div className="mt-6 flex flex-wrap gap-2.5">
        {a.url && (
          <Link href={rutaActual(a.url)} onClick={onLeer}
            className="inline-flex h-12 items-center gap-2 rounded-full bg-acc px-5 text-[15px] font-medium text-white hover:bg-acc/90 dark:text-[#10140F] @xl:h-11">
            <ExternalLink className="size-4" /> Abrir
          </Link>
        )}
        {!a.read && <Button size="lg" variant="secondary" onClick={onLeer} className="h-12 rounded-full bg-fill px-5 @xl:h-11"><Check className="size-4" /> Marcar como leído</Button>}
      </div>
      <p className="mt-8 text-xs text-muted-foreground">
        Para recibirlos en el móvil, actívalos en <Link href="/ajustes/conexiones/" className="font-semibold text-acc-ink hover:underline">Ajustes → Conexiones</Link>.
      </p>
    </div>
  );
}

export function DetalleSolicitud({ texto, fecha, resuelta, ruta, onAtras }: { texto: string; fecha: string; resuelta?: string | null; ruta: string | null; onAtras: () => void }) {
  return (
    <div>
      <Cabecera icono={ShieldAlert} tono={resuelta ? "acc" : "warn"} texto={`${resuelta ? "Resuelta" : "Solicitud"} · ${fecha}`} onAtras={onAtras} />
      <p className="mt-4 text-[17px] leading-relaxed font-medium break-words whitespace-pre-line">{texto}</p>
      {resuelta && <p className="mt-2 text-sm text-acc-ink">Resuelta: {resuelta}</p>}
      <Tres>
        <Col titulo="Qué es">Cosas que {asistente()} no puede resolverse solo: permisos, scripts, cuentas.</Col>
        <Col titulo="Cómo se hace">En una sesión de Claude Code en el PC. Al terminar se marca con ✅ en {ruta ? <Link href={`/conocimiento/?p=${encodeURIComponent(ruta)}`} className="font-semibold text-acc-ink hover:underline">solicitudes.md</Link> : "solicitudes.md"}.</Col>
        <Col titulo="Mientras tanto">No hay nada que aprobar aquí: {asistente()} lo seguirá pidiendo hasta que se resuelva.</Col>
      </Tres>
    </div>
  );
}

