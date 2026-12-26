import Image from "next/image";
import { BoutonRetour } from "@/components/communs";

export const metadata = { title: "Crédits photos · Aoun Auto" };

interface Credit { sujet: string; photo: string; titre: string; auteur: string; fichier: string; licence: "CC BY 2.0" | "CC BY-SA 4.0"; modifications: string }

const etalonnage = "recadrage, étalonnage plus sombre";
const shixart = "Shixart1985";

const credits: Credit[] = [
  { sujet: "BMW Série 3 (G20)", photo: "vehicules/bmw-serie-3", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: etalonnage },
  { sujet: "Mercedes-Benz Classe C (W206)", photo: "vehicules/mercedes-classe-c", titre: "Mercedes-Benz W206 C300 AMG Line Obsidian Black (3)", auteur: "Damian B Oh", fichier: "Mercedes-Benz W206 C300 AMG Line Obsidian Black (3).jpg", licence: "CC BY-SA 4.0", modifications: etalonnage },
  { sujet: "Volkswagen Golf 8", photo: "vehicules/vw-golf-8", titre: "Volkswagen Golf VIII R 1X7A7089", auteur: "Alexander-93", fichier: "Volkswagen Golf VIII R 1X7A7089.jpg", licence: "CC BY-SA 4.0", modifications: `plaques floutées, ${etalonnage}` },
  { sujet: "Lavage extérieur", photo: "prestations/lavage-exterieur", titre: "A person operates a pressure washer to clean a black car…", auteur: shixart, fichier: "A person operates a pressure washer to clean a black car, surrounded by bright sunlight at an outdoor car wash.jpg", licence: "CC BY 2.0", modifications: etalonnage },
  { sujet: "Lavage Premium", photo: "prestations/lavage-complet", titre: "Car washing activity at a residential driveway", auteur: shixart, fichier: "Car washing activity at a residential driveway.jpg", licence: "CC BY 2.0", modifications: etalonnage },
  { sujet: "Nettoyage vapeur", photo: "prestations/nettoyage-vapeur", titre: "Water sprays from a power washer onto a black car as steam rises…", auteur: shixart, fichier: "Water sprays from a power washer onto a black car as steam rises, highlighting the cleaning process.jpg", licence: "CC BY 2.0", modifications: etalonnage },
  { sujet: "Lavage et detailing intérieur", photo: "prestations/lavage-interieur", titre: "Cleaning interior", auteur: "Juanacosta84", fichier: "Cleaning interior.jpg", licence: "CC BY-SA 4.0", modifications: `recadrages sans visage ni logo, ${etalonnage}` },
  { sujet: "Mécanique rapide", photo: "prestations/mecanique-rapide", titre: "Close up of a car mechanic pulling the oil stick…", auteur: shixart, fichier: "Close up of a car mechanic pulling the oil stick from the car and checking oil levels.jpg", licence: "CC BY 2.0", modifications: etalonnage },
  { sujet: "Rénovation des phares", photo: "prestations/renovation-phares", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: "recadrage sur le phare, marques floutées, assombrissement" },
  { sujet: "Vitres teintées", photo: "prestations/vitres-teintees", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: "recadrage sur les vitres, étalonnage plus sombre" },
  { sujet: "Fond de la réservation", photo: "vehicules/bmw-serie-3", titre: "BMW G20 320d Black Sapphire Metallic (7)", auteur: "Damian B Oh", fichier: "BMW G20 320d Black Sapphire Metallic (7).jpg", licence: "CC BY-SA 4.0", modifications: "désaturation, assombrissement, reflets rouges ajoutés" },
  { sujet: "Polissage, protection, detailing complet", photo: "prestations/polissage", titre: "Recadrages des photos Mercedes, Golf et BMW ci-dessus", auteur: "Damian B Oh, Alexander-93", fichier: "Mercedes-Benz W206 C300 AMG Line Obsidian Black (3).jpg", licence: "CC BY-SA 4.0", modifications: "recadrages des photos de véhicules" },
];

const lienLicence = (l: Credit["licence"]) =>
  l === "CC BY 2.0" ? "https://creativecommons.org/licenses/by/2.0/deed.fr" : "https://creativecommons.org/licenses/by-sa/4.0/deed.fr";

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
              <p className="mt-1">Photo : {c.auteur}, <a className="underline" target="_blank" rel="noopener" href={`https://commons.wikimedia.org/wiki/File:${encodeURIComponent(c.fichier.replace(/ /g, "_"))}`}>« {c.titre} »</a>, Wikimedia Commons.</p>
              <p className="mt-1">Licence : <a className="underline" target="_blank" rel="noopener" href={lienLicence(c.licence)}>{c.licence}</a>. Modifications : {c.modifications}, conversion WebP.{c.licence === "CC BY-SA 4.0" && " La version modifiée est diffusée sous la même licence."}</p>
            </div>
          </li>
        ))}
      </ul>
    </main>
  );
}
