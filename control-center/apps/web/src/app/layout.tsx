import type { Metadata, Viewport } from "next";
import { Figtree, Geist_Mono, Libre_Franklin, Playfair_Display } from "next/font/google";
import "./globals.css";

const figtree = Figtree({ variable: "--font-figtree", subsets: ["latin"] });
// Solo la portada de Inicio usa estas dos: no se precargan en el resto de pantallas
const playfair = Playfair_Display({ variable: "--font-playfair", subsets: ["latin"], style: ["normal", "italic"], preload: false });
const franklin = Libre_Franklin({ variable: "--font-franklin", subsets: ["latin"], preload: false });
const geistMono = Geist_Mono({ variable: "--font-geist-mono", subsets: ["latin"] });

export const metadata: Metadata = {
  title: "Personal OS",
  description: "Tu asistente personal, en tu PC",
  robots: { index: false, follow: false },
  manifest: "/manifest.webmanifest",
  applicationName: "Personal OS",
  appleWebApp: { capable: true, title: "Personal OS", statusBarStyle: "black-translucent" },
  icons: {
    icon: [{ url: "/icons/logo.svg", type: "image/svg+xml" }, { url: "/icons/icon-192.png", sizes: "192x192", type: "image/png" }],
    apple: "/icons/icon-180.png",
  },
};

export const viewport: Viewport = {
  themeColor: [
    { media: "(prefers-color-scheme: light)", color: "#F7F4EF" },
    { media: "(prefers-color-scheme: dark)", color: "#161513" },
  ],
  colorScheme: "light dark",
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="es" className={`${figtree.variable} ${geistMono.variable} ${playfair.variable} ${franklin.variable} h-full antialiased`}>
      <body className="min-h-full bg-background text-foreground">{children}</body>
    </html>
  );
}
