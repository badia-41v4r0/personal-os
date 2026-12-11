"use client";

import { AreaHeader } from "@/components/cc/pagina";
import { Pestanas } from "@/components/cc/subnav";
import { CONOCIMIENTO_TABS } from "@/components/cc/nav";
import { usePathname } from "next/navigation";

export default function ConocimientoLayout({ children }: { children: React.ReactNode }) {
  const path = usePathname();
  const sobreTi = path.includes("/sobre-ti");
  return (
    <>
      {!sobreTi && <AreaHeader href="/conocimiento/" title="Conocimiento" summary="Tu vault: notas, resúmenes y lo que tu asistente guarda." />}
      <Pestanas items={CONOCIMIENTO_TABS} label="Secciones de Conocimiento" />
      {children}
    </>
  );
}
