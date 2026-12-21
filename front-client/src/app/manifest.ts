import type { MetadataRoute } from "next";

// Appli installable (écran d'accueil) : indispensable sur iPhone pour recevoir les notifications du garage.
export default function manifest(): MetadataRoute.Manifest {
  return {
    name: "Aoun Auto",
    short_name: "Aoun Auto",
    description: "Votre carte fidélité, vos rendez-vous et le suivi de votre voiture chez Aoun Auto.",
    lang: "fr",
    start_url: "/",
    scope: "/",
    display: "standalone",
    background_color: "#0b0c0e",
    theme_color: "#0b0c0e",
    icons: [
      { src: "/logo/aoun-auto-icone-pleine-192.png", sizes: "192x192", type: "image/png" },
      { src: "/logo/aoun-auto-icone-pleine-512.png", sizes: "512x512", type: "image/png" },
      { src: "/logo/aoun-auto-icone-pleine-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ],
  };
}
