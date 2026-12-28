import type { Metadata, Viewport } from "next";
import { DM_Sans, Outfit } from "next/font/google";
import { Session } from "@/components/session";
import { FournisseurMarque } from "@/components/marque";
import { lireMarque, styleMarque } from "@/lib/marque";
import { connection } from "next/server";
import "./globals.css";

const dmSans = DM_Sans({ variable: "--font-dm-sans", subsets: ["latin"] });
const outfit = Outfit({ variable: "--font-outfit", subsets: ["latin"], weight: ["500", "600", "700", "800"] });

export async function generateMetadata(): Promise<Metadata> {
  await connection(); // nom et icône du garage lus à la demande, pas figés à la construction
  const { nom, identite } = await lireMarque();
  const origine = identite.aounAuto && !identite.images.icone;
  return {
    title: { default: nom, template: `%s · ${nom}` },
    description: `Prenez soin de votre voiture chez ${nom} et suivez-la depuis votre téléphone.`,
    icons: origine ? { icon: "/logo/aoun-auto-icone.svg", apple: "/logo/apple-icon.png" } : { icon: "/api/garage/icone", apple: "/api/garage/icone" },
    // Ouverte depuis l'écran d'accueil de l'iPhone, l'appli s'affiche sans la barre de Safari (et peut recevoir les notifications).
    appleWebApp: { capable: true, title: nom, statusBarStyle: "black-translucent" },
  };
}

export const viewport: Viewport = { themeColor: "#0b0c0e", width: "device-width", initialScale: 1, viewportFit: "cover" };

export default async function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  await connection();
  const marque = await lireMarque();
  return (
    <html lang="fr" className={`${dmSans.variable} ${outfit.variable}`} style={styleMarque(marque.identite)}>
      <body className="min-h-dvh antialiased">
        <FournisseurMarque marque={marque}><Session>{children}</Session></FournisseurMarque>
      </body>
    </html>
  );
}
