import type { NextConfig } from "next";

// L'appli client appelle l'API .NET existante sous /api : Next.js relaie les appels (pas de CORS à ouvrir).
const api = process.env.API_URL ?? "http://localhost:5280";

const nextConfig: NextConfig = {
  // Image Docker légère (front-client/Dockerfile) : Next.js copie seulement ce qu'il faut dans .next/standalone.
  output: "standalone",
  async rewrites() {
    return [{ source: "/api/:path*", destination: `${api}/api/:path*` }];
  },
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
};

export default nextConfig;
