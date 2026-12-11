"use client";

import { forwardRef, useEffect, useImperativeHandle, useRef, useState } from "react";
import { ArrowUp, AtSign, Loader2, Mic, Paperclip, Plus, Square } from "lucide-react";
import { cn } from "cn";
import { upload } from "@/lib/api";
import { DropdownMenu, DropdownMenuContent, DropdownMenuGroup, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import type { Subagente } from "./datos";
import { AttachmentChips, DropOverlay, MAX_FILES, pasteFiles, useAttachments } from "../attachments";

export type CompositorRef = { focus: () => void; setTexto: (t: string) => void };

type Props = {
  placeholder: string;
  ocupada: boolean;
  /** Devuelve true si se envió (entonces se vacía el cuadro). */
  onEnviar: (texto: string, archivos: File[]) => Promise<boolean>;
  onParar: () => void;
  onError: (msg: string) => void;
  compacta?: boolean;
  onFocus?: () => void;
  /** Chat único: activa el botón «+» (adjuntar y mencionar) y las sugerencias al escribir «@». */
  subagentes?: Subagente[];
};

/** Dictado: graba con el micro y lo transcribe el Whisper local (/voice/transcribe). */
function useVoz(añadir: (t: string) => void, onError: (m: string) => void) {
  const rec = useRef<MediaRecorder | null>(null);
  const [estado, setEstado] = useState<"idle" | "recording" | "transcribing">("idle");
  const alternar = async () => {
    if (estado === "recording") {
      rec.current?.stop();
      return;
    }
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const trozos: Blob[] = [];
      const r = new MediaRecorder(stream);
      rec.current = r;
      r.ondataavailable = (e) => trozos.push(e.data);
      r.onstop = async () => {
        stream.getTracks().forEach((t) => t.stop());
        setEstado("transcribing");
        try {
          añadir((await upload<{ text: string }>("/voice/transcribe", new Blob(trozos, { type: r.mimeType }))).text);
        } catch (e) {
          onError(e instanceof Error ? e.message : String(e));
        } finally {
          setEstado("idle");
        }
      };
      r.start();
      setEstado("recording");
    } catch {
      onError("No se pudo usar el micrófono: revisa el permiso.");
    }
  };
  return { estado, alternar };
}

