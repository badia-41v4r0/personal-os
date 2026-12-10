"use client";

// Candidaturas con agente: perfil para rellenar formularios, CV y solicitudes preparadas que el usuario revisa y aprueba.
// Nada se envía desde aquí sin pulsar «Aprobar y enviar», y lo que se envía es exactamente lo que se ve en la revisión.

import { useEffect, useRef, useState } from "react";
import { Check, Copy } from "lucide-react";
import { useAct, TextField, selectClass } from "@/components/cc/form";
import { Empty } from "@/components/cc/states";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Textarea } from "@/components/ui/textarea";
import { api, post, upload } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { BASE } from "@/lib/base";

export type Doc = { id: number; nombre: string; tipo: string; sha256: string; idioma: string; tamano: number; activo: boolean; texto: boolean };
type Campo = { ref: string; etiqueta: string; tipo: string; obligatorio: boolean; valor: string | boolean | string[]; rellenado_por_el_agente: boolean };
export type Run = {
  id: string; candidatura: number; posicion: number | null; carta: string | null; empresa: string; puesto: string; url: string; dominios: string[]; estado: string; documento: string;
  error: string; notas: string; capturas: number; creada: string; oferta: string;
  localizado: { desde: string; url: string; via: string; confianza?: number; notas?: string } | null;
  revision: {
    url: string; titulo: string; campos: Campo[]; boton: { ref: string; texto: string };
    pasos?: { url: string; titulo: string; boton: string; campos: { etiqueta: string; valor: Campo["valor"] }[] }[];
  } | null;
  resultado: { url: string; titulo: string; texto: string; a_mano?: boolean } | null;
  accion: { id: string; estado: string; hash: string } | null;
};
type Perfil = {
  nombre: string; email: string; telefono: string; ciudad: string; permiso_trabajo: string; disponibilidad: string; pretension: string;
  enlaces: { tipo: string; url: string }[]; idiomas: { idioma: string; nivel: string }[];
  respuestas: { pregunta: string; respuesta: string; verificada: boolean }[]; nunca_rellenar: string[]; crear_cuentas: boolean;
};

const ESTADOS: Record<string, string> = {
  en_cola: "En cola", localizando: "Buscando el formulario en la web de la empresa", preparando: "El agente lo está rellenando", verificando: "Comprobando el formulario",
  listo_para_revisar: "Listo para revisar", aprobada: "Enviando", enviada: "Enviada", fallida: "Fallida: puedes hacerla a mano",
  abortada: "Descartada", rechazada: "Rechazada", caducada: "Caducada", manual: "Hazla a mano (te lo dejo preparado)",
};
const ACTIVOS = new Set(["en_cola", "localizando", "preparando", "verificando", "aprobada"]);
const A_MANO = new Set(["manual", "fallida", "rechazada", "caducada"]);

const lineas = (t: string, sep: string) => t.split("\n").map((l) => l.split(sep).map((x) => x.trim())).filter((p) => p[0]);

