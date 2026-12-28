import type { MetadataRoute } from "next";
import { connection } from "next/server";
import { lireMarque } from "@/lib/marque";

// Appli installable (écran d'accueil) : indispensable sur iPhone pour recevoir les notifications du garage.
export default async function manifest(): Promise<MetadataRoute.Manifest> {
  await connection();
  const { nom, identite } = await lireMarque();
  const origine = identite.aounAuto && !identite.images.icone;
  return {
    name: nom,
    short_name: nom,
    description: `Vos rendez-vous et le suivi de votre voiture chez ${nom}.`,
    lang: "fr",
    start_url: "/",
    scope: "/",
    display: "standalone",
    background_color: "#0b0c0e",
    theme_color: "#0b0c0e",
    icons: !origine ? [{ src: "/api/garage/icone", sizes: "512x512" }, { src: "/api/garage/icone", sizes: "192x192" }] : [
      { src: "/logo/aoun-auto-icone-pleine-192.png", sizes: "192x192", type: "image/png" },
      { src: "/logo/aoun-auto-icone-pleine-512.png", sizes: "512x512", type: "image/png" },
      { src: "/logo/aoun-auto-icone-pleine-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
  };
}
