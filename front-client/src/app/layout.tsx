import type { Metadata, Viewport } from "next";
import { DM_Sans, Outfit } from "next/font/google";
import { FenetreChat } from "@/components/chat/fenetre-chat";
import { Session } from "@/components/session";
import "./globals.css";

const dmSans = DM_Sans({ variable: "--font-dm-sans", subsets: ["latin"] });
const outfit = Outfit({ variable: "--font-outfit", subsets: ["latin"], weight: ["500", "600", "700", "800"] });

export const metadata: Metadata = {
  title: "Aoun Auto",
  description: "Réservez votre lavage, detailing ou mécanique rapide chez Aoun Auto, et suivez votre voiture.",
  // Ouverte depuis l'écran d'accueil de l'iPhone, l'appli s'affiche sans la barre de Safari (et peut recevoir les notifications).
  appleWebApp: { capable: true, title: "Aoun Auto", statusBarStyle: "black-translucent" },
};

export const viewport: Viewport = { themeColor: "#0b0c0e", width: "device-width", initialScale: 1, viewportFit: "cover" };

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="fr" className={`${dmSans.variable} ${outfit.variable}`} suppressHydrationWarning>
      <head>
        {/* Avant le premier affichage : un client déjà connecté ne voit pas passer la page publique. */}
        <script dangerouslySetInnerHTML={{ __html: `try{if(localStorage.getItem("aa_jeton"))document.documentElement.dataset.session="1"}catch{}` }} />
      </head>
      <body className="min-h-dvh antialiased">
        <Session>
          {children}
          <FenetreChat />
        </Session>
      </body>
    </html>
  );
}