export function PerfilCard() {
  const p = useApi<Perfil>("/me/career/profile");
  const a = useAct(p.reload);
  const [f, setF] = useState<Perfil | null>(null);
  const [txt, setTxt] = useState({ enlaces: "", idiomas: "", respuestas: "", nunca: "" });
  useEffect(() => {
    if (!p.data || f) return;
    setF(p.data);
    setTxt({
      enlaces: p.data.enlaces.map((e) => `${e.tipo} | ${e.url}`).join("\n"),
      idiomas: p.data.idiomas.map((e) => `${e.idioma} | ${e.nivel}`).join("\n"),
      respuestas: p.data.respuestas.map((e) => `${e.pregunta} | ${e.respuesta}`).join("\n"),
      nunca: p.data.nunca_rellenar.join("\n"),
    });
  }, [p.data, f]);
  if (!f) return null;
  const set = (k: keyof Perfil) => (v: string) => setF({ ...f, [k]: v });
  const guardar = () => a.run(() => api("/me/career/profile", {
    method: "PUT",
    body: JSON.stringify({
      ...f,
      enlaces: lineas(txt.enlaces, "|").map(([tipo, url]) => ({ tipo, url: url ?? "" })),
      idiomas: lineas(txt.idiomas, "|").map(([idioma, nivel]) => ({ idioma, nivel: nivel ?? "" })),
      respuestas: lineas(txt.respuestas, "|").map(([pregunta, respuesta]) => ({ pregunta, respuesta: respuesta ?? "", verificada: true })),
      nunca_rellenar: txt.nunca.split("\n").map((x) => x.trim()).filter(Boolean),
    }),
  }));
  return (
    <Card>
      <CardHeader><CardTitle>Perfil para solicitudes</CardTitle></CardHeader>
      <CardContent className="space-y-3">
        {a.ErrorBox}
        <p className="text-xs text-muted-foreground">Lo único que el agente puede escribir en un formulario. Lo de «nunca rellenar» no se rellena aunque lo pidan.</p>
        <div className="grid gap-2 sm:grid-cols-2">
          <TextField label="Nombre" value={f.nombre} onChange={set("nombre")} />
          <TextField label="Email" value={f.email} onChange={set("email")} type="email" />
          <TextField label="Teléfono" value={f.telefono} onChange={set("telefono")} />
          <TextField label="Ciudad" value={f.ciudad} onChange={set("ciudad")} />
          <TextField label="Permiso de trabajo" value={f.permiso_trabajo} onChange={set("permiso_trabajo")} />
          <TextField label="Disponibilidad" value={f.disponibilidad} onChange={set("disponibilidad")} />
          <TextField label="Pretensión salarial" value={f.pretension} onChange={set("pretension")} />
        </div>
        <label className="flex items-start gap-2 text-sm">
          <input type="checkbox" className="mt-1" checked={f.crear_cuentas} onChange={(e) => setF({ ...f, crear_cuentas: e.target.checked })} />
          <span>
            Crear cuentas en webs de empleo que lo pidan (Workday, SuccessFactors…)
            <span className="block text-xs text-muted-foreground">
              Con tu email de arriba y una contraseña que genera y guarda Jarvis (la ves en «Cuentas en portales de empleo»). Lee tu Gmail
              solo para el correo de verificación. Al avanzar por las páginas, el portal guarda lo rellenado como borrador; la solicitud no
              se envía hasta que la apruebes. El email tiene que ser el de tu Gmail conectado.
            </span>
          </span>
        </label>
        {([["enlaces", "Enlaces (tipo | url, uno por línea)"], ["idiomas", "Idiomas (idioma | nivel)"],
           ["respuestas", "Respuestas estándar (pregunta | respuesta)"], ["nunca", "Nunca rellenar (uno por línea)"]] as const).map(([k, label]) => (
          <label key={k} className="block space-y-1 text-sm">
            <span className="text-xs font-medium text-muted-foreground">{label}</span>
            <Textarea rows={k === "nunca" ? 4 : 3} value={txt[k]} onChange={(e) => setTxt({ ...txt, [k]: e.target.value })} />
          </label>
        ))}
        <Button onClick={() => void guardar()} disabled={a.busy}>Guardar perfil</Button>
      </CardContent>
    </Card>
  );
}

type Cuenta = { portal: string; email: string; creada: string };

/** Las cuentas que Jarvis ha creado en webs de empleo. La contraseña solo se ve al pedirla (queda registrado). */
export function CuentasPortalesCard() {
  const l = useApi<Cuenta[]>("/me/career/portals");
  const a = useAct(l.reload);
  const [vista, setVista] = useState<Record<string, string>>({});
  if (!l.data?.length) return null;
  const ver = (portal: string) => a.run(async () => {
    const r = await post<{ password: string }>(`/me/career/portals/${portal}/reveal`);
    setVista((v) => ({ ...v, [portal]: r.password }));
  });
  return (
    <Card>
      <CardHeader><CardTitle>Cuentas en portales de empleo</CardTitle></CardHeader>
      <CardContent className="space-y-2">
        {a.ErrorBox}
        <ul className="divide-y divide-border text-sm">
          {l.data.map((c) => (
            <li key={c.portal} className="space-y-1 py-2">
              <div className="flex flex-wrap items-center gap-2">
                <span className="min-w-0 flex-1 truncate font-medium">{c.portal}</span>
                <span className="text-xs text-muted-foreground">{c.email}{c.creada ? ` · ${c.creada.slice(0, 10)}` : ""}</span>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                {vista[c.portal]
                  ? <><code className="rounded bg-muted px-1.5 py-0.5 text-xs">{vista[c.portal]}</code><Copiar texto={vista[c.portal]} que="la contraseña" /></>
                  : <Button size="sm" variant="ghost" disabled={a.busy} onClick={() => void ver(c.portal)}>Ver contraseña</Button>}
                <Button size="sm" variant="ghost" disabled={a.busy} onClick={() => void a.run(() => api(`/me/career/portals/${c.portal}`, { method: "DELETE" }))}>Olvidar</Button>
              </div>
            </li>
          ))}
        </ul>
        <p className="text-xs text-muted-foreground">«Olvidar» solo la quita de Jarvis: la cuenta sigue en el portal.</p>
      </CardContent>
    </Card>
  );
}

