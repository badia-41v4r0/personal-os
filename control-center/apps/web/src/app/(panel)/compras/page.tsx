"use client";

import { useMemo, useRef, useState } from "react";
import {
  Check, ChevronDown, ChevronRight, ExternalLink, FolderPlus, Folder, ImagePlus, Link2, Loader2, Pencil, Plus, ShoppingBag, Trash2, Undo2, Wand2, X,
} from "lucide-react";
import { cn } from "cn";
import { useAct, Field, TextField, selectClass } from "@/components/cc/form";
import { usePanel } from "@/components/cc/shell";
import { AreaHeader } from "@/components/cc/pagina";
import { Empty, ErrorState, Loading } from "@/components/cc/states";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { api, post, upload } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { BASE } from "@/lib/base";

type Estado = "pendiente" | "comprado" | "descartado";
type Prioridad = "alta" | "normal" | "baja";
type Carpeta = {
  id: number; padre_id: number | null; nombre: string; icono: string; color: string; posicion: number; nivel: number; ruta: string[];
  subcarpetas: number; cosas: number; pendientes: number; sin_precio: number; comprados: number; total_pendiente: Record<string, number>;
};
type Cosa = {
  id: number; carpeta_id: number; nombre: string; enlace: string; tienda: string; precio: number | null; moneda: string; cantidad: number;
  total: number | null; variante: string; imagen: string; prioridad: Prioridad; estado: Estado; comprado_el: string | null;
  pagado: number | null; nota: string; posicion: number; creado: string | null;
};
type Datos = { carpetas: Carpeta[]; cosas: Cosa[] };
type Enlace = { enlace: string; nombre: string; precio: number | null; moneda: string; tienda: string; imagen: string };

const API = "/me/compras";
const ESTADOS: [Estado, string][] = [["pendiente", "Pendiente"], ["comprado", "Comprado"], ["descartado", "Descartado"]];
const PRIORIDADES: [Prioridad, string][] = [["alta", "La quiero ya"], ["normal", "Normal"], ["baja", "Algún día"]];
const ORDEN_PRIO: Record<Prioridad, number> = { alta: 0, normal: 1, baja: 2 };
// Clases completas (Tailwind no ve las que se construyen)
const COLORES: Record<string, { punto: string; label: string }> = {
  "": { punto: "bg-muted-foreground/40", label: "Sin color" },
  rojo: { punto: "bg-red-500", label: "Rojo" },
  naranja: { punto: "bg-orange-500", label: "Naranja" },
  ambar: { punto: "bg-amber-500", label: "Ámbar" },
  verde: { punto: "bg-emerald-500", label: "Verde" },
  azul: { punto: "bg-sky-500", label: "Azul" },
  violeta: { punto: "bg-violet-500", label: "Violeta" },
  rosa: { punto: "bg-pink-500", label: "Rosa" },
};
const ICONOS = ["🛍️", "👕", "👟", "🏋️", "🎯", "🪖", "🛋️", "🪴", "💻", "🎧", "📚", "🎁", "🧴", "🚲"];
const ORDENES = [["prioridad", "Prioridad"], ["precio-asc", "Más baratas"], ["precio-desc", "Más caras"], ["recientes", "Recientes"]] as const;
type Orden = (typeof ORDENES)[number][0];

const img = (name: string) => `${BASE}/api/v1/me/compras/imagen/${name}`;
const hoy = () => new Date().toISOString().slice(0, 10);

function dinero(n: number, moneda = "EUR") {
  try {
    return new Intl.NumberFormat("es-ES", { style: "currency", currency: moneda, maximumFractionDigits: n % 1 ? 2 : 0 }).format(n);
  } catch {
    return `${n} ${moneda}`;
  }
}
function totales(t: Record<string, number>) {
  const partes = Object.entries(t).map(([m, v]) => dinero(v, m));
  return partes.length ? partes.join(" + ") : "";
}
const num = (v: string) => (v.trim() === "" ? null : Number(v.replace(",", ".")));

/** Carpetas en orden de árbol, con sangría, para un <select>. Sin `excluir` ni lo que cuelga de ella. */
function opcionesCarpeta(cs: Carpeta[], excluir?: number) {
  const fuera = new Set<number>();
  if (excluir != null) {
    fuera.add(excluir);
    for (const c of cs) if (c.padre_id != null && fuera.has(c.padre_id)) fuera.add(c.id); // cs viene en orden de árbol
  }
  return cs.filter((c) => !fuera.has(c.id)).map((c) => (
    <option key={c.id} value={c.id}>{"  ".repeat(c.nivel)}{c.icono ? `${c.icono} ` : ""}{c.nombre}</option>
  ));
}

function Miniatura({ cosa, className = "" }: { cosa: Pick<Cosa, "imagen" | "nombre">; className?: string }) {
  const [roto, setRoto] = useState(false);
  if (!cosa.imagen || roto) {
    return <div className={cn("flex aspect-square items-center justify-center rounded-lg bg-muted text-muted-foreground", className)}><ShoppingBag className="size-7" /></div>;
  }
  // eslint-disable-next-line @next/next/no-img-element
  return <img src={img(cosa.imagen)} alt="" loading="lazy" onError={() => setRoto(true)} className={cn("aspect-square w-full rounded-lg bg-white object-contain", className)} />;
}

// Fotos subidas a mano: las grandes (las del móvil) se reducen aquí antes de subirlas, para no pasar del límite (4 MB)
const FOTO_TIPOS = "image/jpeg,image/png,image/webp,image/gif";
const FOTO_MAX = 4_000_000;
const FOTO_LADO = 1600;

