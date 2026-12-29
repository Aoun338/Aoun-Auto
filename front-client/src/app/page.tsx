import type { Metadata } from "next";
import { Accueil } from "@/components/accueil";

export const metadata: Metadata = {
  title: "Aoun Auto · Lavage, detailing et mécanique rapide",
  description: "Lavage, detailing, polissage et mécanique rapide en Tunisie. Choisissez votre prestation et votre créneau en ligne.",
};

export default function PageAccueil() {
  return <Accueil />;
}