export function DocumentosCard({ docs, reload }: { docs: Doc[]; reload: () => void }) {
  const a = useAct(reload);
  const input = useRef<HTMLInputElement>(null);
  const subir = (file: File) => a.run(() => upload(`/me/career/documents?nombre=${encodeURIComponent(file.name)}&tipo=cv`, file));
  return (
    <Card>
      <CardHeader><CardTitle>CV y documentos</CardTitle></CardHeader>
      <CardContent className="space-y-3">
        {a.ErrorBox}
        {docs.filter((d) => d.activo).length === 0 && <Empty message="Sube tu CV (PDF, Word o texto) para poder preparar solicitudes." />}
        <ul className="divide-y divide-border">
          {docs.filter((d) => d.activo).map((d) => (
            <li key={d.id} className="flex items-center gap-2 py-2 text-sm">
              <a className="min-w-0 flex-1 truncate font-medium hover:underline" href={`${BASE}/api/v1/me/career/documents/${d.id}/file`}>{d.nombre}</a>
              <span className="font-mono text-xs text-muted-foreground" title={d.sha256}>{d.sha256.slice(0, 10)}</span>
              <Button size="sm" variant="ghost" onClick={() => void a.run(() => post(`/me/career/documents/${d.id}/archive`))}>Archivar</Button>
            </li>
          ))}
        </ul>
        <input ref={input} type="file" accept=".pdf,.doc,.docx,.odt,.txt,.md" className="hidden" onChange={(e) => { const f = e.target.files?.[0]; if (f) void subir(f); e.target.value = ""; }} />
        <Button variant="outline" onClick={() => input.current?.click()} disabled={a.busy}>Subir CV</Button>
      </CardContent>
    </Card>
  );
}

function valor(v: Campo["valor"]) {
  if (typeof v === "boolean") return v ? "✔ marcada" : "sin marcar";
  if (Array.isArray(v)) return v.length ? `📎 ${v.join(", ")}` : "—";
  return v || "—";
}