async function prepararFoto(file: File): Promise<Blob> {
  // Los GIF (pueden ser animados) y las fotos pequeñas van tal cual
  if (file.type === "image/gif" || file.size <= 1_500_000) return file;
  try {
    const bmp = await createImageBitmap(file); // aplica la orientación EXIF en los navegadores actuales
    const k = Math.min(1, FOTO_LADO / Math.max(bmp.width, bmp.height));
    const canvas = document.createElement("canvas");
    canvas.width = Math.round(bmp.width * k);
    canvas.height = Math.round(bmp.height * k);
    const ctx = canvas.getContext("2d");
    if (!ctx) return file;
    ctx.fillStyle = "#fff"; // JPEG no tiene transparencia: fondo blanco, como las fotos de tienda
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.drawImage(bmp, 0, 0, canvas.width, canvas.height);
    bmp.close();
    const out = await new Promise<Blob | null>((ok) => canvas.toBlob(ok, "image/jpeg", 0.85));
    return out && out.size < file.size ? out : file;
  } catch {
    return file; // si el navegador no la sabe leer, que decida el servidor
  }
}

// ---------- árbol ----------

function Arbol({ carpetas, sel, onSel, abiertas, toggle, onEditar, onSoltar, total }: {
  carpetas: Carpeta[]; sel: number | null; onSel: (id: number | null) => void; abiertas: Set<number>; toggle: (id: number) => void;
  onEditar: (c: Carpeta) => void; onSoltar: (destino: number, tipo: "cosa" | "carpeta", id: number) => void; total: Record<string, number>;
}) {
  const [sobre, setSobre] = useState<number | null>(null);
  const visibles = useMemo(() => {
    const porId = new Map(carpetas.map((c) => [c.id, c]));
    return carpetas.filter((c) => {
      let p = c.padre_id;
      while (p != null) {
        if (!abiertas.has(p)) return false;
        p = porId.get(p)?.padre_id ?? null;
      }
      return true;
    });
  }, [carpetas, abiertas]);

  return (
    <nav aria-label="Carpetas" className="grid gap-0.5">
      <button type="button" onClick={() => onSel(null)} aria-current={sel == null ? "page" : undefined}
        className={cn("flex min-h-9 items-center gap-2 rounded-lg px-2 text-left text-sm hover:bg-muted", sel == null && "bg-muted font-medium")}>
        <ShoppingBag className="size-4 text-muted-foreground" />
        <span className="flex-1 truncate">Todo</span>
        {totales(total) && <span className="text-xs text-muted-foreground tabular-nums">{totales(total)}</span>}
      </button>
      {visibles.map((c) => {
        const abierta = abiertas.has(c.id);
        return (
          <div key={c.id} role="group" aria-label={c.nombre}
            onDragOver={(e) => { if (e.dataTransfer.types.includes("application/x-compras")) { e.preventDefault(); setSobre(c.id); } }}
            onDragLeave={() => setSobre((s) => (s === c.id ? null : s))}
            onDrop={(e) => {
              e.preventDefault();
              setSobre(null);
              const [tipo, id] = (e.dataTransfer.getData("application/x-compras") || ":").split(":");
              if ((tipo === "cosa" || tipo === "carpeta") && id) onSoltar(c.id, tipo, Number(id));
            }}
            draggable onDragStart={(e) => { e.dataTransfer.setData("application/x-compras", `carpeta:${c.id}`); e.dataTransfer.effectAllowed = "move"; }}
            className={cn("group flex min-h-9 items-center rounded-lg text-sm hover:bg-muted", sel === c.id && "bg-muted font-medium", sobre === c.id && "ring-2 ring-primary")}
            style={{ paddingLeft: `${c.nivel * 14}px` }}>
            {c.subcarpetas > 0
              ? <button type="button" onClick={() => toggle(c.id)} aria-label={`${abierta ? "Cerrar" : "Abrir"} ${c.nombre}`} aria-expanded={abierta}
                  className="grid size-7 shrink-0 place-items-center rounded-md text-muted-foreground hover:text-foreground">
                  {abierta ? <ChevronDown className="size-4" /> : <ChevronRight className="size-4" />}
                </button>
              : <span className="size-7 shrink-0" />}
            <button type="button" onClick={() => onSel(c.id)} aria-current={sel === c.id ? "page" : undefined} className="flex min-w-0 flex-1 items-center gap-2 py-1.5 text-left">
              {c.icono ? <span aria-hidden className="w-4 text-center">{c.icono}</span> : <Folder className="size-4 shrink-0 text-muted-foreground" />}
              {c.color && <span aria-hidden className={cn("size-2 shrink-0 rounded-full", COLORES[c.color]?.punto)} />}
              <span className="flex-1 truncate">{c.nombre}</span>
              {totales(c.total_pendiente)
                ? <span className="text-xs font-normal text-muted-foreground tabular-nums">{totales(c.total_pendiente)}</span>
                : c.pendientes > 0 && <span className="text-xs font-normal text-muted-foreground tabular-nums">{c.pendientes}</span>}
            </button>
            <button type="button" onClick={() => onEditar(c)} aria-label={`Editar carpeta ${c.nombre}`}
              className="mr-1 grid size-7 shrink-0 place-items-center rounded-md text-muted-foreground opacity-100 hover:text-foreground focus-visible:opacity-100 lg:opacity-0 lg:group-hover:opacity-100">
              <Pencil className="size-3.5" />
            </button>
          </div>
        );
      })}
    </nav>
  );
}

