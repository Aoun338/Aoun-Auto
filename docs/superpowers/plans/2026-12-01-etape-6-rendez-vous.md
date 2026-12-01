# Étape 6 — Rendez-vous validés par le gérant : plan d'implémentation

> **Pour les agents :** sous-skill requis : superpowers:executing-plans, tâche par tâche. Cases à cocher (`- [ ]`).

**Objectif :** l'agent propose des créneaux libres et enregistre une demande de rendez-vous. Le gérant la valide ou la refuse (boutons sur son WhatsApp ou appli). Le client n'a une confirmation qu'après validation. Sans réponse, le gérant est relancé.

**Architecture :** calcul des créneaux pur dans le domaine (testable sans base) ; réservation sous verrou PostgreSQL pour ne jamais dépasser le nombre de postes ; une seule classe `ServiceRendezVous` pour valider et refuser, appelée par le webhook et par l'appli ; relance par une tâche Hangfire récurrente (stockée dans PostgreSQL).

**Stack :** existante + `Hangfire.AspNetCore`, `Hangfire.PostgreSql`.

**Spec :** https://claude.ai/artifact/XNYM25XoGVswXrdDfYH5XW (« Le flux de rendez-vous »), `CLAUDE.md`.

## Contraintes globales

- Aucun rendez-vous n'est confirmé au client sans validation du gérant.
- Heure de Tunisie = UTC+1 toute l'année (décalage fixe, pas de base de fuseaux sur les images légères).
- Les demandes en attente occupent un poste, comme les rendez-vous validés.
- Service sans durée connue : 60 minutes. Un service plus long que la journée d'ouverture n'a pas de créneau : l'agent passe la main.
- L'alerte au gérant est le modèle Meta `alerte_rdv_gerant` (client, service, créneau) avec deux boutons dont la charge est `rdv:valider:<id>` et `rdv:refuser:<id>`.
- Un bouton n'est accepté que s'il vient du numéro `Comptes:TelephoneGerant`.
- Délai de relance = `ReglagesGarage.DelaiRelanceMinutes`, répété tant que la demande est en attente.
- Simulation par défaut : aucun envoi réel.

## Points de vigilance (testés)

1. Deux clients demandent le dernier poste en même temps : un seul l'obtient.
2. Double appui sur Valider, ou Valider puis Refuser : une seule décision, un seul message au client.
3. Bouton envoyé par un autre numéro que celui du gérant : ignoré.
4. Créneau passé, hors horaires, jour fermé ou à cheval sur la fermeture : refusé, même si le modèle l'invente.
5. Alerte au gérant en échec : la demande reste en attente, visible dans l'appli, et la relance réessaie.

---

### Tâche 1 : Créneaux et données
- `Domain/RendezVous/RendezVous.cs` : `enum StatutRdv { EnAttente, Valide, ARappeler }`, `DemandeRdv { Id, ClientId, ServiceId, Debut, Fin, Statut, CreeLe, DerniereAlerteLe?, TraiteLe? }`.
- `Domain/RendezVous/CalculCreneaux.cs` : `Libres(reglages, occupes, duree, maintenant, jour?, nombre)` et `EstLibre(reglages, occupes, debut, duree, maintenant)`.
- Tests unitaires des créneaux, migration `RendezVous`.

### Tâche 2 : ServiceRendezVous et envoi des boutons
- `IEnvoiWhatsApp.EnvoyerModeleAsync` reçoit des charges de boutons facultatives.
- `ProposerAsync`, `DemanderAsync` (verrou), `ValiderAsync`, `RefuserAsync` (transition SQL conditionnelle), `RelancerAsync`.
- Tests sur PostgreSQL réel pour les points 1, 2, 4 et 5.

### Tâche 3 : Outils de l'agent
- `creneaux_libres { service, jour? }` et `demander_rdv { service, debut }` ; les consignes interdisent de dire « confirmé ».

### Tâche 4 : Webhook, API et relance
- Boutons du gérant dans le webhook ; `GET /api/gerant/rdv`, `POST /api/gerant/rdv/{id}/valider|refuser` ; tâche Hangfire chaque minute.

### Tâche 5 : Écran Rendez-vous et essai réel
- Page `/rendez-vous`, tuile sur l'accueil ; essai complet avec Ollama ; guide mis à jour.