export function Revision({ run, reload }: { run: Run; reload: () => void }) {
  const a = useAct(reload);
  const r = run.revision;
  const decidir = (aprobar: boolean) => run.accion && a.run(() => post(`/actions/${run.accion!.id}/decide`, { aprobar, hash: run.accion!.hash }));
  return (
    <div className="space-y-3 rounded-lg border border-border p-3 text-sm">
      {a.ErrorBox}
      <div className="flex flex-wrap items-baseline gap-2">
        <span className="font-medium">{ESTADOS[run.estado] ?? run.estado}{run.posicion ? ` · ${run.posicion}.ª en la cola` : ""}</span>
        <span className="text-xs text-muted-foreground">{run.dominios[0]}</span>
      </div>
      {run.error && <p className={`text-xs ${run.estado === "manual" ? "text-muted-foreground" : "text-destructive"}`}>{run.error}</p>}
      {A_MANO.has(run.estado) && <KitManual run={run} reload={reload} />}
      {run.localizado && (
        <p className="break-all text-xs text-muted-foreground">
          Formulario encontrado por {run.localizado.via}{run.localizado.confianza ? ` (${Math.round(run.localizado.confianza * 100)} % de parecido)` : ""}
          {run.localizado.notas ? `: ${run.localizado.notas}` : ""}
        </p>
      )}
      {run.notas && <p className="whitespace-pre-wrap text-xs text-muted-foreground">Notas del agente: {run.notas}</p>}
      {r && run.estado === "listo_para_revisar" && (
        <>
          {r.pasos && r.pasos.length > 0 && (
            <details className="text-xs">
              <summary className="cursor-pointer font-medium">Páginas anteriores, ya guardadas en el portal como borrador ({r.pasos.length})</summary>
              <ol className="mt-1 list-decimal space-y-2 pl-5">
                {r.pasos.map((p, i) => (
                  <li key={i}>
                    <span className="font-medium">{p.titulo || p.url}</span> <span className="text-muted-foreground">· pulsó «{p.boton}»</span>
                    {p.campos.length > 0 && (
                      <ul className="text-muted-foreground">
                        {p.campos.map((c, j) => <li key={j} className="break-all">{c.etiqueta}: {valor(c.valor)}</li>)}
                      </ul>
                    )}
                  </li>
                ))}
              </ol>
            </details>
          )}
          <p className="break-all text-xs">Formulario: <a className="underline" href={r.url} target="_blank" rel="noreferrer">{r.url}</a></p>
          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead><tr className="text-left text-muted-foreground"><th className="py-1 pr-2">Campo</th><th className="py-1">Se enviará</th></tr></thead>
              <tbody>
                {r.campos.map((c) => (
                  <tr key={c.ref} className="border-t border-border align-top">
                    <td className="py-1 pr-2">{c.etiqueta}{c.obligatorio ? " *" : ""}</td>
                    <td className="break-all py-1">{valor(c.valor)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="text-xs">Botón que se pulsará: <strong>{r.boton.texto || r.boton.ref}</strong> · CV <span className="font-mono">{run.documento.slice(0, 10)}</span>
            {run.carta && <> · carta <span className="font-mono">{run.carta.slice(0, 10)}</span></>}</p>
          {run.capturas > 0 && (
            // eslint-disable-next-line @next/next/no-img-element
            <img src={`${BASE}/api/v1/me/career/runs/${run.id}/screenshot/0`} alt="Captura del formulario rellenado" className="w-full rounded border border-border" />
          )}
          <div className="flex flex-wrap gap-2">
            <Button onClick={() => void decidir(true)} disabled={a.busy}>Aprobar y enviar</Button>
            <Button variant="outline" onClick={() => void decidir(false)} disabled={a.busy}>Rechazar</Button>
          </div>
        </>
      )}
      {run.resultado?.a_mano && <p className="text-xs">La enviaste a mano.</p>}
      {run.resultado && !run.resultado.a_mano && <p className="text-xs">Respuesta de la web: {run.resultado.titulo} · <span className="break-all">{run.resultado.url}</span></p>}
      {ACTIVOS.has(run.estado) && <Button size="sm" variant="ghost" onClick={() => void a.run(() => post(`/me/career/runs/${run.id}/abort`))}>Descartar</Button>}
    </div>
  );
}

type Kit = {
  oferta: string; formulario: string; puede_adaptar: boolean;
  cv: { id: number; nombre: string } | null; carta: { id: number; nombre: string } | null;
  a_medida: { id: string; estado: string; error: string; respuestas: { pregunta: string; respuesta: string }[] } | null;
  datos: { etiqueta: string; valor: string }[]; respuestas: { pregunta: string; respuesta: string }[];
  cuenta: { portal: string; email: string } | null;
};

function Copiar({ texto, que }: { texto: string; que: string }) {
  const [hecho, setHecho] = useState(false);
  return (
    <button type="button" onClick={() => { void navigator.clipboard?.writeText(texto); setHecho(true); setTimeout(() => setHecho(false), 1500); }}
      className="grid size-7 shrink-0 place-items-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground" aria-label={`Copiar ${que}`} title="Copiar">
      {hecho ? <Check className="size-3.5" /> : <Copy className="size-3.5" />}
    </button>
  );
}

const A_MEDIDA: Record<string, string> = {
  generando: "Estoy preparando el CV, la carta y las respuestas a medida: aparecerán arriba, en «CV y carta a medida», para que los revises.",
  lista: "El CV y la carta a medida están listos: revísalos y apruébalos arriba para descargarlos.",
  fallida: "No pude preparar el CV a medida",
};

/** Lo necesario para hacerla a mano en un par de minutos: enlace, documentos, datos y respuestas para copiar. */
function KitManual({ run, reload }: { run: Run; reload: () => void }) {
  const k = useApi<Kit>(`/me/career/runs/${run.id}/kit`, 5000);
  const a = useAct(() => { k.reload(); reload(); });
  const x = k.data;
  if (!x) return null;
  const respuestas = [...(x.a_medida?.respuestas ?? []), ...x.respuestas];
  return (
    <div className="space-y-3 rounded-md bg-muted/40 p-3 text-xs">
      {a.ErrorBox}
      <div className="flex flex-wrap gap-x-4 gap-y-1">
        {x.formulario && <a className="font-medium underline" href={x.formulario} target="_blank" rel="noreferrer">Abrir el formulario</a>}
        {x.oferta !== x.formulario && <a className="underline" href={x.oferta} target="_blank" rel="noreferrer">Abrir la oferta</a>}
        {(["cv", "carta"] as const).map((d) => x[d] && (
          <a key={d} className="underline" href={`${BASE}/api/v1/me/career/documents/${x[d]!.id}/file`}>Descargar {d === "cv" ? "el CV" : "la carta"}</a>
        ))}
      </div>
      {x.cuenta && <p>Ya tienes cuenta en <strong>{x.cuenta.portal}</strong> con {x.cuenta.email}: la contraseña está en Carrera → Cuentas en portales de empleo.</p>}
      {x.a_medida && x.a_medida.estado !== "aprobada" && (
        <p className={x.a_medida.estado === "fallida" ? "text-destructive" : "text-muted-foreground"}>
          {A_MEDIDA[x.a_medida.estado] ?? ""}{x.a_medida.estado === "fallida" && x.a_medida.error ? `: ${x.a_medida.error}` : ""}
        </p>
      )}
      {(!x.a_medida || x.a_medida.estado === "fallida") && (x.puede_adaptar
        ? <Button size="sm" variant="outline" disabled={a.busy} onClick={() => void a.run(() => post(`/me/career/runs/${run.id}/kit/adaptar`))}>Preparar CV, carta y respuestas a medida</Button>
        : <p className="text-muted-foreground">Con tu CV maestro revisado te prepararía también el CV, la carta y las respuestas a medida.</p>)}
      {x.datos.length > 0 && (
        <div>
          <p className="mb-1 font-medium">Tus datos</p>
          <ul className="grid gap-x-4 sm:grid-cols-2">
            {x.datos.map((d) => (
              <li key={d.etiqueta + d.valor} className="flex min-w-0 items-center gap-1">
                <span className="text-muted-foreground">{d.etiqueta}:</span><span className="min-w-0 truncate">{d.valor}</span><Copiar texto={d.valor} que={d.etiqueta} />
              </li>
            ))}
          </ul>
        </div>
      )}
      {respuestas.length > 0 && (
        <div className="space-y-2">
          <p className="font-medium">Respuestas para copiar</p>
          {respuestas.map((r, i) => (
            <div key={i} className="rounded border border-border bg-background p-2">
              <div className="flex items-start gap-1"><p className="flex-1 font-medium">{r.pregunta}</p><Copiar texto={r.respuesta} que="la respuesta" /></div>
              <p className="whitespace-pre-wrap text-muted-foreground">{r.respuesta}</p>
            </div>
          ))}
        </div>
      )}
      <Button size="sm" disabled={a.busy} onClick={() => void a.run(() => post(`/me/career/runs/${run.id}/done`))}>Ya la he enviado</Button>
    </div>
  );
}

type Aprobada = { estado: string; documentos: Partial<Record<"cv" | "carta", { id: number; nombre: string }>> };

export function PrepararSolicitud({ app, docs, onDone }: { app: { id: number; enlace: string }; docs: Doc[]; onDone: () => void }) {
  // El CV y la carta a medida aprobados para esta candidatura van primero (y la carta solo con su CV)
  const t = useApi<Aprobada[]>(`/me/career/tailored?candidatura=${app.id}`);
  const medida = t.data?.find((x) => x.estado === "aprobada" && x.documentos.cv);
  const activos = [...(medida ? [{ id: medida.documentos.cv!.id, nombre: `${medida.documentos.cv!.nombre} (a medida)` }] : []),
    ...docs.filter((d) => d.activo && d.tipo === "cv")];
  const [url, setUrl] = useState(app.enlace || "");
  const [elegido, setDoc] = useState<number | "">("");
  const doc: number | "" = elegido === "" ? (activos.length ? activos[0].id : "") : elegido;
  const carta = medida && doc === medida.documentos.cv!.id ? medida.documentos.carta?.id ?? null : null;
  const a = useAct(onDone);
  if (!activos.length) return <p className="text-xs text-muted-foreground">Sube antes tu CV.</p>;
  return (
    <form className="grid gap-2 sm:grid-cols-[1fr_auto_auto]" onSubmit={(e) => { e.preventDefault(); void a.run(() => post(`/me/career/applications/${app.id}/runs`, { url, documento: doc, carta })); }}>
      {a.ErrorBox}
      <TextField label="URL del formulario, o de la oferta en LinkedIn" value={url} onChange={setUrl} placeholder="https://…" required />
      <label className="space-y-1 text-sm">
        <span className="block text-xs font-medium text-muted-foreground">CV</span>
        <select className={selectClass} value={doc} onChange={(e) => setDoc(Number(e.target.value))}>
          {activos.map((d) => <option key={d.id} value={d.id}>{d.nombre}</option>)}
        </select>
      </label>
      <Button type="submit" className="self-end" disabled={a.busy || !url.startsWith("https://") || doc === ""}>Preparar</Button>
      {carta && <p className="text-xs text-muted-foreground sm:col-span-3">Con la carta a medida: {medida!.documentos.carta!.nombre}</p>}
    </form>
  );
}

export function useRuns() {
  const r = useApi<Run[]>("/me/career/runs", 5000);
  return r;
}
