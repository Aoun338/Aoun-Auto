import { Car, Droplets, Gem, Lightbulb, ShieldCheck, Sofa, Sparkles, Wind, Wrench } from "lucide-react";

/** Icône de chaque prestation du catalogue ; une prestation nouvelle prend l'étincelle. */
export const iconesPrestations: Record<string, typeof Droplets> = {
  "lavage-exterieur": Droplets, "lavage-interieur": Sofa, "lavage-complet": Car, "nettoyage-vapeur": Wind,
  "detailing-interieur": Sofa, "detailing-complet": Sparkles, polissage: Gem, "protection-carrosserie": ShieldCheck, "renovation-phares": Lightbulb, "mecanique-rapide": Wrench,
};
