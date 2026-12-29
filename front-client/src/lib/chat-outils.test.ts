import { test } from "node:test";
import assert from "node:assert/strict";
import { dimensionsReduites, formulaireOuvert, morceaux } from "./chat-outils.ts";

test("une grande photo est réduite sans être déformée, une petite reste telle quelle", () => {
  assert.deepEqual(dimensionsReduites(4000, 3000), { largeur: 1600, hauteur: 1200 });
  assert.deepEqual(dimensionsReduites(3000, 4000), { largeur: 1200, hauteur: 1600 });
  assert.deepEqual(dimensionsReduites(800, 600), { largeur: 800, hauteur: 600 });
});

test("seules les adresses https deviennent des liens", () => {
  assert.deepEqual(morceaux("Plan : https://maps.app.goo.gl/abc\nTéléphone : 22"), [
    { texte: "Plan : ", lien: false },
    { texte: "https://maps.app.goo.gl/abc", lien: true },
    { texte: "\nTéléphone : 22", lien: false },
  ]);
  assert.ok(morceaux("javascript:alert(1) http://exemple.tn").every((m) => !m.lien));
});

test("le formulaire disparaît dès que le visiteur a répondu", () => {
  assert.equal(formulaireOuvert([]), false);
  assert.equal(formulaireOuvert([{ auteur: "Agent", action: "Coordonnees" }]), true);
  assert.equal(formulaireOuvert([{ auteur: "Agent", action: "Coordonnees" }, { auteur: "Client", action: null }]), false);
});