// ---------- carpeta: crear, editar, mover, borrar ----------

function CarpetaDialog({ carpetas, carpeta, padre, onClose, onDone }: {
  carpetas: Carpeta[]; carpeta: Carpeta | null; padre: number | null; onClose: () => void; onDone: (c?: Carpeta, borrada?: boolean) => void;
}) {
  const [nombre, setNombre] = useState(carpeta?.nombre ?? "");
  const [icono, setIcono] = useState(carpeta?.icono ?? "");
  const [color, setColor] = useState(carpeta?.color ?? "");
  const [padreId, setPadreId] = useState<string>(String(carpeta ? carpeta.padre_id ?? "" : padre ?? ""));
  const [borrar, setBorrar] = useState(false);
  const [destino, setDestino] = useState<string>("");
  const a = useAct();
  const conContenido = carpeta && (carpeta.cosas > 0 || carpeta.subcarpetas > 0);

  const guardar = () => a.run(async () => {
    const body = { nombre: nombre.trim(), icono, color, padre_id: padreId ? Number(padreId) : null };
    const r = carpeta
      ? await api<Carpeta>(`${API}/carpetas/${carpeta.id}`, { method: "PATCH", body: JSON.stringify(body) })
      : await post<Carpeta>(`${API}/carpetas`, body);
    onDone(r);
  });
  const quitar = (modo: "mover" | "todo" | "vacia") => a.run(async () => {
    const q = modo === "mover" ? `?mover_a=${destino}` : modo === "todo" ? "?borrar_todo=true" : "";
    await api(`${API}/carpetas/${carpeta!.id}${q}`, { method: "DELETE" });
    onDone(undefined, true);
  });

  return (
    <DialogContent className="max-h-[90dvh] overflow-y-auto sm:max-w-md">
      <DialogHeader>
        <DialogTitle>{carpeta ? `Carpeta ${carpeta.nombre}` : "Nueva carpeta"}</DialogTitle>
        <DialogDescription>{carpeta ? carpeta.ruta.join(" / ") : "Puedes meter carpetas dentro de otras: Ropa → Gym, Outfit verano…"}</DialogDescription>
      </DialogHeader>
      <form className="grid gap-3" onSubmit={(e) => { e.preventDefault(); void guardar(); }}>
        <TextField label="Nombre" value={nombre} onChange={setNombre} maxLength={120} required autoFocus placeholder="Ropa, Airsoft, Muebles…" />
        <Field label="Dentro de">
          <select className={selectClass} value={padreId} onChange={(e) => setPadreId(e.target.value)}>
            <option value="">— Arriba del todo —</option>
            {opcionesCarpeta(carpetas, carpeta?.id)}
          </select>
        </Field>
        <div role="group" aria-labelledby="compras-icono" className="grid gap-1 text-xs text-muted-foreground">
          <span id="compras-icono">Icono</span>
          <div className="flex flex-wrap items-center gap-1">
            <button type="button" onClick={() => setIcono("")} aria-label="Sin icono" aria-pressed={icono === ""} className={cn("grid size-8 place-items-center rounded-md border text-muted-foreground", icono === "" && "border-primary ring-1 ring-primary")}>
              <Folder className="size-4" />
            </button>
            {ICONOS.map((i) => (
              <button key={i} type="button" onClick={() => setIcono(i)} aria-label={`Icono ${i}`} aria-pressed={icono === i}
                className={cn("grid size-8 place-items-center rounded-md border text-base", icono === i && "border-primary ring-1 ring-primary")}>{i}</button>
            ))}
            <Input aria-label="Otro emoji" value={ICONOS.includes(icono) ? "" : icono} onChange={(e) => setIcono(e.target.value.trim().slice(0, 8))} placeholder="Otro" className="h-8 w-16" />
          </div>
        </div>
        <div role="group" aria-labelledby="compras-color" className="grid gap-1 text-xs text-muted-foreground">
          <span id="compras-color">Color</span>
          <div className="flex flex-wrap gap-1.5">
            {Object.entries(COLORES).map(([k, c]) => (
              <button key={k} type="button" onClick={() => setColor(k)} aria-label={c.label} aria-pressed={color === k} title={c.label}
                className={cn("grid size-7 place-items-center rounded-full border", color === k && "ring-2 ring-primary ring-offset-1 ring-offset-background")}>
                <span className={cn("size-4 rounded-full", c.punto)} />
              </button>
            ))}
          </div>
        </div>
        {a.ErrorBox}
        <div className="flex flex-wrap items-center gap-2">
          <Button type="submit" disabled={a.busy || !nombre.trim()}>{carpeta ? "Guardar" : "Crear carpeta"}</Button>
          <Button type="button" variant="ghost" onClick={onClose}>Cancelar</Button>
          <span className="flex-1" />
          {carpeta && !borrar && <Button type="button" variant="ghost" onClick={() => setBorrar(true)}><Trash2 /> Borrar</Button>}
        </div>
        {carpeta && borrar && (
          <div className="grid gap-2 rounded-lg border border-destructive/30 p-3 text-sm">
            {conContenido ? <>
              <p>Tiene {carpeta.cosas} cosa{carpeta.cosas === 1 ? "" : "s"} y {carpeta.subcarpetas} subcarpeta{carpeta.subcarpetas === 1 ? "" : "s"}. ¿Qué hago con ellas?</p>
              <div className="flex flex-wrap items-center gap-2">
                <select aria-label="Mover a" className={cn(selectClass, "min-w-0 flex-1")} value={destino} onChange={(e) => setDestino(e.target.value)}>
                  <option value="">Mover a…</option>
                  {opcionesCarpeta(carpetas, carpeta.id)}
                </select>
                <Button type="button" variant="outline" disabled={a.busy || !destino} onClick={() => void quitar("mover")}>Mover y borrar la carpeta</Button>
              </div>
              <Button type="button" variant="destructive" disabled={a.busy} onClick={() => void quitar("todo")}>Borrar la carpeta con todo lo que tiene</Button>
            </> : <Button type="button" variant="destructive" disabled={a.busy} onClick={() => void quitar("vacia")}>Sí, borrar la carpeta</Button>}
          </div>
        )}
      </form>
    </DialogContent>
  );
}

