"use client";

// CV y carta a medida: el CV maestro (la única fuente de verdad) y, por candidatura, el CV y la carta adaptados a su
// oferta. Lo que no sale del maestro llega marcado por el verificador; nada se usa sin aprobarlo aquí.

import { useEffect, useState } from "react";
import { useAct } from "@/components/cc/form";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Textarea } from "@/components/ui/textarea";
import { api, post } from "@/lib/api";
import { BASE } from "@/lib/base";
import { useApi } from "@/lib/hooks";
import type { Doc } from "@/components/cc/solicitudes";

type Maestro = {
  cv: Record<string, unknown> | null; revisado: boolean; actualizado: string | null; extraccion: { estado: string; error: string };
  fuentes: { nombre: string; sha256: string }[]; conflictos: string[];
};
type Aviso = { campo: string; texto: string; motivo: string };
export type Adaptacion = {
  id: string; candidatura: number; estado: string; idioma: string; error: string; solicitar_despues: boolean;
  oferta: { titulo: string; empresa: string; lugar: string; enlace: string };
  cv: Record<string, unknown>; carta: string; avisos: Aviso[]; respuestas: { pregunta: string; respuesta: string }[];
  documentos: Partial<Record<"cv" | "carta", { id: number; nombre: string; sha256: string }>>;
};

const ESTADOS: Record<string, string> = {
  generando: "Adaptando el CV y escribiendo la carta…", lista: "Lista para revisar", aprobada: "Aprobada",
  descartada: "Descartada", fallida: "No se pudo hacer",
};

const bonito = (v: unknown) => JSON.stringify(v, null, 2);

function parsear(texto: string): Record<string, unknown> {
  try {
    return JSON.parse(texto);
  } catch {
    throw new Error("El CV tiene un error de formato (JSON): revisa comas y comillas");
  }
}

export function useMaestro() {
  return useApi<Maestro>("/me/career/master", 4000);
}

export function CVMaestroCard() {
  const m = useMaestro();
  const a = useAct(m.reload);
  const docs = useApi<Doc[]>("/me/career/documents", 10000); // ve los CV que subas en la tarjeta de al lado
  const cvs = (docs.data ?? []).filter((d) => d.tipo === "cv" && d.activo && d.texto);
  const [texto, setTexto] = useState<string | null>(null);
  const [quitados, setQuitados] = useState<number[]>([]); // por defecto, todos marcados (también los que subas después)
  const [conservar, setConservar] = useState(true);
  const elegidos = cvs.filter((d) => !quitados.includes(d.id)).map((d) => d.id);
  const conMaestro = !!m.data?.cv && !!m.data?.revisado;
  const generando = m.data?.extraccion.estado === "generando";
  useEffect(() => {
    if (m.data?.cv && texto === null) setTexto(bonito(m.data.cv));
  }, [m.data, texto]);
  // al terminar una extracción, se carga lo nuevo en el editor
  useEffect(() => {
    if (m.data?.extraccion.estado === "hecha" && m.data.cv && !m.data.revisado) setTexto(bonito(m.data.cv));
  }, [m.data?.extraccion.estado, m.data?.cv, m.data?.revisado]);
  if (!m.data) return null;
  const guardar = () => a.run(() => api("/me/career/master", { method: "PUT", body: JSON.stringify({ cv: parsear(texto ?? "{}") }) }));
  return (
    <Card>
      <CardHeader><CardTitle>CV maestro</CardTitle></CardHeader>
      <CardContent className="space-y-3 text-sm">
        {a.ErrorBox}
        <p className="text-xs text-muted-foreground">
          La única fuente de los CV y cartas a medida: no se dirá nada que no esté aquí. Puedes añadir logros que no caben en tu PDF.
        </p>
        {generando && <p className="text-xs">Sacándolo de tus CV… (con varios tarda unos minutos)</p>}
        {m.data.extraccion.estado === "fallida" && <p className="text-xs text-destructive">{m.data.extraccion.error || "No se pudo sacar"}</p>}
        {m.data.cv && !m.data.revisado && (
          <p className="text-xs font-medium text-amber-600 dark:text-amber-400">Revísalo y pulsa «Guardar»: hasta entonces no se adapta nada.</p>
        )}
        {m.data.conflictos.length > 0 && (
          <div className="space-y-1 rounded-md border border-amber-500/40 p-2 text-xs">
            <p className="font-medium text-amber-600 dark:text-amber-400">
              Datos que no coincidían entre tus CV (se ha dejado el del más reciente). Revísalos:
            </p>
            <ul className="list-disc space-y-0.5 pl-4">{m.data.conflictos.map((c, i) => <li key={i}>{c}</li>)}</ul>
          </div>
        )}
        {texto !== null && (
          <label className="block space-y-1">
            <span className="text-xs font-medium text-muted-foreground">Contenido (JSON: experiencia, logros, formación, habilidades…)</span>
            <Textarea rows={16} className="font-mono text-xs" value={texto} onChange={(e) => setTexto(e.target.value)} spellCheck={false} />
          </label>
        )}
        {cvs.length > 0 && (
          <fieldset className="space-y-1" disabled={generando}>
            <legend className="text-xs font-medium text-muted-foreground">Sacarlo de:</legend>
            {cvs.map((d) => (
              <label key={d.id} className="flex items-center gap-2 text-xs">
                <input type="checkbox" className="accent-[var(--primary)]" checked={!quitados.includes(d.id)}
                  onChange={(e) => setQuitados((q) => (e.target.checked ? q.filter((x) => x !== d.id) : [...q, d.id]))} />
                <span className="truncate">{d.nombre}</span>
              </label>
            ))}
            {conMaestro && (
              <label className="flex items-center gap-2 text-xs">
                <input type="checkbox" className="accent-[var(--primary)]" checked={conservar} onChange={(e) => setConservar(e.target.checked)} />
                <span>Conservar lo que ya tengo en el CV maestro (lo corregido a mano no se pierde)</span>
              </label>
            )}
          </fieldset>
        )}
        {m.data.fuentes.length > 0 && !generando && (
          <p className="text-xs text-muted-foreground">Sacado de: {m.data.fuentes.map((f) => f.nombre).join(", ")}</p>
        )}
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" disabled={a.busy || generando || (cvs.length > 0 && elegidos.length === 0)}
            onClick={() => void a.run(() => post("/me/career/master/extract", cvs.length ? { documentos: elegidos.slice(0, 6), conservar } : {}))}>
            {(m.data.cv ? "Volver a sacarlo de " : "Sacarlo de ") + (elegidos.length > 1 ? `mis ${elegidos.length} CV` : "mi CV")}
          </Button>
          {texto !== null && <Button disabled={a.busy || generando} onClick={() => void guardar()}>Guardar</Button>}
        </div>
      </CardContent>
    </Card>
  );
}

