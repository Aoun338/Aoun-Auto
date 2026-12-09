# Étape 5 — Voitures en cours et message « voiture prête » : plan d'implémentation

> **Pour les agents :** sous-skill requis : superpowers:executing-plans, tâche par tâche. Cases à cocher (`- [ ]`).

**Objectif :** le gérant enregistre chaque voiture reçue (client, immatriculation, travaux, montant) et la fait avancer (reçue → en cours → prête → payée) ; au passage à « prête », le client reçoit un WhatsApp avec le montant ; l'agent répond seul à « où en est ma voiture ? ».

**Architecture :** entités `Vehicule` et `Passage` dans la messagerie existante (le client est le même `Client` WhatsApp). Envoi « voiture prête » : texte libre si le client a écrit dans les 24 h, sinon modèle Meta `voiture_prete` (paramètres : nom du client, immatriculation, montant). Nouvel outil d'agent `ma_voiture`. Page « Atelier » dans la PWA.

**Spec :** document de conception https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW (plan, étape 5), `CLAUDE.md`.

## Contraintes globales

- Tout ce qui précède reste vrai (3 décimales, simulation par défaut, policies côté API, garde-fou des prix).
- Le montant annoncé par l'agent pour une voiture doit être celui du passage : le garde-fou des prix accepte donc aussi les montants des passages **du client de la conversation**, jamais ceux des autres clients.
- Un client ne voit que ses propres voitures : l'outil `ma_voiture` ne lit que les passages du client de la conversation.

## Points de vigilance (testés)

1. Passage à « prête » sans montant → `400` (on n'annonce jamais « prête » sans prix).
2. Fenêtre de 24 h fermée → modèle `voiture_prete`, pas de texte libre (refusé par Meta).
3. Envoi WhatsApp en échec → l'étape est quand même enregistrée, la réponse le signale (`envoiWhatsApp: "échec : …"`).
4. Un client avec deux voitures → `ma_voiture` les donne toutes les deux.
5. Un autre client demande « où en est ma voiture ? » → aucune donnée d'un autre client.

---

### Tâche 1 : Données — véhicules et passages

- Créer `src/AounAuto.Domain/Atelier/Atelier.cs` : `Vehicule { Guid Id; Guid ClientId; string Immatriculation (unique par client); string? Modele; }`, `enum EtapePassage { Recue = 1, EnCours = 2, Prete = 3, Payee = 4 }`, `Passage { Guid Id; Guid ClientId; Guid VehiculeId; Vehicule Vehicule; string Travaux; EtapePassage Etape; decimal? MontantTtc; DateTimeOffset RecueLe; DateTimeOffset? PreteLe; DateTimeOffset? PayeeLe; }`, `static string EtapesFrancais.Nom(EtapePassage)` (« reçue », « en cours », « prête », « payée »).
- Migration `Atelier`. Test : `Immatriculation_unique_par_client`.

### Tâche 2 : Envoi d'un modèle WhatsApp

- `IEnvoiWhatsApp.EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct) → Task<string?>`.
- Meta : corps `{"messaging_product":"whatsapp","to":"216…","type":"template","template":{"name":modele,"language":{"code":langue},"components":[{"type":"body","parameters":[{"type":"text","text":p1},…]}]}}`.
- Test : `Modele_envoie_nom_langue_et_parametres`.

### Tâche 3 : API atelier du gérant

- `GET /api/gerant/passages` → passages non payés + payés du jour, triés par étape puis date.
- `POST /api/gerant/passages` `{ telephone, nom?, immatriculation, modele?, travaux, montantTtc? }` → crée client/véhicule au besoin, étape `Recue` ; `201`.
- `PUT /api/gerant/passages/{id}/etape` `{ etape, montantTtc? }` → enregistre ; si `Prete` : montant obligatoire (`400`), envoie « voiture prête » (texte libre dans les 24 h : « Bonjour {nom}, votre voiture {immat} est prête. Montant : {montant} DT. À tout à l'heure chez {garage} ! » ; sinon modèle `voiture_prete` avec [nom, immat, montant]) ; enregistre le message sortant (auteur `Gerant`) ; réponse `{ envoiWhatsApp: "texte" | "modele" | "échec : …" }`.
- Tests : `Creer_passage_nouveau_client`, `Prete_sans_montant_400`, `Prete_dans_24h_texte_libre`, `Prete_apres_24h_modele`, `Echec_envoi_etape_enregistree`, `Employe_403`.

### Tâche 4 : Outil d'agent `ma_voiture`

- `OutilsAgent` : `ma_voiture` (sans paramètre) → passages non payés du client de la conversation : immatriculation, modèle, travaux, étape en français, montant (« pas encore fixé » si nul).
- Garde-fou des prix : montants connus = catalogue + montants des passages non payés du client de la conversation.
- Consignes : « question sur une voiture déjà au garage → ma_voiture ; si aucune voiture, dire qu'aucune voiture n'est enregistrée à ce numéro et proposer de transmettre ».
- Tests : `Ma_voiture_donne_etape_et_montant`, `Ma_voiture_deux_voitures`, `Ma_voiture_jamais_celle_d_un_autre`, `Montant_du_passage_accepte_par_le_garde_fou`.

### Tâche 5 : Page « Atelier » de la PWA

- `/atelier` (gérant) : formulaire « Nouvelle voiture » (téléphone, nom, immatriculation, modèle, travaux, montant) ; liste des voitures en cours avec puce d'étape et boutons « En cours », « Prête » (demande le montant s'il manque), « Payée » ; message de confirmation indiquant comment le client a été prévenu.
- Tuile « Atelier » sur l'accueil.
- Vérification manuelle dans le navigateur.