export const Compositor = forwardRef<CompositorRef, Props>(function Compositor({ placeholder, ocupada, onEnviar, onParar, onError, compacta, onFocus, subagentes }, ref) {
  const [texto, setTexto] = useState("");
  const [enviando, setEnviando] = useState(false);
  const area = useRef<HTMLTextAreaElement>(null);
  const att = useAttachments(onError);
  const unico = subagentes !== undefined;
  const archivos = useRef<HTMLInputElement>(null);
  const [cursor, setCursor] = useState(0);
  const [sel, setSel] = useState(0);
  const [cerrada, setCerrada] = useState<string | null>(null);
  const voz = useVoz((t) => setTexto((x) => [x.trim(), t].filter(Boolean).join(" ")), onError);
  useImperativeHandle(ref, () => ({ focus: () => area.current?.focus(), setTexto }), []);

  // Crece con el texto hasta un tope; luego hace scroll
  useEffect(() => {
    const el = area.current;
    if (!el) return;
    el.style.height = "auto";
    el.style.height = `${Math.min(el.scrollHeight, compacta ? 120 : 240)}px`;
  }, [texto, compacta]);

  const enviar = async () => {
    const t = texto.trim();
    if ((!t && att.files.length === 0) || enviando || ocupada) return;
    setEnviando(true);
    try {
      if (await onEnviar(t, att.files)) {
        setTexto("");
        att.clear();
      }
    } finally {
      setEnviando(false);
    }
  };

  // «@» al comienzo de una palabra: sugiere asistentes según lo escrito después
  const arroba = unico ? /(^|\s)@([\p{L}]*)$/u.exec(texto.slice(0, cursor)) : null;
  const filtro = arroba ? arroba[2].toLowerCase() : "";
  const inicioArroba = arroba ? cursor - arroba[2].length - 1 : -1;
  const sugeridos = arroba ? (subagentes ?? []).filter((x) => !filtro || x.clave.startsWith(filtro) || x.nombre.toLowerCase().includes(filtro)) : [];
  const claveCierre = `${inicioArroba}:${filtro}`;
  const abiertaSug = sugeridos.length > 0 && cerrada !== claveCierre;
  const activa = Math.min(sel, Math.max(sugeridos.length - 1, 0));

  const insertar = (clave: string, desde?: number) => {
    const el = area.current;
    const ini = desde ?? el?.selectionStart ?? texto.length;
    const fin = desde !== undefined ? cursor : el?.selectionEnd ?? ini;
    const previo = texto.slice(0, ini);
    const pre = previo && !/\s$/.test(previo) ? " " : "";
    const ins = `${pre}@${clave} `;
    const nuevo = previo + ins + texto.slice(fin);
    const pos = previo.length + ins.length;
    setTexto(nuevo);
    setCursor(pos);
    requestAnimationFrame(() => { el?.focus(); el?.setSelectionRange(pos, pos); });
  };

  const vacio = !texto.trim() && att.files.length === 0;
  const icono = "grid size-9 shrink-0 place-items-center rounded-full text-muted-foreground transition-colors hover:bg-muted hover:text-foreground disabled:pointer-events-none disabled:opacity-40";
  return (
    <form
      className={cn("relative rounded-3xl", compacta ? "px-1 py-1" : "border border-border bg-background px-3 pt-2.5 pb-2 shadow-sm transition-shadow focus-within:border-ring/60 focus-within:shadow-md")}
      {...att.dropProps(false)}
      onSubmit={(e) => {
        e.preventDefault();
        void enviar();
      }}
    >
      {abiertaSug && (
        <ul id="sugerencias-arroba" role="listbox" aria-label="Mencionar a un asistente" className="absolute bottom-full left-0 z-40 mb-2 max-h-64 w-72 max-w-full overflow-y-auto rounded-xl border border-border bg-popover p-1 shadow-lg">
          {sugeridos.map((x, i) => (
            <li key={x.clave} id={`sug-${x.clave}`} role="option" aria-selected={i === activa}>
              <button type="button" tabIndex={-1} onMouseDown={(e) => e.preventDefault()} onClick={() => insertar(x.clave, inicioArroba)}
                className={cn("flex min-h-11 w-full items-start gap-2 rounded-lg px-2 py-1.5 text-left text-sm lg:min-h-9", i === activa ? "bg-muted" : "hover:bg-muted")}>
                <AtSign className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
                <span className="min-w-0 leading-tight"><span className="block">{x.nombre} <span className="text-xs text-muted-foreground">@{x.clave}</span></span><span className="block truncate text-xs text-muted-foreground">{x.descripcion}</span></span>
              </button>
            </li>
          ))}
        </ul>
      )}
      <DropOverlay a={att} />
      <div className={cn(att.files.length > 0 && "px-1 pt-1")}><AttachmentChips a={att} disabled={enviando} /></div>
      <div className={cn("flex gap-1", compacta ? "items-end" : "flex-col")}>
        <textarea
          ref={area}
          value={texto}
          onChange={(e) => { setTexto(e.target.value); setCursor(e.target.selectionStart); setSel(0); }}
          onSelect={(e) => setCursor(e.currentTarget.selectionStart)}
          {...(unico ? { role: "combobox", "aria-expanded": abiertaSug, "aria-controls": "sugerencias-arroba", "aria-autocomplete": "list" as const, "aria-activedescendant": abiertaSug ? `sug-${sugeridos[activa].clave}` : undefined } : {})}
          onFocus={onFocus}
          onPaste={pasteFiles(att)}
          onKeyDown={(e) => {
            if (abiertaSug && !e.nativeEvent.isComposing) {
              if (e.key === "ArrowDown" || e.key === "ArrowUp") {
                e.preventDefault();
                setSel((activa + (e.key === "ArrowDown" ? 1 : sugeridos.length - 1)) % sugeridos.length);
                return;
              }
              if (e.key === "Enter" || e.key === "Tab") {
                e.preventDefault();
                insertar(sugeridos[activa].clave, inicioArroba);
                return;
              }
              if (e.key === "Escape") {
                e.preventDefault();
                e.stopPropagation();
                setCerrada(claveCierre);
                return;
              }
            }
            if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) {
              e.preventDefault();
              void enviar();
            }
          }}
          rows={1}
          maxLength={20000}
          placeholder={placeholder}
          aria-label={placeholder}
          className={cn("min-w-0 flex-1 resize-none bg-transparent text-sm leading-6 outline-none placeholder:text-muted-foreground", compacta ? "self-center px-2 py-1.5" : "px-1.5 py-1")}
        />
        <div className={cn("flex items-center gap-0.5", !compacta && "justify-between")}>
          <div className="flex items-center gap-0.5">
            {unico ? (
              <>
                <input ref={archivos} type="file" multiple tabIndex={-1} aria-hidden className="sr-only" disabled={att.files.length >= MAX_FILES} onChange={(e) => { att.add(e.target.files); e.target.value = ""; }} />
                <DropdownMenu>
                  <DropdownMenuTrigger aria-label="Adjuntar o mencionar" title="Adjuntar archivos o mencionar a un asistente" className={cn(icono, "size-11 lg:size-9")}>
                    <Plus className="size-5 lg:size-4" />
                  </DropdownMenuTrigger>
                  <DropdownMenuContent side="top" align="start" className="w-72 max-w-[calc(100vw-1.5rem)]">
                    <DropdownMenuItem className="min-h-11 lg:min-h-8" disabled={att.files.length >= MAX_FILES} onClick={() => archivos.current?.click()}>
                      <Paperclip /> Adjuntar archivos
                    </DropdownMenuItem>
                    {(subagentes ?? []).length > 0 && (
                      <>
                        <DropdownMenuSeparator />
                        <DropdownMenuGroup>
                          <DropdownMenuLabel>Mencionar</DropdownMenuLabel>
                          {(subagentes ?? []).map((x) => (
                            <DropdownMenuItem key={x.clave} className="min-h-11 items-start lg:min-h-8" onClick={() => insertar(x.clave)}>
                              <AtSign className="mt-0.5" />
                              <span className="min-w-0 leading-tight"><span className="block">{x.nombre}</span><span className="block text-xs text-muted-foreground">{x.descripcion}</span></span>
                            </DropdownMenuItem>
                          ))}
                        </DropdownMenuGroup>
                      </>
                    )}
                  </DropdownMenuContent>
                </DropdownMenu>
              </>
            ) : (
            <label title="Adjuntar archivos (también puedes arrastrarlos o pegarlos)" className={cn(icono, "cursor-pointer has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-ring", att.files.length >= MAX_FILES && "pointer-events-none opacity-40")}>
                <Paperclip className="size-4" />
                <span className="sr-only">Adjuntar archivos</span>
                <input type="file" multiple className="sr-only" disabled={att.files.length >= MAX_FILES} onChange={(e) => { att.add(e.target.files); e.target.value = ""; }} />
              </label>
            )}
            <button type="button" className={cn(icono, voz.estado === "recording" && "bg-destructive/15 text-destructive hover:bg-destructive/20")} disabled={voz.estado === "transcribing"}
              aria-pressed={voz.estado === "recording"} aria-label={voz.estado === "recording" ? "Terminar de dictar" : voz.estado === "transcribing" ? "Transcribiendo" : "Dictar"}
              title={voz.estado === "recording" ? "Terminar de dictar" : "Dictar"} onClick={() => void voz.alternar()}>
              {voz.estado === "transcribing" ? <Loader2 className="size-4 animate-spin" /> : <Mic className="size-4" />}
            </button>
          </div>
          {ocupada ? (
            <button type="button" onClick={onParar} aria-label="Parar la respuesta" title="Parar" className="grid size-9 shrink-0 place-items-center rounded-full bg-foreground text-background hover:opacity-85">
              <Square className="size-3.5 fill-current" />
            </button>
          ) : (
            <button type="submit" disabled={vacio || enviando} aria-label="Enviar" title="Enviar (Intro)" className="grid size-9 shrink-0 place-items-center rounded-full bg-primary text-primary-foreground transition-opacity hover:opacity-90 disabled:bg-muted disabled:text-muted-foreground">
              {enviando ? <Loader2 className="size-4 animate-spin" /> : <ArrowUp className="size-4" />}
            </button>
          )}
        </div>
      </div>
    </form>
  );
});
