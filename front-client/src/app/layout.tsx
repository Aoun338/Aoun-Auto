import type { Metadata, Viewport } from "next";
import { DM_Sans, Outfit } from "next/font/google";
import { Session } from "@/components/session";
import "./globals.css";

const dmSans = DM_Sans({ variable: "--font-dm-sans", subsets: ["latin"] });
const outfit = Outfit({ variable: "--font-outfit", subsets: ["latin"], weight: ["500", "600", "700", "800"] });

export const metadata: Metadata = {
  title: "Aoun Auto",
  description: "Réservez votre lavage, detailing ou mécanique rapide chez Aoun Auto, et suivez votre voiture.",
};

export const viewport: Viewport = { themeColor: "#0b0c0e", width: "device-width", initialScale: 1, viewportFit: "cover" };

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="fr" className={`${dmSans.variable} ${outfit.variable}`}>
      <body className="min-h-dvh antialiased">
        <Session>{children}</Session>
      </body>
    </html>
  );
}