// ---------- cosa: añadir y editar ----------

function CosaDialog({ carpetas, cosa, carpetaInicial, onClose, onDone }: {
  carpetas: Carpeta[]; cosa: Cosa | null; carpetaInicial: number | null; onClose: () => void; onDone: (c: Cosa, antes: Estado | null) => void;
}) {
  const [f, setF] = useState({
    enlace: cosa?.enlace ?? "", nombre: cosa?.nombre ?? "", carpeta_id: String(cosa?.carpeta_id ?? carpetaInicial ?? carpetas[0]?.id ?? ""),
    precio: cosa?.precio != null ? String(cosa.precio) : "", moneda: cosa?.moneda ?? "EUR", cantidad: String(cosa?.cantidad ?? 1),
    variante: cosa?.variante ?? "", tienda: cosa?.tienda ?? "", prioridad: cosa?.prioridad ?? "normal", nota: cosa?.nota ?? "",
    imagen: cosa?.imagen ?? "", estado: cosa?.estado ?? "pendiente", pagado: cosa?.pagado != null ? String(cosa.pagado) : "",
    comprado_el: cosa?.comprado_el ?? "",
  });
  const set = (k: keyof typeof f) => (v: string) => setF((x) => ({ ...x, [k]: v }));
  const [leyendo, setLeyendo] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const [borrar, setBorrar] = useState(false);
  const [subiendo, setSubiendo] = useState(false);
  const [fotoError, setFotoError] = useState<string | null>(null);
  const fotoInput = useRef<HTMLInputElement>(null);
  const a = useAct();

  const elegirFoto = () => fotoInput.current?.click();
  const subirFoto = async (file: File) => {
    setFotoError(null);
    if (!FOTO_TIPOS.split(",").includes(file.type)) {
      setFotoError("Usa una foto JPG, PNG, WebP o GIF.");
      return;
    }
    setSubiendo(true);
    try {
      const blob = await prepararFoto(file);
      if (blob.size > FOTO_MAX) throw new Error("La foto pasa de 4 MB: prueba con una más pequeña");
      const r = await upload<{ imagen: string }>(`${API}/imagen`, blob);
      set("imagen")(r.imagen);
    } catch (e) {
      setFotoError(`No se ha podido subir la foto. ${e instanceof Error ? e.message : String(e)}`);
    } finally {
      setSubiendo(false);
    }
  };

  const leer = async (url = f.enlace) => {
    if (!/^https?:\/\/\S+$/i.test(url.trim())) return;
    setLeyendo(true);
    setAviso(null);
    try {
      const d = await post<Enlace>(`${API}/enlace`, { enlace: url.trim() });
      setF((x) => ({
        ...x, nombre: x.nombre || d.nombre, tienda: x.tienda || d.tienda, imagen: d.imagen || x.imagen,
        ...(x.precio === "" && d.precio != null ? { precio: String(d.precio), moneda: d.moneda || x.moneda } : {}),
      }));
      const falta = [!d.nombre && "el nombre", d.precio == null && "el precio", !d.imagen && "la imagen"].filter(Boolean);
      if (falta.length) setAviso(`La tienda no da ${falta.join(", ").replace(/, ([^,]*)$/, " ni $1")}: ponlo a mano.`);
    } catch (e) {
      setAviso(`${e instanceof Error ? e.message : String(e)}. Rellénalo a mano.`);
    } finally {
      setLeyendo(false);
    }
  };

  const guardar = () => a.run(async () => {
    const body: Record<string, unknown> = {
      carpeta_id: Number(f.carpeta_id), nombre: f.nombre.trim(), enlace: f.enlace.trim(), tienda: f.tienda.trim(), precio: num(f.precio),
      moneda: f.moneda.trim().toUpperCase() || "EUR", cantidad: Number(f.cantidad) || 1, variante: f.variante.trim(), prioridad: f.prioridad,
      nota: f.nota, imagen: f.imagen,
    };
    let r: Cosa;
    if (cosa) {
      if (f.estado !== cosa.estado) body.estado = f.estado;
      if (f.estado === "comprado") {
        body.pagado = num(f.pagado);
        if (f.comprado_el && f.comprado_el !== cosa.comprado_el) body.comprado_el = f.comprado_el;
      }
      r = await api<Cosa>(`${API}/cosas/${cosa.id}`, { method: "PATCH", body: JSON.stringify(body) });
    } else {
      r = await post<Cosa>(`${API}/cosas`, body);
    }
    onDone(r, cosa?.estado ?? null);
  });

  return (
    <DialogContent className="max-h-[90dvh] overflow-y-auto sm:max-w-2xl">
      <DialogHeader>
        <DialogTitle>{cosa ? cosa.nombre : "Añadir a la lista"}</DialogTitle>
        <DialogDescription>{cosa ? "Cambia lo que quieras." : "Pega el enlace del producto y relleno lo que publique la tienda."}</DialogDescription>
      </DialogHeader>
      <form className="grid gap-3" onSubmit={(e) => { e.preventDefault(); void guardar(); }} onPaste={(e) => {
        // Pegar una imagen (captura, «Copiar imagen» del navegador) en cualquier parte del formulario la sube como foto
        const file = Array.from(e.clipboardData.files).find((x) => x.type.startsWith("image/"));
        if (file) { e.preventDefault(); void subirFoto(file); }
      }}>
        <Field label="Enlace">
          <div className="flex gap-2">
            <div className="relative flex-1">
              <Link2 className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input value={f.enlace} onChange={(e) => set("enlace")(e.target.value)} maxLength={2000} type="url" inputMode="url" className="pl-8"
                placeholder="https://…" onPaste={(e) => { const t = e.clipboardData.getData("text"); if (!cosa && t) setTimeout(() => void leer(t), 0); }} />
            </div>
            <Button type="button" variant="outline" disabled={leyendo || !/^https?:\/\//i.test(f.enlace.trim())} onClick={() => void leer()}>
              {leyendo ? <Loader2 className="animate-spin" /> : <Wand2 />} Rellenar
            </Button>
          </div>
        </Field>
        {aviso && <p className="text-xs text-muted-foreground">{aviso}</p>}
        <div className="grid gap-3 sm:grid-cols-[120px_1fr]">
          <div className="mx-auto grid w-28 content-start gap-2 sm:w-full">
            <div className="relative">
              {f.imagen
                ? <Miniatura key={f.imagen} cosa={{ imagen: f.imagen, nombre: f.nombre }} />
                : <button type="button" onClick={elegirFoto} disabled={subiendo}
                    className="flex aspect-square w-full flex-col items-center justify-center gap-1 rounded-lg border border-dashed bg-muted text-xs text-muted-foreground transition-colors hover:bg-muted/70 hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none">
                    <ImagePlus className="size-7" /><span>Añadir foto</span>
                  </button>}
              {subiendo && <div className="absolute inset-0 grid place-items-center rounded-lg bg-background/70" role="status" aria-label="Subiendo foto"><Loader2 className="size-6 animate-spin" /></div>}
              {f.imagen && !subiendo && <button type="button" onClick={() => set("imagen")("")} aria-label="Quitar imagen" className="absolute top-1 right-1 grid size-6 place-items-center rounded-full bg-black/60 text-white"><X className="size-3.5" /></button>}
            </div>
            <Button type="button" variant="outline" size="sm" onClick={elegirFoto} disabled={subiendo}>
              {subiendo ? <Loader2 className="animate-spin" /> : <ImagePlus />} {f.imagen ? "Cambiar foto" : "Subir foto"}
            </Button>
            <input ref={fotoInput} type="file" accept={FOTO_TIPOS} hidden data-testid="compras-foto" aria-label="Foto de la cosa"
              onChange={(e) => { const file = e.target.files?.[0]; e.target.value = ""; if (file) void subirFoto(file); }} />
            {fotoError && <p role="alert" className="text-xs text-destructive">{fotoError}</p>}
          </div>
          <div className="grid content-start gap-3">
            <TextField label="Qué es" value={f.nombre} onChange={set("nombre")} maxLength={300} required placeholder="Botas tácticas, sofá de 3 plazas…" />
            <Field label="Carpeta">
              <select className={selectClass} value={f.carpeta_id} onChange={(e) => set("carpeta_id")(e.target.value)} required>{opcionesCarpeta(carpetas)}</select>
            </Field>
          </div>
        </div>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          <TextField label="Precio (unidad)" value={f.precio} onChange={set("precio")} inputMode="decimal" placeholder="0,00" pattern="[0-9]+([.,][0-9]{1,2})?" />
          <TextField label="Moneda" value={f.moneda} onChange={set("moneda")} maxLength={3} pattern="[A-Za-z]{3}" />
          <TextField label="Cantidad" value={f.cantidad} onChange={set("cantidad")} type="number" min={1} max={999} inputMode="numeric" />
          <Field label="Prioridad">
            <select className={selectClass} value={f.prioridad} onChange={(e) => set("prioridad")(e.target.value)}>{PRIORIDADES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select>
          </Field>
        </div>
        <div className="grid grid-cols-2 gap-2">
          <TextField label="Talla, color o modelo" value={f.variante} onChange={set("variante")} maxLength={120} placeholder="M, negro…" />
          <TextField label="Tienda" value={f.tienda} onChange={set("tienda")} maxLength={120} />
        </div>
        {cosa && (
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
            <Field label="Estado">
              <select className={selectClass} value={f.estado} onChange={(e) => set("estado")(e.target.value)}>{ESTADOS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select>
            </Field>
            {f.estado === "comprado" && <>
              <TextField label="Pagado (total)" value={f.pagado} onChange={set("pagado")} inputMode="decimal" placeholder="Lo que costó" pattern="[0-9]+([.,][0-9]{1,2})?" />
              <TextField label="Comprado el" value={f.comprado_el || (cosa.estado === "comprado" ? "" : hoy())} onChange={set("comprado_el")} type="date" />
            </>}
          </div>
        )}
        <Field label="Notas"><Textarea value={f.nota} onChange={(e) => set("nota")(e.target.value)} maxLength={4000} rows={2} placeholder="Para qué, alternativas, esperar a rebajas…" /></Field>
        {a.ErrorBox}
        <div className="flex flex-wrap items-center gap-2">
          <Button type="submit" disabled={a.busy || leyendo || subiendo || !f.nombre.trim() || !f.carpeta_id}>{cosa ? "Guardar" : "Añadir"}</Button>
          <Button type="button" variant="ghost" onClick={onClose}>Cancelar</Button>
          <span className="flex-1" />
          {cosa && (borrar
            ? <Button type="button" variant="destructive" disabled={a.busy} onClick={() => void a.run(async () => { await api(`${API}/cosas/${cosa.id}`, { method: "DELETE" }); onClose(); onDone({ ...cosa, id: -1 }, null); })}>Sí, borrar</Button>
            : <Button type="button" variant="ghost" onClick={() => setBorrar(true)}><Trash2 /> Borrar</Button>)}
        </div>
      </form>
    </DialogContent>
  );
}

// ---------- tarjetas ----------

function Tarjeta({ cosa, ruta, onOpen, onEstado, busy }: {
  cosa: Cosa; ruta: string | null; onOpen: () => void; onEstado: (e: Estado) => void; busy: boolean;
}) {
  const pendiente = cosa.estado === "pendiente";
  return (
    <li draggable onDragStart={(e) => { e.dataTransfer.setData("application/x-compras", `cosa:${cosa.id}`); e.dataTransfer.effectAllowed = "move"; }}
      className={cn("group grid content-start gap-2 rounded-xl border bg-card p-2", !pendiente && "opacity-75")}>
      <button type="button" onClick={onOpen} className="relative rounded-lg text-left focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none" aria-label={`Abrir ${cosa.nombre}`}>
        <Miniatura cosa={cosa} />
        {cosa.prioridad === "alta" && pendiente && <span className="absolute top-1.5 left-1.5 rounded-md bg-red-600 px-1.5 py-0.5 text-[11px] font-medium text-white">La quiero ya</span>}
        {cosa.estado === "comprado" && <span className="absolute top-1.5 left-1.5 flex items-center gap-1 rounded-md bg-emerald-600 px-1.5 py-0.5 text-[11px] font-medium text-white"><Check className="size-3" /> Comprado</span>}
      </button>
      <div className="grid min-w-0 gap-0.5 px-0.5">
        <p className="line-clamp-2 text-sm leading-snug font-medium" title={cosa.nombre}>{cosa.nombre}</p>
        <p className="truncate text-xs text-muted-foreground">
          {[cosa.variante, cosa.cantidad > 1 && `×${cosa.cantidad}`, cosa.tienda].filter(Boolean).join(" · ") || " "}
        </p>
        {ruta && <p className="truncate text-[11px] text-muted-foreground/80">{ruta}</p>}
        <div className="mt-1 flex items-center gap-1">
          <span className="flex-1 text-sm font-semibold tabular-nums">
            {cosa.estado === "comprado" && cosa.pagado != null ? dinero(cosa.pagado, cosa.moneda)
              : cosa.total != null ? dinero(cosa.total, cosa.moneda) : <span className="font-normal text-muted-foreground">Sin precio</span>}
          </span>
          {cosa.enlace && (
            <a href={cosa.enlace} target="_blank" rel="noopener noreferrer nofollow" aria-label={`Ver ${cosa.nombre} en la tienda`}
              className="grid size-7 place-items-center rounded-md text-muted-foreground hover:bg-muted hover:text-foreground"><ExternalLink className="size-3.5" /></a>
          )}
          {pendiente
            ? <Button size="icon-sm" variant="outline" disabled={busy} onClick={() => onEstado("comprado")} aria-label={`Marcar ${cosa.nombre} como comprado`} title="Ya lo he comprado"><Check /></Button>
            : <Button size="icon-sm" variant="ghost" disabled={busy} onClick={() => onEstado("pendiente")} aria-label={`Volver a pendiente ${cosa.nombre}`} title="Volver a pendiente"><Undo2 /></Button>}
        </div>
      </div>
    </li>
  );
}

// ---------- página ----------

export default function ComprasPage() {
  const { inst } = usePanel();
  const datos = useApi<Datos>(API);
  const [elegida, setSel] = useState<number | null>(null);
  const [abiertas, setAbiertas] = useState<Set<number>>(new Set());
  const [estado, setEstado] = useState<Estado>("pendiente");
  const [orden, setOrden] = useState<Orden>("prioridad");
  const [subcarpetas, setSubcarpetas] = useState(true);
  const [carpetaDlg, setCarpetaDlg] = useState<{ carpeta: Carpeta | null; padre: number | null } | null>(null);
  const [cosaDlg, setCosaDlg] = useState<{ cosa: Cosa | null } | null>(null);
  const [verArbol, setVerArbol] = useState(false);
  const [comprada, setComprada] = useState<Cosa | null>(null);
  const a = useAct(datos.reload);
  const estiloActivo = !!inst?.modulos.find((m) => m.id === "estilo")?.activo;

  const carpetas = useMemo(() => datos.data?.carpetas ?? [], [datos.data]);
  const cosas = useMemo(() => datos.data?.cosas ?? [], [datos.data]);
  const porId = useMemo(() => new Map(carpetas.map((c) => [c.id, c])), [carpetas]);
  // Si la carpeta elegida desaparece (borrada o movida por Jarvis), se ve «Todo»
  const sel = elegida != null && porId.has(elegida) ? elegida : null;
  const actual = sel != null ? porId.get(sel) ?? null : null;

  // Al elegir una carpeta se abren sus padres en el árbol
  const elegir = (id: number | null) => {
    setSel(id);
    setVerArbol(false);
    if (id == null) return;
    setAbiertas((s) => {
      const n = new Set(s);
      for (let p = porId.get(id)?.padre_id ?? null; p != null; p = porId.get(p)?.padre_id ?? null) n.add(p);
      return n;
    });
  };
  const toggle = (id: number) => setAbiertas((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });

  const dentro = useMemo(() => {
    if (sel == null) return null;
    const ids = new Set([sel]);
    if (subcarpetas) for (const c of carpetas) if (c.padre_id != null && ids.has(c.padre_id)) ids.add(c.id);
    return ids;
  }, [sel, subcarpetas, carpetas]);
  const enCarpeta = useMemo(() => cosas.filter((c) => !dentro || dentro.has(c.carpeta_id)), [cosas, dentro]);
  const cuenta = (e: Estado) => enCarpeta.filter((c) => c.estado === e).length;
  const visibles = useMemo(() => {
    const precio = (c: Cosa) => c.total ?? (orden === "precio-asc" ? Infinity : -Infinity);
    return enCarpeta.filter((c) => c.estado === estado).sort((x, y) => {
      if (orden === "precio-asc") return precio(x) - precio(y);
      if (orden === "precio-desc") return precio(y) - precio(x);
      if (orden === "recientes") return (y.estado === "comprado" ? (y.comprado_el ?? "").localeCompare(x.comprado_el ?? "") : 0) || y.id - x.id;
      return ORDEN_PRIO[x.prioridad] - ORDEN_PRIO[y.prioridad] || x.posicion - y.posicion || x.id - y.id;
    });
  }, [enCarpeta, estado, orden]);

  const totalGlobal = useMemo(() => {
    const t: Record<string, number> = {};
    for (const c of carpetas) if (c.padre_id == null) for (const [m, v] of Object.entries(c.total_pendiente)) t[m] = (t[m] ?? 0) + v;
    return t;
  }, [carpetas]);
  const resumen = actual ?? { pendientes: cuenta("pendiente"), sin_precio: cosas.filter((c) => c.estado === "pendiente" && c.total == null).length, total_pendiente: totalGlobal };

  const cambiarEstado = (c: Cosa, e: Estado) => a.run(async () => {
    const r = await api<Cosa>(`${API}/cosas/${c.id}`, { method: "PATCH", body: JSON.stringify({ estado: e }) });
    setComprada(e === "comprado" ? r : null);
  });
  const soltar = (destino: number, tipo: "cosa" | "carpeta", id: number) => {
    if (tipo === "carpeta" && id === destino) return;
    void a.run(() => api(tipo === "cosa" ? `${API}/cosas/${id}` : `${API}/carpetas/${id}`, {
      method: "PATCH", body: JSON.stringify(tipo === "cosa" ? { carpeta_id: destino } : { padre_id: destino }),
    }));
  };
  const apuntarEnEstilo = (c: Cosa) => a.run(async () => {
    const importe = c.pagado ?? c.total;
    const nota = [c.tienda, importe != null && dinero(importe, c.moneda), c.variante, c.enlace].filter(Boolean).join(" · ");
    await post("/me/lifestyle", { tipo: "compra", titulo: c.nombre.slice(0, 200), dia: c.comprado_el ?? hoy(), nota });
    setComprada(null);
  });

  const arbol = (
    <Card className="lg:sticky lg:top-4">
      <CardContent className="grid gap-2">
        <div className="flex items-center gap-2">
          <h2 className="flex-1 text-sm font-medium">Carpetas</h2>
          <Button size="sm" variant="ghost" onClick={() => setCarpetaDlg({ carpeta: null, padre: null })}><FolderPlus /> Nueva</Button>
        </div>
        {carpetas.length === 0
          ? <p className="text-sm text-muted-foreground">Aún no tienes carpetas.</p>
          : <Arbol carpetas={carpetas} sel={sel} onSel={elegir} abiertas={abiertas} toggle={toggle} onEditar={(c) => setCarpetaDlg({ carpeta: c, padre: null })} onSoltar={soltar} total={totalGlobal} />}
        {carpetas.length > 0 && <p className="hidden text-[11px] text-muted-foreground lg:block">Arrastra una cosa o una carpeta encima de otra para moverla.</p>}
      </CardContent>
    </Card>
  );

  return (
    <>
      <AreaHeader href="/compras/" title="Compras" summary="Lo que quieres comprar, ordenado en carpetas." cifra={datos.data ? { valor: String(cosas.filter((x) => x.estado === "pendiente").length), etiqueta: "por comprar" } : null} />
      {datos.error && <ErrorState message={datos.error} />}
      {!datos.data && !datos.error && <Loading rows={4} />}
      {datos.data && carpetas.length === 0 && (
        <Card><CardContent className="grid justify-items-start gap-3">
          <Empty message="Crea una carpeta para empezar: Ropa, Muebles, una afición… Dentro puedes hacer subcarpetas (Ropa → Gym, Outfit verano)." />
          <Button onClick={() => setCarpetaDlg({ carpeta: null, padre: null })}><FolderPlus /> Crear la primera carpeta</Button>
        </CardContent></Card>
      )}
      {datos.data && carpetas.length > 0 && (
        <div className="grid gap-4 lg:grid-cols-[minmax(220px,280px)_1fr] lg:items-start">
          <div className="hidden lg:block">{arbol}</div>
          <div className="grid min-w-0 gap-4">
            <div className="flex flex-wrap items-center gap-2">
              <Button variant="outline" className="lg:hidden" onClick={() => setVerArbol((v) => !v)} aria-expanded={verArbol}>
                <Folder /> {actual ? actual.nombre : "Todo"} {verArbol ? <ChevronDown /> : <ChevronRight />}
              </Button>
              <div className="hidden min-w-0 flex-1 lg:block">
                <h2 className="truncate text-base font-semibold">{actual ? <>{actual.icono && `${actual.icono} `}{actual.ruta.join(" / ")}</> : "Todo"}</h2>
              </div>
              <span className="flex-1 lg:hidden" />
              {actual && <Button size="sm" variant="ghost" onClick={() => setCarpetaDlg({ carpeta: null, padre: actual.id })}><FolderPlus /> Subcarpeta</Button>}
              <Button onClick={() => setCosaDlg({ cosa: null })}><Plus /> Añadir</Button>
            </div>
            {verArbol && <div className="lg:hidden">{arbol}</div>}

            <Card size="sm"><CardContent className="flex flex-wrap items-baseline gap-x-4 gap-y-1">
              <span className="text-2xl font-semibold tabular-nums">{totales(resumen.total_pendiente) || dinero(0)}</span>
              <span className="text-sm text-muted-foreground">
                pendiente en {resumen.pendientes} cosa{resumen.pendientes === 1 ? "" : "s"}
                {resumen.sin_precio > 0 && ` · ${resumen.sin_precio} sin precio (el total se queda corto)`}
              </span>
            </CardContent></Card>

            {comprada && (
              <div role="status" className="flex flex-wrap items-center gap-2 rounded-lg border bg-muted/40 px-3 py-2 text-sm">
                <Check className="size-4 text-emerald-600" />
                <span className="flex-1">«{comprada.nombre}» pasa a Comprado.</span>
                {estiloActivo && <Button size="sm" variant="outline" disabled={a.busy} onClick={() => void apuntarEnEstilo(comprada)}>Apuntar en Estilo de vida (garantía)</Button>}
                <Button size="sm" variant="ghost" onClick={() => { setCosaDlg({ cosa: comprada }); setComprada(null); }}>Poner lo que pagué</Button>
                <Button size="icon-sm" variant="ghost" aria-label="Cerrar" onClick={() => setComprada(null)}><X /></Button>
              </div>
            )}
            {a.ErrorBox}

            <div className="flex flex-wrap items-center gap-1.5">
              <div role="group" aria-label="Estado" className="flex flex-wrap gap-1.5">
                {ESTADOS.map(([k, l]) => (
                  <Button key={k} size="sm" variant={estado === k ? "default" : "outline"} aria-pressed={estado === k} onClick={() => setEstado(k)}>
                    {l}<span className="tabular-nums opacity-70">{cuenta(k)}</span>
                  </Button>
                ))}
              </div>
              <span className="flex-1" />
              {actual && actual.subcarpetas > 0 && (
                <label className="flex items-center gap-1.5 text-xs text-muted-foreground">
                  <input type="checkbox" checked={subcarpetas} onChange={(e) => setSubcarpetas(e.target.checked)} className="size-3.5 accent-primary" /> Con subcarpetas
                </label>
              )}
              <select aria-label="Ordenar" className={selectClass} value={orden} onChange={(e) => setOrden(e.target.value as Orden)}>
                {ORDENES.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
              </select>
            </div>

            {visibles.length === 0
              ? <p className="py-6 text-center text-sm text-muted-foreground">
                  {estado === "pendiente" ? "Nada pendiente aquí. Pulsa «Añadir» para apuntar algo." : estado === "comprado" ? "Aún no has comprado nada de aquí." : "Nada descartado."}
                </p>
              : <ul aria-label="Cosas" className="grid grid-cols-2 gap-3 sm:grid-cols-[repeat(auto-fill,minmax(170px,1fr))]">
                  {visibles.map((c) => {
                    const ruta = c.carpeta_id !== sel ? porId.get(c.carpeta_id)?.ruta.join(" / ") ?? null : null;
                    return <Tarjeta key={c.id} cosa={c} ruta={ruta} busy={a.busy} onOpen={() => setCosaDlg({ cosa: c })} onEstado={(e) => void cambiarEstado(c, e)} />;
                  })}
                </ul>}
          </div>
        </div>
      )}

      <Dialog open={carpetaDlg != null} onOpenChange={(o) => { if (!o) setCarpetaDlg(null); }}>
        {carpetaDlg && <CarpetaDialog key={`${carpetaDlg.carpeta?.id ?? "nueva"}-${carpetaDlg.padre}`} carpetas={carpetas} carpeta={carpetaDlg.carpeta} padre={carpetaDlg.padre}
          onClose={() => setCarpetaDlg(null)}
          onDone={(c, borrada) => {
            setCarpetaDlg(null);
            datos.reload();
            if (c?.padre_id != null) setAbiertas((s) => new Set(s).add(c.padre_id!));
            if (c && !carpetaDlg.carpeta) elegir(c.id);
            if (borrada && sel === carpetaDlg.carpeta?.id) setSel(null);
          }} />}
      </Dialog>
      <Dialog open={cosaDlg != null} onOpenChange={(o) => { if (!o) setCosaDlg(null); }}>
        {cosaDlg && <CosaDialog key={cosaDlg.cosa?.id ?? "nueva"} carpetas={carpetas} cosa={cosaDlg.cosa} carpetaInicial={sel}
          onClose={() => setCosaDlg(null)}
          onDone={(c, antes) => {
            setCosaDlg(null);
            datos.reload();
            if (c.id > 0 && c.estado === "comprado" && antes !== "comprado") setComprada(c);
          }} />}
      </Dialog>
    </>
  );
}
