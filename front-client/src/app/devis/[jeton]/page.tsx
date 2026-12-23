import type { Metadata } from "next";
import { DevisClient } from "@/components/devis-client";

// Le lien porte une clé secrète : ni moteur de recherche, ni site visité ensuite ne doit la voir.
export const metadata: Metadata = {
  title: "Votre devis · Aoun Auto",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};

export default async function PageDevis({ params }: { params: Promise<{ jeton: string }> }) {
  const { jeton } = await params;
  return <DevisClient jeton={jeton} />;
}
