import { test } from "node:test";
import assert from "node:assert/strict";
import {
  annees, erreursClient, erreursVehicule, grilleMois, modeleReconnu, moisDe, nettoyerImmatriculation, numeroTunisienValide, simplifier,
} from "./reservation.ts";

const modeles = [
  { id: 1, marque: "Volkswagen", modele: "Golf 8", categorieVehiculeId: 2, photo: null },
  { id: 2, marque: "BMW", modele: "Série 3", categorieVehiculeId: 3, photo: null },
];

test("modèle reconnu seulement s'il correspond exactement, accents et casse ignorés", () => {
  assert.equal(simplifier("  Série-3 "), "serie 3");
  assert.equal(modeleReconnu("bmw", "serie 3", modeles)?.id, 2);
  assert.equal(modeleReconnu("BMW", "Série 5", modeles), null);
  assert.equal(modeleReconnu("", "Golf 8", modeles), null);
});

test("numéro tunisien : 8 chiffres, indicatif toléré", () => {
  for (const ok of ["22 123 456", "+216 22 123 456", "0021622123456", "22.123.456"]) assert.ok(numeroTunisienValide(ok), ok);
  for (const ko of ["2212345", "+33 6 12 34 56 78", "abcdefgh", ""]) assert.ok(!numeroTunisienValide(ko), ko);
});

test("années de l'année prochaine à 1950", () => {
  const liste = annees(new Date("2026-12-19T10:00:00Z"));
  assert.equal(liste[0], 2027);
  assert.equal(liste.at(-1), 1950);
});

test("véhicule : marque, modèle et année obligatoires, immatriculation facultative", () => {
  const vide = { mode: "nouveau" as const, vehiculeId: null, marque: "", modele: "", annee: "", immatriculation: "" };
  assert.deepEqual(Object.keys(erreursVehicule(vide)).sort(), ["annee", "marque", "modele"]);
  assert.deepEqual(erreursVehicule({ ...vide, marque: "BMW", modele: "Série 3", annee: "2021" }), {});
  assert.ok(erreursVehicule({ ...vide, marque: "BMW", modele: "Série 3", annee: "1949" }).annee);
  assert.ok(erreursVehicule({ mode: "enregistre", vehiculeId: null, marque: "", modele: "", annee: "", immatriculation: "" }).vehicule);
  assert.equal(nettoyerImmatriculation(" 123  tu 4567 "), "123 TU 4567");
});

test("client : nom obligatoire, autre numéro vérifié, commentaire limité", () => {
  const base = { nom: "Sami Ben Ali", memeNumero: true, telephone: "", commentaire: "" };
  assert.deepEqual(erreursClient(base), {});
  assert.ok(erreursClient({ ...base, nom: " " }).nom);
  assert.ok(erreursClient({ ...base, memeNumero: false, telephone: "123" }).telephone);
  assert.deepEqual(erreursClient({ ...base, memeNumero: false, telephone: "98 765 432" }), {});
  assert.ok(erreursClient({ ...base, commentaire: "a".repeat(501) }).commentaire);
});

test("calendrier : semaines du lundi au dimanche", () => {
  // Décembre 2026 commence un mardi.
  const semaines = grilleMois("2026-12");
  assert.deepEqual(semaines[0].slice(0, 3), [null, "2026-12-01", "2026-12-02"]);
  assert.ok(semaines.every((s) => s.length === 7));
  assert.equal(semaines.flat().filter(Boolean).length, 31);
  assert.deepEqual(moisDe(["2027-01-02", "2026-12-30", "2026-12-31"]), ["2026-12", "2027-01"]);
});
