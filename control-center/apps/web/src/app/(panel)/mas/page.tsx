"use client";

import { useEffect } from "react";
import { useRouter } from "next/navigation";

/** «Más» pasó a llamarse «Áreas»: los enlaces y marcadores antiguos siguen llevando al mismo sitio. */
export default function Mas() {
  const router = useRouter();
  useEffect(() => { router.replace("/areas/"); }, [router]);
  return null;
}
