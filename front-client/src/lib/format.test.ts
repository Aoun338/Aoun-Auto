import { test } from "node:test";
import assert from "node:assert/strict";
import { duree, heure, jourCourt, numeroJour, photo, prix, quantiteDevis } from "./format.ts";

test("le prix vient de la grille : jamais de montant inventé", () => {
  assert.equal(prix("Prix", 25), "25 DT");
  assert.equal(prix("Prix", 12.5), "12,5 DT");
  assert.equal(prix("SurDevis", null), "Sur devis");
  assert.equal(prix("AConfirmer", null), "Prix à confirmer");
  // Un statut « Prix » sans montant reste à confirmer.
  assert.equal(prix("Prix", null), "Prix à confirmer");
  assert.equal(prix(null, null), "Prix à confirmer");
});

test("durées", () => {
  assert.equal(duree(30), "30 min");
  assert.equal(duree(60), "1 h");
  assert.equal(duree(90), "1 h 30");
});

test("heures à l'heure de Tunis", () => {
  assert.equal(heure("2026-12-11T09:30:00Z"), "10:30");
  assert.equal(heure("2026-12-11T10:30:00+01:00"), "10:30");
});

test("jours renvoyés par l'API (date seule)", () => {
  assert.equal(numeroJour("2026-12-13"), 13);
  assert.equal(jourCourt("2026-12-13"), "dim");
});

test("photos en WebP 480 ou 960", () => {
  assert.equal(photo("img/vehicules/bmw-serie-3"), "/img/vehicules/bmw-serie-3-480.webp");
  assert.equal(photo("img/vehicules/bmw-serie-3", 960), "/img/vehicules/bmw-serie-3-960.webp");
  assert.equal(photo(null), null);
});

test("quantiteDevis : pièces et heures de main-d'œuvre", () => {
  assert.equal(quantiteDevis({ type: "Piece", quantite: 2, prixUnitaire: 45 }), "2 × 45 DT");
  assert.equal(quantiteDevis({ type: "MainOeuvre", quantite: 1.5, prixUnitaire: 40 }), "1 h 30 à 40 DT l'heure");
});