export function AMedida({ candidatura, maestroListo, onAprobada }: { candidatura: number; maestroListo: boolean; onAprobada: () => void }) {
  const l = useApi<Adaptacion[]>(`/me/career/tailored?candidatura=${candidatura}`, 5000);
  const a = useAct(l.reload);
  const t = l.data?.find((x) => x.estado !== "descartada");
  const [descripcion, setDescripcion] = useState("");
  const [pegar, setPegar] = useState(false);
  const [cv, setCv] = useState("");
  const [carta, setCarta] = useState("");
  const [aceptar, setAceptar] = useState(false);
  useEffect(() => {
    if (t?.estado === "lista") {
      setCv(bonito(t.cv));
      setCarta(t.carta);
      setAceptar(false);
    }
  }, [t?.id, t?.estado, t?.cv, t?.carta]);
  if (!maestroListo) return <p className="text-xs text-muted-foreground">Para CV y carta a medida, prepara antes tu CV maestro.</p>;
  const pedir = () => a.run(() => post(`/me/career/applications/${candidatura}/tailor`, { descripcion })).then(() => setPegar(false));
  const guardar = () => a.run(() => api(`/me/career/tailored/${t!.id}`, { method: "PUT", body: JSON.stringify({ cv: parsear(cv), carta }) }));
  const aprobar = () => a.run(async () => {
    await api(`/me/career/tailored/${t!.id}`, { method: "PUT", body: JSON.stringify({ cv: parsear(cv), carta }) });
    await post(`/me/career/tailored/${t!.id}/approve`, { aceptar_avisos: aceptar });
    onAprobada();
  });
  const cambiado = t?.estado === "lista" && (cv !== bonito(t.cv) || carta !== t.carta);
  return (
    <div className="space-y-2 rounded-lg border border-border p-3 text-sm">
      {a.ErrorBox}
      <div className="flex flex-wrap items-baseline gap-2">
        <span className="font-medium">CV y carta a medida</span>
        {t && <span className="text-xs text-muted-foreground">{ESTADOS[t.estado] ?? t.estado}{t.solicitar_despues && t.estado === "lista" ? " · al aprobar, la solicitud entra en la cola" : ""}</span>}
      </div>
      {t?.error && <p className="text-xs text-destructive">{t.error}</p>}
      {t?.estado === "lista" && (
        <>
          {t.avisos.length > 0 ? (
            <div className="rounded border border-destructive/40 bg-destructive/5 p-2 text-xs">
              <p className="mb-1 font-medium text-destructive">No sale de tu CV maestro ({t.avisos.length}): corrígelo o acéptalo</p>
              <ul className="list-disc space-y-1 pl-4">
                {t.avisos.map((x, i) => <li key={i}><strong>{x.campo}</strong>: «{x.texto}» — {x.motivo}</li>)}
              </ul>
            </div>
          ) : <p className="text-xs text-emerald-700 dark:text-emerald-400">✔ Todo sale de tu CV maestro.</p>}
          <div className="flex flex-wrap gap-3 text-xs">
            <a className="underline" target="_blank" rel="noreferrer" href={`${BASE}/api/v1/me/career/tailored/${t.id}/preview/cv`}>Ver el CV (PDF)</a>
            <a className="underline" target="_blank" rel="noreferrer" href={`${BASE}/api/v1/me/career/tailored/${t.id}/preview/carta`}>Ver la carta (PDF)</a>
            <span className="text-muted-foreground">Idioma: {t.idioma}{cambiado ? " · guarda para ver los cambios en el PDF" : ""}</span>
          </div>
          <label className="block space-y-1">
            <span className="text-xs font-medium text-muted-foreground">Carta (párrafos separados por una línea en blanco)</span>
            <Textarea rows={9} value={carta} onChange={(e) => setCarta(e.target.value)} />
          </label>
          {t.respuestas.length > 0 && (
            <details>
              <summary className="cursor-pointer text-xs font-medium text-muted-foreground">Respuestas a las preguntas típicas ({t.respuestas.length}), por si la haces a mano</summary>
              <dl className="mt-1 space-y-2 text-xs">
                {t.respuestas.map((r, i) => <div key={i}><dt className="font-medium">{r.pregunta}</dt><dd className="whitespace-pre-wrap text-muted-foreground">{r.respuesta}</dd></div>)}
              </dl>
            </details>
          )}
          <details>
            <summary className="cursor-pointer text-xs font-medium text-muted-foreground">Editar el CV adaptado (JSON)</summary>
            <Textarea rows={14} className="mt-1 font-mono text-xs" value={cv} onChange={(e) => setCv(e.target.value)} spellCheck={false} />
          </details>
          {t.avisos.length > 0 && (
            <label className="flex items-center gap-2 text-xs">
              <input type="checkbox" checked={aceptar} onChange={(e) => setAceptar(e.target.checked)} />
              He revisado los avisos y lo acepto así
            </label>
          )}
          <div className="flex flex-wrap gap-2">
            <Button size="sm" disabled={a.busy || (t.avisos.length > 0 && !aceptar)} onClick={() => void aprobar()}>Aprobar</Button>
            <Button size="sm" variant="outline" disabled={a.busy || !cambiado} onClick={() => void guardar()}>Guardar y verificar</Button>
            <Button size="sm" variant="ghost" disabled={a.busy} onClick={() => void a.run(() => post(`/me/career/tailored/${t.id}/discard`))}>Descartar</Button>
          </div>
        </>
      )}
      {t?.estado === "aprobada" && (
        <p className="text-xs">
          {(["cv", "carta"] as const).filter((k) => t.documentos[k]).map((k) => (
            <a key={k} className="mr-3 underline" href={`${BASE}/api/v1/me/career/documents/${t.documentos[k]!.id}/file`}>{t.documentos[k]!.nombre}</a>
          ))}
          <span className="text-muted-foreground">Se usarán al preparar la solicitud.</span>
        </p>
      )}
      {t?.estado !== "generando" && t?.estado !== "lista" && (
        <div className="space-y-2">
          {pegar && (
            <Textarea rows={5} placeholder="Pega aquí la descripción de la oferta (si no la tengo de LinkedIn o del radar)" value={descripcion} onChange={(e) => setDescripcion(e.target.value)} />
          )}
          <div className="flex flex-wrap gap-2">
            <Button size="sm" variant="outline" disabled={a.busy} onClick={() => void pedir()}>{t ? "Hacer otra versión" : "Adaptar CV y carta"}</Button>
            {!pegar && <Button size="sm" variant="ghost" onClick={() => setPegar(true)}>Pegar la descripción</Button>}
          </div>
        </div>
      )}
    </div>
  );
}
