import type { EtapePassage } from "@/lib/types";

export const etapes: { cle: EtapePassage; nom: string; detail: string }[] = [
  { cle: "Recue", nom: "Voiture reçue", detail: "Le garage a pris votre voiture en charge." },
  { cle: "EnCours", nom: "Travaux en cours", detail: "L'équipe s'occupe de votre voiture." },
  { cle: "Prete", nom: "Prête à récupérer", detail: "Vous recevez un message WhatsApp." },
  { cle: "Payee", nom: "Récupérée", detail: "Paiement en espèces au garage." },
];

export const rangEtape = (e: EtapePassage) => etapes.findIndex((x) => x.cle === e);
