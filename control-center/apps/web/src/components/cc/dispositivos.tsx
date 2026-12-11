"use client";

import { useEffect, useState } from "react";
import { Globe, Laptop, Smartphone } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Empty, ErrorState, Loading } from "@/components/cc/states";
import { api, post } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { timeAgo } from "@/lib/format";

type Dispositivo = {
  id: number | string;
  tipo: "app" | "navegador";
  nombre: string;
  plataforma: "ios" | "macos" | "windows" | "";
  creada: string;
  ultimo_uso: string | null;
  caduca: string | null;
  actual: boolean;
};

type Codigo = { codigo: string; caduca_en: number };

function Icono({ d }: { d: Dispositivo }) {
  const c = "size-5 shrink-0 text-muted-foreground";
  if (d.tipo === "app" && d.plataforma === "ios") return <Smartphone className={c} aria-hidden />;
  if (d.tipo === "app" && (d.plataforma === "macos" || d.plataforma === "windows")) return <Laptop className={c} aria-hidden />;
  return <Globe className={c} aria-hidden />;
}

function mmss(s: number) {
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`;
}

/** Sesiones abiertas (navegadores y apps) y emparejamiento de apps nuevas con un código de un solo uso. */
export function Dispositivos() {
  const { data, error, loading, reload } = useApi<Dispositivo[]>("/auth/dispositivos");
  const [busy, setBusy] = useState(false);
  const [err, setErr] = useState<string | null>(null);
  const [codigo, setCodigo] = useState<Codigo | null>(null);
  const [resta, setResta] = useState(0);

  // Cuenta atrás del código; al llegar a 0 queda caducado
  useEffect(() => {
    if (!codigo) return;
    const fin = Date.now() + codigo.caduca_en * 1000;
    const tick = () => setResta(Math.max(0, Math.round((fin - Date.now()) / 1000)));
    tick();
    const t = setInterval(tick, 1000);
    return () => clearInterval(t);
  }, [codigo]);

  // Mientras el código está visible, recarga la lista a los 5 s para ver aparecer la app nueva
  const visible = codigo !== null && resta > 0;
  useEffect(() => {
    if (!visible) return;
    const t = setInterval(() => void reload(), 5000);
    return () => clearInterval(t);
  }, [visible, reload]);

  const pedirCodigo = async () => {
    setBusy(true);
    setErr(null);
    try {
      setCodigo(await post<Codigo>("/auth/app/codigo"));
    } catch (x) {
      setErr(x instanceof Error ? x.message : String(x));
    } finally {
      setBusy(false);
    }
  };

  const cerrar = async (d: Dispositivo) => {
    const msg = d.actual
      ? "Vas a cerrar ESTA sesión: saldrás del panel y tendrás que volver a entrar con tu usuario y contraseña. ¿Seguro?"
      : `¿Cerrar la sesión de «${d.nombre}»? Ese dispositivo tendrá que volver a entrar.`;
    if (!window.confirm(msg)) return;
    setBusy(true);
    setErr(null);
    try {
      await api(`/auth/dispositivos/${d.id}`, { method: "DELETE" });
      if (d.actual) window.location.reload();
      else await reload();
    } catch (x) {
      setErr(x instanceof Error ? x.message : String(x));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Card>
      <CardHeader><CardTitle>Dispositivos</CardTitle></CardHeader>
      <CardContent className="space-y-4 text-sm">
        <p className="text-xs text-muted-foreground">Las sesiones abiertas con tu cuenta, en navegadores y en la app de Personal OS.</p>
        {loading && !data && <Loading rows={2} />}
        {error && <ErrorState message={error} />}
        {data && data.length === 0 && <Empty message="No hay sesiones abiertas." />}
        {data && data.length > 0 && (
          <ul className="divide-y divide-border">
            {data.map((d) => (
              <li key={d.id} className="flex items-center gap-3 py-2">
                <Icono d={d} />
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-x-2">
                    <span className="truncate font-medium">{d.nombre || (d.tipo === "app" ? "App" : "Navegador")}</span>
                    {d.actual && <span className="rounded bg-muted px-1.5 py-0.5 text-xs">Esta sesión</span>}
                  </div>
                  <div className="text-xs text-muted-foreground">Último uso {timeAgo(d.ultimo_uso ?? d.creada)}</div>
                </div>
                <Button variant="outline" size="sm" className="min-h-11 min-w-11 sm:min-h-8" disabled={busy} onClick={() => void cerrar(d)}>Cerrar sesión</Button>
              </li>
            ))}
          </ul>
        )}

        <div className="space-y-3 border-t border-border pt-3">
          {!codigo && (
            <Button className="min-h-11 sm:min-h-9" disabled={busy} onClick={() => void pedirCodigo()}>Emparejar una app</Button>
          )}
          {codigo && (
            <div className="space-y-2 rounded-md border border-border p-3">
              <div className="text-xs text-muted-foreground">Dirección del panel</div>
              <div className="break-all font-mono text-sm">{typeof window !== "undefined" ? window.location.origin : ""}</div>
              <div className="text-xs text-muted-foreground">Código</div>
              <div className={`font-mono text-3xl font-semibold tracking-widest ${resta === 0 ? "text-muted-foreground line-through" : ""}`} aria-live="off">{codigo.codigo}</div>
              <p className="text-xs text-muted-foreground">En la app de Personal OS, pon la dirección de este panel y este código. Sirve una sola vez.</p>
              {resta > 0
                ? <p className="text-xs">Caduca en <span className="font-mono">{mmss(resta)}</span></p>
                : <p className="text-xs text-destructive">El código ha caducado.</p>}
              {resta === 0 && <Button className="min-h-11 sm:min-h-9" disabled={busy} onClick={() => void pedirCodigo()}>Pedir otro código</Button>}
            </div>
          )}
          {err && <ErrorState message={err} />}
        </div>
      </CardContent>
    </Card>
  );
}
