# Inspection du véhicule — plan d'implémentation

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** état des lieux (km, carburant, dégâts, photos, objets, remarque) attaché à chaque passage, et historique par véhicule.

**Architecture:** entités EF dans `Domain/Atelier`, photos sur disque via `IStockagePhotos`, endpoints minimal API dans
`Api/Gerant/InspectionEndpoints.cs`, deux pages Blazor.

**Tech Stack:** .NET 10, EF Core + Npgsql, Blazor WASM + MudBlazor, xUnit + PostgreSQL jetable (Testcontainers).

**Spec:** `docs/superpowers/specs/2026-12-10-inspection-vehicule-design.md`

## Global Constraints

- Textes et commentaires en français ; montants non concernés.
- Politique d'autorisation `Atelier` pour tout l'API d'inspection.
- 12 photos max par inspection, 2 Mo max par photo, JPEG/PNG/WebP vérifiés sur les octets.
- Modifiable seulement quand le passage est `Recue` ou `EnCours`.
- Port de dev différent de 5280 (5290) : deux autres sessions tournent sur ce PC.

## Review Focus

- Photo envoyée pour une voiture déjà prête → 400, aucun fichier écrit. (Task 3)
- 13e photo → 400. (Task 3)
- Fichier non image renommé en .jpg → 400. (Task 3)
- Inspection remplacée (PUT deux fois) : les anciens dégâts disparaissent, les photos restent. (Task 2)
- Photo d'un autre passage supprimée par id alors que ce passage-là est prêt → 400. (Task 3)

---

### Task 1: Domaine, configuration EF, migration

**Files:** Create `src/AounAuto.Domain/Atelier/Inspection.cs`, `src/AounAuto.Infrastructure/Donnees/Configurations/InspectionConfiguration.cs`,
migration `Inspection`; Modify `AounAutoDbContext.cs`; Test `tests/AounAuto.Tests/Domain/InspectionTests.cs`.

**Produces:** `Inspection`, `Degat`, `PhotoInspection`, enums `NiveauCarburant`, `ZoneVehicule`, `TypeDegat`,
`Inspection.Modifiable(EtapePassage) : bool`, `Inspection.MaxPhotos = 12`, `Inspection.MaxDegats = 30`, `DbSet<Inspection> Inspections`, `DbSet<PhotoInspection> PhotosInspection`.

- [ ] Test `Modifiable` : vrai pour Recue/EnCours, faux pour Prete/Payee. Échec, implémenter, réussite.
- [ ] Configurations : index unique `PassageId`, cascade Passage → Inspection → Degats/Photos, enums en string, longueurs du spec. `Degats` en entité possédée (`OwnsMany`, table `DegatsInspection`).
- [ ] `dotnet ef migrations add Inspection -p src/AounAuto.Infrastructure -s src/AounAuto.Api`, build, commit.

### Task 2: API inspection (lecture, enregistrement) + historique

**Files:** Create `src/AounAuto.Api/Gerant/InspectionEndpoints.cs`; Modify `Program.cs`, `AtelierEndpoints.cs` (`PassageDto` + `VehiculeId`, `Inspectee`); Test `tests/AounAuto.Tests/Api/InspectionApiTests.cs`.

**Produces:** `InspectionDto(Guid PassageId, int? Kilometrage, NiveauCarburant? Carburant, List<DegatDto> Degats, List<PhotoDto> Photos, string? ObjetsLaisses, string? Remarque, DateTimeOffset FaiteLe, string? FaitePar, bool Modifiable)`,
`EnregistrementInspection(int? Kilometrage, NiveauCarburant? Carburant, List<DegatDto>? Degats, string? ObjetsLaisses, string? Remarque)`,
`DegatDto(ZoneVehicule Zone, TypeDegat Type, string? Note)`, `PhotoDto(Guid Id, DateTimeOffset AjouteeLe)`,
`HistoriqueVehiculeDto(Guid Id, string Immatriculation, string? Modele, string? Client, string Telephone, List<PassageHistoriqueDto> Passages)`,
`PassageHistoriqueDto(Guid Id, DateTimeOffset RecueLe, string Travaux, EtapePassage Etape, decimal? MontantTtc, InspectionDto? Inspection)`.

- [ ] Tests : `Get_sans_inspection_renvoie_204` ; `Put_puis_get_renvoie_les_valeurs` ; `Put_deux_fois_remplace_les_degats` ;
  `Put_refuse_si_voiture_prete` (400) ; `Put_refuse_km_negatif` (400) ; `Put_refuse_plus_de_30_degats` ;
  `Liste_passages_indique_inspectee` ; `Historique_liste_les_passages_du_plus_recent_au_plus_ancien` (deux passages, même voiture).
- [ ] Implémenter, tests verts, commit.

### Task 3: Photos

**Files:** Create `src/AounAuto.Infrastructure/Atelier/StockagePhotos.cs` (`IStockagePhotos` + `StockagePhotosDisque`); Modify `DependencyInjection.cs`, `InspectionEndpoints.cs`, `ApiFactory.cs` (dossier temporaire `Photos:Dossier`); Test `InspectionApiTests.cs`.

**Produces:** `IStockagePhotos { Task EnregistrerAsync(string fichier, Stream contenu, CancellationToken); Stream? Ouvrir(string fichier); void Supprimer(string fichier); }`, `FormatImage.Detecter(ReadOnlySpan<byte>) : string?` (type MIME ou null).

- [ ] Tests : `Photo_ajoutee_puis_relue` (mêmes octets, bon type) ; `Photo_refusee_si_pas_une_image` ; `Photo_refusee_au_dela_de_12` ;
  `Photo_refusee_si_voiture_prete` (et aucun fichier ajouté au dossier) ; `Photo_supprimee` ; `Suppression_refusee_si_voiture_prete` ;
  `Photo_trop_lourde_refusee` (> 2 Mo).
- [ ] Implémenter (`DisableAntiforgery()` sur l'upload, la sécurité est le jeton Bearer), tests verts, commit.

### Task 4: Appli Blazor

**Files:** Modify `Contrats.cs`, `ClientApi.cs`, `Atelier.razor`; Create `Pages/Inspection.razor`, `Pages/HistoriqueVehicule.razor`, `Composants/PhotoProtegee.razor`.

- [ ] `CreerPassageAsync` renvoie l'id ; après création, navigation vers `/atelier/{id}/inspection`.
- [ ] Page inspection (mobile, thème `aa-choix`), photos via `InputFile` + `RequestImageFileAsync("image/jpeg", 1600, 1600)`, affichage par data-URL.
- [ ] Page historique. Build, lancement sur 5290, captures mobile, commit.

### Task 5: Exploitation et doc

- [ ] Volume `photos` dans `docker-compose.prod.yml`, `Photos__Dossier`, archive dans `sauvegarde.sh`, restauration dans `restaurer.sh`, note dans `docs/mise-en-ligne.md`. Commit.
- [ ] Revue de toute la branche, `dotnet test`, PR vers `main`.
