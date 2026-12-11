"use client";
import { useEffect, useState } from "react";

/** Puente de los avisos a la app nativa: el aviso llega al panel instalado desde Safari (Web Push) y, si el
 *  dispositivo tiene «Abrir en la app», esta página abre la app con su enlace propio en la misma pantalla. */
function destino(): { app: string; panel: string } {
  const q = new URLSearchParams(window.location.search);
  const r = q.get("ruta") || "/bandeja/";
  const ruta = r.startsWith("/") && !r.startsWith("//") ? r : "/bandeja/";
  const aviso = (q.get("aviso") || "").replace(/\D/g, "");
  return { app: `personalos://abrir?ruta=${encodeURIComponent(ruta)}${aviso ? `&aviso=${aviso}` : ""}`, panel: ruta };
}

export default function AbrirAppPage() {
  const [d, setD] = useState<{ app: string; panel: string } | null>(null);
  useEffect(() => {
    const x = destino();
    setD(x);
    window.location.href = x.app;
  }, []);
  return (
    <main className="mx-auto flex min-h-dvh max-w-sm flex-col items-center justify-center gap-4 p-6 text-center text-sm">
      <p className="text-base font-medium">Abriendo la app…</p>
      <p className="text-muted-foreground">Si no se abre sola, tócala aquí. Si no tienes la app instalada, sigue en el panel.</p>
      {d && (
        <div className="flex w-full flex-col gap-2">
          <a href={d.app} className="flex min-h-11 items-center justify-center rounded-lg bg-primary px-4 font-medium text-primary-foreground">Abrir en la app</a>
          <a href={d.panel} className="flex min-h-11 items-center justify-center rounded-lg border border-border px-4">Seguir en el panel</a>
        </div>
      )}
    </main>
  );
}
