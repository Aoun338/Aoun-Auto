import Image from "next/image";
import { BoutonRetour } from "@/components/communs";

export const metadata = { title: "Crédits photos · Aoun Auto" };

interface Credit { sujet: string; photo: string; titre: string; auteur: string; licence: "CC BY 2.0" | "CC BY-SA 4.0" | "Licence Unsplash"; modifications: string;
  /** Nom du fichier sur Wikimedia Commons, ou adresse de la page de la photo sur Unsplash. */
  fichier: string;
}

const etalonnage = "recadrage, étalonnage plus sombre";

const credits: Credit[] = [
  { sujet: "Porsche 911", photo: "accueil/porsche-911-rouge", titre: "Red sports car with headlights on in darkness", auteur: "Moses Malik Roldan", fichier: "https://unsplash.com/photos/red-sports-car-with-headlights-on-in-darkness-8RBH1GD0VkI", licence: "Licence Unsplash", modifications: "recadrage" },
  { sujet: "BMW Série 3 (G20)", photo: "vehicules/bmw-serie-3", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: etalonnage },
  { sujet: "Mercedes-Benz Classe C (W206)", photo: "vehicules/mercedes-classe-c", titre: "Mercedes-Benz W206 C300 AMG Line Obsidian Black (3)", auteur: "Damian B Oh", fichier: "Mercedes-Benz W206 C300 AMG Line Obsidian Black (3).jpg", licence: "CC BY-SA 4.0", modifications: etalonnage },
  { sujet: "Volkswagen Golf 8", photo: "vehicules/vw-golf-8", titre: "Volkswagen Golf VIII R 1X7A7089", auteur: "Alexander-93", fichier: "Volkswagen Golf VIII R 1X7A7089.jpg", licence: "CC BY-SA 4.0", modifications: `plaques floutées, ${etalonnage}` },
  { sujet: "Lavage extérieur", photo: "prestations/lavage-exterieur", titre: "Person washing a black car with soap and water", auteur: "Avenir Visuals", fichier: "https://unsplash.com/photos/person-washing-a-black-car-with-soap-and-water-9U-_m0dfNuw", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Nettoyage intérieur", photo: "prestations/lavage-interieur", titre: "A person cleaning a car with a yellow cloth", auteur: "Muhammad Saad", fichier: "https://unsplash.com/photos/a-person-cleaning-a-car-with-a-yellow-cloth-_vmBjTG5L1g", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Lavage Premium", photo: "prestations/lavage-complet", titre: "A person spraying soapy foam onto a black sports car in a garage", auteur: "Andre Tan", fichier: "https://unsplash.com/photos/sports-car-washing-in-garage-pRppMPh4Zho", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Nettoyage vapeur", photo: "prestations/nettoyage-vapeur", titre: "Man steam-cleans the interior of a car", auteur: "Fine Automotive Detailing", fichier: "https://unsplash.com/photos/man-steam-cleans-the-interior-of-a-car-0a36BVNdWek", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Detailing intérieur", photo: "prestations/detailing-interieur", titre: "Detailer cleaning the dashboard of a classic car", auteur: "Luay Barani", fichier: "https://unsplash.com/photos/detailer-cleaning-the-dashboard-of-a-classic-car-5SmPnmCjwcU", licence: "Licence Unsplash", modifications: "recadrage" },
  { sujet: "Detailing complet", photo: "prestations/detailing-complet", titre: "A man waxing a car in a garage", auteur: "Zac Nielson", fichier: "https://unsplash.com/photos/a-man-waxing-a-car-in-a-garage-CsZjHjFN3N8", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Polissage", photo: "prestations/polissage", titre: "A person taking a picture of a car", auteur: "Vitali Adutskevich", fichier: "https://unsplash.com/photos/a-person-taking-a-picture-of-a-car-gAm_dPRQqvQ", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Protection céramique", photo: "prestations/protection-carrosserie", titre: "A dark blue car with water droplets on its hood", auteur: "Abhinav Choudhary", fichier: "https://unsplash.com/photos/a-dark-blue-car-with-water-droplets-on-its-hood-7GUhkXCKQyU", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Rénovation des phares", photo: "prestations/renovation-phares", titre: "A person with a sponge on a car", auteur: "Vladyslav Lytvyshchenko", fichier: "https://unsplash.com/photos/a-person-with-a-sponge-on-a-car-9-muyFk7RC4", licence: "Licence Unsplash", modifications: "recadrage" },
  { sujet: "Vitres teintées", photo: "prestations/vitres-teintees", titre: "A black range rover parked in front of a building", auteur: "Eyosias G", fichier: "https://unsplash.com/photos/a-black-range-rover-parked-in-front-of-a-building-aKJetfqecPA", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Mécanique rapide", photo: "prestations/mecanique-rapide", titre: "Mechanic pouring oil into car engine", auteur: "Dextar Studio", fichier: "https://unsplash.com/photos/mechanic-pouring-oil-into-car-engine-gW34cv-Ojjs", licence: "Licence Unsplash", modifications: "recadrage, éclaircissement" },
  { sujet: "Fond de la réservation", photo: "vehicules/bmw-serie-3", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: "désaturation, assombrissement, reflets rouges ajoutés" },
];

const liensLicences: Record<Credit["licence"], string> = {
  "CC BY 2.0": "https://creativecommons.org/licenses/by/2.0/deed.fr",
  "CC BY-SA 4.0": "https://creativecommons.org/licenses/by-sa/4.0/deed.fr",
  "Licence Unsplash": "https://unsplash.com/license",
};

const source = (c: Credit) => c.licence === "Licence Unsplash"
  ? { nom: "Unsplash", lien: c.fichier }
  : { nom: "Wikimedia Commons", lien: `https://commons.wikimedia.org/wiki/File:${encodeURIComponent(c.fichier.replace(/ /g, "_"))}` };

export default function Credits() {
  return (
    <main className="mx-auto max-w-md px-5 pb-16 pt-4">
      <BoutonRetour href="/" label="Retour à l'accueil" />
      <h1 className="titre mt-5 text-[30px] font-bold">Crédits photos</h1>
      <p className="mt-2 text-sm leading-relaxed text-gris">Toutes les photos de l&apos;appli sont des photos d&apos;illustration. Ce ne sont ni des voitures de nos clients ni des travaux réalisés chez Aoun Auto.</p>
      <ul className="mt-6 flex flex-col gap-4">
        {credits.map((c) => (
          <li key={c.sujet} className="overflow-hidden rounded-[20px] border border-ligne bg-carte">
            <Image src={`/img/${c.photo}-480.webp`} alt="" width={480} height={270} className="h-40 w-full object-cover" />
            <div className="p-4 text-sm leading-relaxed text-gris-2">
              <p className="titre text-base font-semibold text-creme">{c.sujet}</p>
              <p className="mt-1">Photo : {c.auteur}, <a className="underline" target="_blank" rel="noopener" href={source(c).lien}>« {c.titre} »</a>, {source(c).nom}.</p>
              <p className="mt-1">Licence : <a className="underline" target="_blank" rel="noopener" href={liensLicences[c.licence]}>{c.licence}</a>. Modifications : {c.modifications}, conversion WebP.{c.licence === "CC BY-SA 4.0" && " La version modifiée est diffusée sous la même licence."}</p>
            </div>
          </li>
        ))}
      </ul>
    </main>
  );
}
