"use client";

import { useSyncExternalStore } from "react";

/** Pantalla dividida (≥ lg): el chat acoplado como columna a un lado de la página. Se recuerda en este navegador. */
export type Acople = "" | "izq" | "der";
const CLAVE = "pos.chat.acople";
const EVENTO = "cc:acople";

function leer(): Acople {
  try {
    const v = localStorage.getItem(CLAVE);
    return v === "izq" || v === "der" ? v : "";
  } catch {
    return "";
  }
}

export function fijarAcople(a: Acople) {
  try { localStorage.setItem(CLAVE, a); } catch { /* sin almacenamiento */ }
  window.dispatchEvent(new Event(EVENTO));
}

/** Alterna el acople: el primer uso lo deja a la izquierda (como en el diseño); después, recuerda el último lado. */
export function alternarAcople() {
  const ahora = leer();
  if (ahora) {
    try { localStorage.setItem(`${CLAVE}.ultimo`, ahora); } catch { /* nada */ }
    fijarAcople("");
  } else {
    fijarAcople((localStorage.getItem(`${CLAVE}.ultimo`) as Acople) || "izq");
  }
}

export function cambiarLado() {
  const n: Acople = leer() === "izq" ? "der" : "izq";
  try { localStorage.setItem(`${CLAVE}.ultimo`, n); } catch { /* nada */ }
  fijarAcople(n);
}

function suscribir(f: () => void) {
  window.addEventListener(EVENTO, f);
  window.addEventListener("storage", f);
  return () => { window.removeEventListener(EVENTO, f); window.removeEventListener("storage", f); };
}

/** Lado en el que está acoplado el chat ("" = flotante). En el servidor y en pantallas pequeñas siempre es "". */
export function useAcople(): Acople {
  const a = useSyncExternalStore(suscribir, leer, () => "" as Acople);
  const ancha = useSyncExternalStore(suscribirAncha, () => window.matchMedia("(min-width: 1024px)").matches, () => false);
  return ancha ? a : "";
}

function suscribirAncha(f: () => void) {
  const m = window.matchMedia("(min-width: 1024px)");
  m.addEventListener("change", f);
  return () => m.removeEventListener("change", f);
}
