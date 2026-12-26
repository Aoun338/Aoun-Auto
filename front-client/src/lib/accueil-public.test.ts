import assert from "node:assert/strict";
import { test } from "node:test";
import { adresseConnue, conditionsOffre, gainOffre, horaires, nomDitLeGain } from "./accueil-public.ts";
import { lienConnexion, retourSur } from "./navigation.ts";
import type { OffrePublique } from "./types.ts";

const offre = (p: Partial<OffrePublique>): OffrePublique => ({
  id: 1, nom: "Offre", description: null, declencheur: "Campagne", posteDeclencheur: null, nombrePassages: null, cadeau: "Remise", posteCadeau: null,
  quantite: 1, pourcentage: 15, maxClients: null, validiteJours: null, finLe: null, ...p,
});

test("gain d'une offre", () => {
  assert.equal(gainOffre(offre({})), "−15 %");
  assert.equal(gainOffre(offre({ cadeau: "PassageOffert", posteCadeau: "Lavage", declencheur: "CumulPassages" })), "1 lavage offert");
  assert.equal(gainOffre(offre({ cadeau: "PassageOffert", posteCadeau: "Lavage", declencheur: "ApresPassage", quantite: 3 })), "3 lavages offerts");
  assert.equal(nomDitLeGain(offre({ nom: "-15 % sur tout" })), true);
  assert.equal(nomDitLeGain(offre({ nom: "Promo Aïd" })), false);
});

test("conditions d'une offre", () => {
  assert.deepEqual(conditionsOffre(offre({})), []);
  assert.deepEqual(conditionsOffre(offre({ posteCadeau: "Detailing", declencheur: "PremierPassage", posteDeclencheur: "Detailing", maxClients: 50, validiteJours: 90 })),
    ["Sur le detailing", "Pour votre premier passage au detailing", "Pour les 50 premiers clients", "Valable 90 jours"]);
  // Fin le 1er avril à minuit (Tunis) : dernier jour, le 31 mars.
  assert.deepEqual(conditionsOffre(offre({ finLe: "2027-03-31T23:00:00Z" })), ["Jusqu'au 31 mars"]);
});

test("horaires et adresse", () => {
  assert.deepEqual(horaires({ ouverture: "08:00", fermeture: "18:30", joursFermeture: ["Dimanche"] }), { heures: "8 h – 18 h 30", fermeture: "Fermé le dimanche" });
  assert.equal(horaires({ ouverture: "08:00", fermeture: "18:00", joursFermeture: [] }).fermeture, "Ouvert tous les jours");
  assert.equal(horaires({ ouverture: "08:00", fermeture: "18:00", joursFermeture: ["Samedi", "Dimanche"] }).fermeture, "Fermé le samedi et dimanche");
  assert.equal(adresseConnue("À compléter"), null);
  assert.equal(adresseConnue(" Route de Tunis "), "Route de Tunis");
});

test("retour après connexion : seulement une page du site", () => {
  assert.equal(retourSur("/reserver?prestation=polissage"), "/reserver?prestation=polissage");
  for (const mauvais of [null, "", "https://exemple.com", "//exemple.com", "/\\exemple.com", "javascript:alert(1)", "/connexion?retour=/"])
    assert.equal(retourSur(mauvais), "/");
  assert.equal(lienConnexion("/reserver?prestation=polissage"), "/connexion?retour=%2Freserver%3Fprestation%3Dpolissage");
  assert.equal(lienConnexion("/"), "/connexion");
});
