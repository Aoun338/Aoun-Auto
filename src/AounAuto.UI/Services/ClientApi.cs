using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AounAuto.UI.Services;

/// <summary>Appels à l'API d'Aoun Auto, avec le jeton du gérant quand il est connecté.</summary>
public sealed class ClientApi(HttpClient http, EtatConnexion etat)
{
    // Mêmes conventions que l'API : camelCase et énumérations en texte.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<ReponseCode?> DemanderCodeAsync(string telephone)
    {
        var reponse = await http.PostAsJsonAsync("api/auth/code", new { telephone }, Json);
        if (reponse.StatusCode == HttpStatusCode.TooManyRequests)
            throw new ErreurApi("Trop de demandes. Réessayez dans quelques minutes.");
        if (reponse.StatusCode == HttpStatusCode.BadRequest)
            throw new ErreurApi("Numéro invalide : saisissez un numéro tunisien à 8 chiffres.");
        reponse.EnsureSuccessStatusCode();
        return await reponse.Content.ReadFromJsonAsync<ReponseCode>(Json);
    }

    public async Task<ReponseConnexion?> ConnecterAsync(string telephone, string code)
    {
        var reponse = await http.PostAsJsonAsync("api/auth/connexion", new { telephone, code }, Json);
        if (reponse.StatusCode == HttpStatusCode.Unauthorized)
            return null;
        reponse.EnsureSuccessStatusCode();
        return await reponse.Content.ReadFromJsonAsync<ReponseConnexion>(Json);
    }

    public Task<List<ServiceGerant>?> ServicesAsync() => GetAsync<List<ServiceGerant>>("api/gerant/catalogue/services");

    public Task ModifierServiceAsync(ServiceGerant s) => PutAsync($"api/gerant/catalogue/services/{s.Id}",
        new { s.Nom, s.DureeMinutes, s.PrixTtc, s.Actif, s.Ordre });

    public Task<List<OptionGerant>?> OptionsAsync() => GetAsync<List<OptionGerant>>("api/gerant/catalogue/options");

    public Task ModifierOptionAsync(OptionGerant o) => PutAsync($"api/gerant/catalogue/options/{o.Id}",
        new { o.Nom, o.PrixFixe, o.PourcentageSupplement, o.Actif });

    public Task<List<CategorieVehicule>?> CategoriesVehiculeAsync() => GetAsync<List<CategorieVehicule>>("api/tarifs/categories");

    public Task<List<ModeleVehicule>?> ModelesVehiculeAsync() => GetAsync<List<ModeleVehicule>>("api/tarifs/modeles");

    /// <summary>Catalogue public (prestations actives) : la liste « Travaux » de l'atelier.</summary>
    public Task<List<ServiceCatalogue>?> CatalogueServicesAsync() => GetAsync<List<ServiceCatalogue>>("api/catalogue/services");

    /// <summary>Prix d'une prestation pour une taille de véhicule (grille des tarifs) ; PrixTtc null = à confirmer.</summary>
    public Task<PrixTarif?> PrixAsync(int serviceId, int? categorieId) =>
        GetAsync<PrixTarif>($"api/tarifs/prix?serviceId={serviceId}" + (categorieId is { } c ? $"&categorieId={c}" : ""));

    public Task<GrilleTarifs?> GrilleGerantAsync() => GetAsync<GrilleTarifs>("api/gerant/tarifs");

    public Task FixerTarifAsync(int serviceId, int categorieId, decimal? prixTtc, bool surDevis) =>
        PutAsync($"api/gerant/tarifs/{serviceId}/{categorieId}", new { prixTtc, surDevis });

    public async Task EffacerTarifAsync(int serviceId, int categorieId)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/gerant/tarifs/{serviceId}/{categorieId}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task<List<CategorieVehicule>?> CategoriesGerantAsync() => GetAsync<List<CategorieVehicule>>("api/gerant/categories-vehicule");

    public Task AjouterCategorieAsync(string nom, string silhouette) =>
        EnvoyerAsync(HttpMethod.Post, "api/gerant/categories-vehicule", new { nom, silhouette });

    public Task ModifierCategorieAsync(CategorieVehicule c) =>
        PutAsync($"api/gerant/categories-vehicule/{c.Id}", new { c.Nom, c.Silhouette, c.Ordre, c.Actif });

    public Task<IdentiteGarage?> IdentiteAsync() => GetAsync<IdentiteGarage>("api/admin/identite");

    public Task ModifierIdentiteAsync(string nom, string? couleurBarre, string? couleurAction) =>
        PutAsync("api/admin/identite", new { nom, couleurBarre, couleurAction });

    public async Task EnvoyerImageGarageAsync(string emplacement, Stream contenu, string type)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/admin/identite/images/{emplacement}");
        var fichier = new StreamContent(contenu);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(type);
        requete.Content = new MultipartFormDataContent { { fichier, "image", "image" } };
        await VerifierAsync(await http.SendAsync(requete));
    }

    public async Task RetirerImageGarageAsync(string emplacement)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/admin/identite/images/{emplacement}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task<ReglagesGarage?> ReglagesAsync() => GetAsync<ReglagesGarage>("api/gerant/reglages");

    public Task ModifierReglagesAsync(ReglagesGarage r) => PutAsync("api/gerant/reglages", r);

    public Task<List<ConversationResume>?> ConversationsAsync() => GetAsync<List<ConversationResume>>("api/gerant/conversations");

    public Task<ConversationDetail?> ConversationAsync(Guid id) => GetAsync<ConversationDetail>($"api/gerant/conversations/{id}");

    public Task RepondreAsync(Guid id, string texte) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/conversations/{id}/reponse", new { texte });

    public Task RendreAlAgentAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/conversations/{id}/rendre-a-l-agent", new { });

    public Task<List<PassageAtelier>?> PassagesAsync() => GetAsync<List<PassageAtelier>>("api/gerant/passages");

    /// <summary>Enregistre la voiture ; renvoie l'id du passage (pour ouvrir son inspection).</summary>
    public async Task<Guid> CreerPassageAsync(NouveauPassage p)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, "api/gerant/passages");
        requete.Content = JsonContent.Create(p, options: Json);
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return (await reponse.Content.ReadFromJsonAsync<IdCree>(Json))!.Id;
    }

    // Inspection

    /// <summary>L'inspection du passage, ou null si elle n'est pas encore faite.</summary>
    public async Task<InspectionVehicule?> InspectionAsync(Guid passageId)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/gerant/passages/{passageId}/inspection");
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return reponse.StatusCode == HttpStatusCode.NoContent ? null : await reponse.Content.ReadFromJsonAsync<InspectionVehicule>(Json);
    }

    public Task EnregistrerInspectionAsync(Guid passageId, int? kilometrage, string? carburant, List<DegatInspection> degats, string? objetsLaisses,
        string? remarque, string? couleur = null) =>
        PutAsync($"api/gerant/passages/{passageId}/inspection", new { kilometrage, carburant, degats, objetsLaisses, remarque, couleur });

    public async Task AjouterPhotoAsync(Guid passageId, Stream contenu, string type)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/gerant/passages/{passageId}/inspection/photos");
        var fichier = new StreamContent(contenu);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(type);
        requete.Content = new MultipartFormDataContent { { fichier, "photo", "photo.jpg" } };
        await VerifierAsync(await http.SendAsync(requete));
    }

    public async Task SupprimerPhotoAsync(Guid photoId)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/gerant/inspections/photos/{photoId}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    /// <summary>La photo en adresse « data: » : une balise img ne sait pas envoyer le jeton.</summary>
    public async Task<string?> PhotoAsync(Guid photoId)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/gerant/inspections/photos/{photoId}");
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.NotFound)
            return null;
        await VerifierAsync(reponse);
        var type = reponse.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
        return $"data:{type};base64,{Convert.ToBase64String(await reponse.Content.ReadAsByteArrayAsync())}";
    }

    public Task<HistoriqueVehicule?> HistoriqueVehiculeAsync(Guid vehiculeId) => GetAsync<HistoriqueVehicule>($"api/gerant/vehicules/{vehiculeId}/historique");

    public Task<List<RdvGerant>?> RendezVousAsync() => GetAsync<List<RdvGerant>>("api/gerant/rdv");

    /// <summary>Page du matin : la journée du garage et les 2 décisions du jour.</summary>
    public Task<JourneeMatin?> MatinAsync() => GetAsync<JourneeMatin>("api/gerant/matin");

    /// <param name="action">« valider », « refuser » ou « prevenir » (renvoyer le message au client).</param>
    public async Task<ResultatEtape?> AgirSurRendezVousAsync(Guid id, string action)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/gerant/rdv/{id}/{action}");
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<ResultatEtape>(Json);
    }

    public Task ChangerDureeAsync(Guid id, int dureeMinutes) => PutAsync($"api/gerant/passages/{id}/fin-prevue", new { dureeMinutes });

    public async Task<ResultatEtape?> ChangerEtapeAsync(Guid id, string etape, decimal? montantTtc, string? motif = null)
    {
        using var requete = await RequeteAsync(HttpMethod.Put, $"api/gerant/passages/{id}/etape");
        requete.Content = JsonContent.Create(new { etape, montantTtc, motif }, options: Json);
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<ResultatEtape>(Json);
    }

    // Caisse

    public Task<CaisseJour?> CaisseAsync(DateOnly jour) => GetAsync<CaisseJour>($"api/caisse/{jour:yyyy-MM-dd}");

    public Task AjouterDepenseAsync(DateOnly jour, SaisieDepense d) => EnvoyerAsync(HttpMethod.Post, $"api/caisse/{jour:yyyy-MM-dd}/depenses", d);

    public Task ModifierDepenseAsync(Guid id, SaisieDepense d) => PutAsync($"api/caisse/depenses/{id}", d);

    public async Task SupprimerDepenseAsync(Guid id)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/caisse/depenses/{id}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task FermerCaisseAsync(DateOnly jour) => EnvoyerAsync(HttpMethod.Post, $"api/caisse/{jour:yyyy-MM-dd}/fermeture", new { });

    public Task DemanderCorrectionAsync(NouvelleDemande d) => EnvoyerAsync(HttpMethod.Post, "api/caisse/demandes", d);

    /// <summary>Le garage en chiffres pour l'admin : Jour, Semaine ou Mois autour de <paramref name="jour"/> (aujourd'hui par défaut).</summary>
    public Task<TableauDeBordAdmin?> TableauDeBordAsync(string periode, DateOnly? jour = null) =>
        GetAsync<TableauDeBordAdmin>($"api/admin/tableau-de-bord?periode={periode}" + (jour is { } j ? $"&jour={j:yyyy-MM-dd}" : ""));

    public Task<List<DemandeCorrection>?> DemandesAsync(string? statut = null) =>
        GetAsync<List<DemandeCorrection>>(statut is null ? "api/caisse/demandes" : $"api/caisse/demandes?statut={statut}");

    public Task AccepterDemandeAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/demandes/{id}/accepter", new { });

    public Task RefuserDemandeAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/demandes/{id}/refuser", new { });

    public Task CorrigerPassageAsync(Guid id, decimal montantTtc, string poste) =>
        PutAsync($"api/gerant/passages/{id}/correction", new { montantTtc, poste });

    // Comptes

    public Task<List<CompteEquipe>?> ComptesAsync() => GetAsync<List<CompteEquipe>>("api/gerant/comptes");

    /// <summary>role : « gerant » ou « employe » (comptoir).</summary>
    public Task CreerCompteAsync(string telephone, string nom, string role) =>
        EnvoyerAsync(HttpMethod.Post, "api/gerant/comptes", new { telephone, nom, role });

    public Task ChangerActifAsync(Guid id, bool actif) => PutAsync($"api/gerant/comptes/{id}/actif", new { actif });

    // Avantages à l'atelier

    public Task<List<Avantage>?> AvantagesPassageAsync(Guid id) => GetAsync<List<Avantage>>($"api/gerant/passages/{id}/avantages");

    public Task UtiliserAvantageAsync(Guid id, string reference) =>
        EnvoyerAsync(HttpMethod.Post, $"api/gerant/passages/{id}/avantage", new { reference });

    public async Task RetirerAvantageAsync(Guid id)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/gerant/passages/{id}/avantage");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task ChangerAccepteOffresAsync(string telephone, bool accepte) =>
        PutAsync($"api/gerant/clients/{Uri.EscapeDataString(telephone)}/accepte-offres", new { accepte });

    // Offres (admin)

    public Task<List<OffreGerant>?> OffresAsync() => GetAsync<List<OffreGerant>>("api/gerant/offres");

    public Task<OffreCreee?> CreerOffreAsync(SaisieOffre o) => EnvoyerLireAsync<OffreCreee>(HttpMethod.Post, "api/gerant/offres", o);

    public Task ModifierOffreAsync(int id, SaisieOffre o) => PutAsync($"api/gerant/offres/{id}", o);

    public Task ChangerEtatOffreAsync(int id, string etat) => PutAsync($"api/gerant/offres/{id}/etat", new { etat });

    public Task<ApercuEnvoi?> ApercuEnvoiAsync(int id) => GetAsync<ApercuEnvoi>($"api/gerant/offres/{id}/envoi");

    public Task EnvoyerOffreAsync(int id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/offres/{id}/envoi", new { });

    // Personnel

    public Task<HorairesGarage?> HorairesGarageAsync() => GetAsync<HorairesGarage>("api/garage");

    public Task<List<EmployeEquipe>?> EmployesAsync(bool tous = false) =>
        GetAsync<List<EmployeEquipe>>(tous ? "api/personnel/employes?tous=true" : "api/personnel/employes");

    public Task CreerEmployeAsync(EmployeEquipe e) => EnvoyerAsync(HttpMethod.Post, "api/personnel/employes", SaisieEmploye(e));

    public Task ModifierEmployeAsync(EmployeEquipe e) => PutAsync($"api/personnel/employes/{e.Id}", SaisieEmploye(e));

    public Task ChangerActifEmployeAsync(Guid id, bool actif) => PutAsync($"api/personnel/employes/{id}/actif", new { actif });

    public Task<SemainePersonnel?> SemaineAsync(DateOnly jour) => GetAsync<SemainePersonnel>($"api/personnel/semaine/{Iso(jour)}");

    public Task<JourneePersonnel?> JourneeAsync(DateOnly jour) => GetAsync<JourneePersonnel>($"api/personnel/jour/{Iso(jour)}");

    public Task PlanifierAsync(Guid employeId, DateOnly jour, string poste, TimeOnly debut, TimeOnly fin) =>
        PutAsync($"api/personnel/planning/{employeId}/{Iso(jour)}", new { poste, debut, fin });

    public async Task DeplanifierAsync(Guid employeId, DateOnly jour)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/personnel/planning/{employeId}/{Iso(jour)}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public async Task<int> CopierSemaineAsync(DateOnly de, DateOnly vers) =>
        (await EnvoyerLireAsync<NombreCopies>(HttpMethod.Post, "api/personnel/planning/copier", new { de, vers }))?.Copies ?? 0;

    public Task NoterPresenceAsync(Guid employeId, DateOnly jour, string statut, TimeOnly? arrivee, TimeOnly? depart, string? note) =>
        PutAsync($"api/personnel/presences/{employeId}/{Iso(jour)}", new { statut, arrivee, depart, note });

    public async Task EffacerPresenceAsync(Guid employeId, DateOnly jour)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/personnel/presences/{employeId}/{Iso(jour)}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task<List<BilanEmploye>?> BilanMoisAsync(int annee, int mois) => GetAsync<List<BilanEmploye>>($"api/personnel/mois/{annee}/{mois}");

    // Achats et stock


    public Task<ReferencesAchat?> ReferencesAchatAsync() => GetAsync<ReferencesAchat>("api/achats/references");

    public Task<List<AchatResume>?> AchatsAsync(DateOnly? du, DateOnly? au, string? statut, string? payePar)
    {
        var filtres = new List<string>();
        if (du is { } d) filtres.Add("du=" + Iso(d));
        if (au is { } a) filtres.Add("au=" + Iso(a));
        if (!string.IsNullOrEmpty(statut)) filtres.Add("statut=" + statut);
        if (!string.IsNullOrEmpty(payePar)) filtres.Add("payePar=" + payePar);
        return GetAsync<List<AchatResume>>("api/achats" + (filtres.Count > 0 ? "?" + string.Join("&", filtres) : ""));
    }

    public Task<AchatDetail?> AchatAsync(Guid id) => GetAsync<AchatDetail>($"api/achats/{id}");

    /// <summary>Enregistre l'achat avec ses justificatifs. Renvoie l'id, ou le conflit à faire confirmer (doublon, espèces).</summary>
    public async Task<(Guid? Id, ConflitAchat? Conflit)> EnregistrerAchatAsync(SaisieAchat achat, IReadOnlyList<(byte[] Contenu, string Type, string Nom)> fichiers)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, "api/achats");
        var corps = new
        {
            achat.FournisseurId, achat.Date, achat.NumeroFacture, achat.CategorieId,
            Lignes = achat.Lignes.Select(l => new { l.ProduitId, l.Libelle, Quantite = l.Quantite ?? 0, PrixUnitaireHt = l.PrixUnitaireHt ?? 0, l.TauxTva, Remise = l.Remise ?? 0 }),
            Timbre = achat.Timbre ?? 0, achat.TotalFacture, achat.PayePar, EmployeId = achat.PayePar == "Employe" ? achat.EmployeId : null,
            achat.ModePaiement, achat.Paye, achat.Note, achat.ConfirmerDoublon, achat.ConfirmerEspeces,
            achat.DemanderRemboursement, achat.MachineId,
        };
        var formulaire = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(corps, Json), System.Text.Encoding.UTF8, "application/json"), "achat" } };
        foreach (var (contenu, type, nom) in fichiers)
        {
            var f = new ByteArrayContent(contenu);
            f.Headers.ContentType = new MediaTypeHeaderValue(type);
            formulaire.Add(f, "fichiers", nom);
        }
        requete.Content = formulaire;
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.Conflict)
            return (null, await reponse.Content.ReadFromJsonAsync<ConflitAchat>(Json));
        await VerifierAsync(reponse);
        return ((await reponse.Content.ReadFromJsonAsync<IdCree>(Json))!.Id, null);
    }

    public async Task AjouterJustificatifsAsync(Guid achatId, IReadOnlyList<(byte[] Contenu, string Type, string Nom)> fichiers)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/achats/{achatId}/justificatifs");
        var formulaire = new MultipartFormDataContent();
        foreach (var (contenu, type, nom) in fichiers)
        {
            var f = new ByteArrayContent(contenu);
            f.Headers.ContentType = new MediaTypeHeaderValue(type);
            formulaire.Add(f, "fichiers", nom);
        }
        requete.Content = formulaire;
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task<TableauAchats?> TableauAchatsAsync(DateOnly du, DateOnly au) =>
        GetAsync<TableauAchats>($"api/achats/tableau-de-bord?du={du:yyyy-MM-dd}&au={au:yyyy-MM-dd}");

    /// <summary>Export des achats : « excel » ou « pdf ».</summary>
    public async Task<FichierTelecharge> ExportAchatsAsync(string format, DateOnly du, DateOnly au)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/achats/export/{format}?du={du:yyyy-MM-dd}&au={au:yyyy-MM-dd}");
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        var nom = reponse.Content.Headers.ContentDisposition?.FileNameStar ?? reponse.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"achats.{(format == "pdf" ? "pdf" : "xlsx")}";
        return new FichierTelecharge(nom, reponse.Content.Headers.ContentType?.MediaType ?? "application/octet-stream",
            await reponse.Content.ReadAsByteArrayAsync());
    }

    /// <summary>Le justificatif en adresse « data: » (une balise img ou un lien ne savent pas envoyer le jeton).</summary>
    public async Task<string?> JustificatifAsync(Guid id)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/achats/justificatifs/{id}");
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.NotFound)
            return null;
        await VerifierAsync(reponse);
        var type = reponse.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return $"data:{type};base64,{Convert.ToBase64String(await reponse.Content.ReadAsByteArrayAsync())}";
    }

    public Task ValiderAchatAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/achats/{id}/valider", new { });

    public Task AnnulerAchatAsync(Guid id, string motif) => EnvoyerAsync(HttpMethod.Post, $"api/achats/{id}/annuler", new { motif });

    public async Task<Guid> CreerProduitRapideAsync(SaisieProduit p) => (await EnvoyerLireAsync<IdCree>(HttpMethod.Post, "api/achats/produits", p))!.Id;

    public async Task<Guid> CreerFournisseurRapideAsync(string nom) =>
        (await EnvoyerLireAsync<IdCree>(HttpMethod.Post, "api/achats/fournisseurs", new { nom }))!.Id;

    public Task<SuiviAchat?> SuiviAchatAsync(Guid id) => GetAsync<SuiviAchat>($"api/achats/{id}/suivi");

    public Task<ListeRemboursements?> RemboursementsAsync(string? statut) =>
        GetAsync<ListeRemboursements>("api/remboursements" + (string.IsNullOrEmpty(statut) ? "" : $"?statut={statut}"));

    public Task DemanderRemboursementAsync(Guid achatId, decimal? montant, string? note) =>
        EnvoyerAsync(HttpMethod.Post, $"api/achats/{achatId}/remboursement", new { montant, note });

    public Task ApprouverRemboursementAsync(Guid id, decimal? montant) => EnvoyerAsync(HttpMethod.Post, $"api/remboursements/{id}/approuver", new { montant });

    public Task RefuserRemboursementAsync(Guid id, string motif) => EnvoyerAsync(HttpMethod.Post, $"api/remboursements/{id}/refuser", new { motif });

    /// <summary>Versement d'un remboursement ; renvoie la question à confirmer (gros paiement en espèces) au lieu d'une erreur.</summary>
    public Task<ConflitAchat?> VerserRemboursementAsync(Guid id, SaisieReglement r) => ReglerAsync($"api/remboursements/{id}/versements", r);

    public Task<ConflitAchat?> PayerFournisseurAsync(Guid achatId, SaisieReglement r) => ReglerAsync($"api/achats/{achatId}/paiements", r);

    public Task AnnulerReglementAsync(Guid id, string motif) => EnvoyerAsync(HttpMethod.Post, $"api/reglements/{id}/annuler", new { motif });

    public Task<List<FactureAPayer>?> FacturesAPayerAsync() => GetAsync<List<FactureAPayer>>("api/achats/a-payer");

    private async Task<ConflitAchat?> ReglerAsync(string url, SaisieReglement r)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, url);
        requete.Content = JsonContent.Create(r, options: Json);
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.Conflict && await reponse.Content.ReadFromJsonAsync<ConflitAchat>(Json) is { } conflit)
            return conflit.Confirmation is not null ? conflit : throw new ErreurApi(conflit.Erreur);
        await VerifierAsync(reponse);
        return null;
    }

    public Task<Fiches?> FichesConsommationAsync() => GetAsync<Fiches>("api/stock/consommations");

    public Task AjouterLigneFicheAsync(SaisieLigneFiche l) => EnvoyerAsync(HttpMethod.Post, "api/stock/consommations", l);

    public Task ModifierLigneFicheAsync(Guid id, decimal quantiteParVoiture, string? note) =>
        PutAsync($"api/stock/consommations/{id}", new { quantiteParVoiture, note });

    public async Task RetirerLigneFicheAsync(Guid id)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/stock/consommations/{id}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task ChangerConsommationAutomatiqueAsync(bool active) => PutAsync("api/stock/consommations/automatique", new { active });

    public Task<VoitureStock?> VoitureStockAsync(Guid passageId) => GetAsync<VoitureStock>($"api/stock/voitures/{passageId}");

    public Task SortirVersVoitureAsync(Guid passageId, IEnumerable<(Guid ProduitId, decimal Quantite)> lignes, string? motif) =>
        EnvoyerAsync(HttpMethod.Post, $"api/stock/voitures/{passageId}/sorties",
            new { lignes = lignes.Select(l => new { produitId = l.ProduitId, quantite = l.Quantite }), motif });

    public Task AppliquerFicheAsync(Guid passageId) => EnvoyerAsync(HttpMethod.Post, $"api/stock/voitures/{passageId}/fiche", new { });

    public Task AnnulerSortieAsync(Guid id, string motif) => EnvoyerAsync(HttpMethod.Post, $"api/stock/sorties/{id}/annuler", new { motif });

    public Task<EtatStock?> StockAsync() => GetAsync<EtatStock>("api/stock");

    public Task<FicheProduit?> ProduitAsync(Guid id) => GetAsync<FicheProduit>($"api/stock/produits/{id}");

    public Task<List<CategorieProduitDto>?> CategoriesProduitAsync() => GetAsync<List<CategorieProduitDto>>("api/stock/categories");

    public async Task<Guid> CreerProduitAsync(SaisieProduit p) => (await EnvoyerLireAsync<IdCree>(HttpMethod.Post, "api/stock/produits", p))!.Id;

    public Task ModifierProduitAsync(Guid id, SaisieProduit p) => PutAsync($"api/stock/produits/{id}", p);

    public Task CorrigerStockAsync(Guid id, decimal quantiteComptee, string motif) =>
        EnvoyerAsync(HttpMethod.Post, $"api/stock/produits/{id}/correction", new { quantiteComptee, motif });

    public Task<List<FournisseurFiche>?> FournisseursAsync() => GetAsync<List<FournisseurFiche>>("api/stock/fournisseurs");

    public async Task<Guid> CreerFournisseurAsync(FournisseurFiche f) =>
        (await EnvoyerLireAsync<IdCree>(HttpMethod.Post, "api/stock/fournisseurs", SaisieFournisseur(f)))!.Id;

    public Task ModifierFournisseurAsync(FournisseurFiche f) => PutAsync($"api/stock/fournisseurs/{f.Id}", SaisieFournisseur(f));

    private static object SaisieFournisseur(FournisseurFiche f) => new { f.Nom, f.MatriculeFiscal, f.Telephone, f.Adresse, f.Note, f.Actif };
    // Accès des profils
    public Task<GarageAffiche?> GarageAsync() => GetAsync<GarageAffiche>("api/garage");

    public Task<List<ModuleDuGarage>?> ModulesGarageAsync() => GetAsync<List<ModuleDuGarage>>("api/admin/modules");

    public Task ChangerModuleGarageAsync(string cle, bool actif) => PutAsync($"api/admin/modules/{cle}", new { actif });

    public Task<List<string>?> MesModulesAsync() => GetAsync<List<string>>("api/moi/modules");

    public Task<DroitsProfils?> DroitsProfilsAsync() => GetAsync<DroitsProfils>("api/admin/droits");

    public Task ChangerDroitAsync(string role, string module, bool autorise) => PutAsync($"api/admin/droits/{role}/{module}", new { autorise });

    // Postes de travail
    public Task<MonPoste?> MonPosteAsync() => GetAsync<MonPoste>("api/poste");

    public Task CommencerAsync(Guid passageId) => EnvoyerAsync(HttpMethod.Post, $"api/poste/voitures/{passageId}/commencer", new { });

    public Task EnvoyerAuControleAsync(Guid passageId) => EnvoyerAsync(HttpMethod.Post, $"api/poste/voitures/{passageId}/terminer", new { });

    public Task DemanderAccesMecaniqueAsync(string? motif) => EnvoyerAsync(HttpMethod.Post, "api/poste/acces-mecanique", new { motif });

    public Task<List<AccesMecanique>?> DemandesAccesMecaniqueAsync() => GetAsync<List<AccesMecanique>>("api/gerant/acces-mecanique");

    public Task DeciderAccesMecaniqueAsync(Guid id, string decision) => PutAsync($"api/gerant/acces-mecanique/{id}", new { decision });

    // Contrôle qualité
    public Task<List<VoitureQualite>?> VoituresQualiteAsync() => GetAsync<List<VoitureQualite>>("api/qualite/voitures");

    public Task<FicheControle?> FicheControleAsync(Guid passageId) => GetAsync<FicheControle>($"api/qualite/passages/{passageId}");

    public Task<FicheControle?> EnregistrerControleAsync(Guid passageId, IEnumerable<PointFiche> points) =>
        EnvoyerLireAsync<FicheControle>(HttpMethod.Put, $"api/qualite/passages/{passageId}/reponses",
            new { reponses = points.Where(p => p.Resultat is not null).Select(p => new { pointId = p.Id, resultat = p.Resultat, note = p.Note }) });

    public Task<FicheControle?> ValiderControleAsync(Guid passageId, string? remarque) =>
        EnvoyerLireAsync<FicheControle>(HttpMethod.Post, $"api/qualite/passages/{passageId}/valider", new { remarque });

    public Task<FicheControle?> DemanderRetoucheAsync(Guid passageId, string? remarque) =>
        EnvoyerLireAsync<FicheControle>(HttpMethod.Post, $"api/qualite/passages/{passageId}/retouche", new { remarque });

    public Task<ReglageQualite?> ReglageQualiteAsync() => GetAsync<ReglageQualite>("api/qualite/reglage");

    public Task ChangerReglageQualiteAsync(bool obligatoire) => PutAsync("api/qualite/reglage", new { obligatoire });

    public Task<List<PointControleEdition>?> PointsControleAsync() => GetAsync<List<PointControleEdition>>("api/qualite/points");

    public Task AjouterPointControleAsync(PointControleEdition p) =>
        EnvoyerAsync(HttpMethod.Post, "api/qualite/points", new { p.Section, p.Libelle, p.Postes });

    public Task ModifierPointControleAsync(PointControleEdition p) =>
        PutAsync($"api/qualite/points/{p.Id}", new { p.Section, p.Libelle, p.Postes, p.Ordre, p.Actif });

    // Machines

    public Task<MachinesGarage?> MachinesAsync() => GetAsync<MachinesGarage>("api/machines");

    public Task<FicheMachine?> MachineAsync(Guid id) => GetAsync<FicheMachine>($"api/machines/{id}");

    /// <summary>Coche un geste ; renvoie vrai si la mesure sort des limites.</summary>
    public async Task<bool> CocherEntretienAsync(Guid tacheId, decimal? mesure, string? note, byte[]? photo)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/machines/taches/{tacheId}/faite");
        requete.Content = Formulaire(photo, ("mesure", mesure?.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("note", note));
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return (await reponse.Content.ReadFromJsonAsync<ResultatEntretien>(Json))!.HorsLimite;
    }

    public async Task AnnulerEntretienAsync(Guid executionId)
    {
        using var requete = await RequeteAsync(HttpMethod.Delete, $"api/machines/executions/{executionId}");
        await VerifierAsync(await http.SendAsync(requete));
    }

    public async Task SignalerPanneAsync(Guid machineId, string description, bool arretee, byte[]? photo)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/machines/{machineId}/panne");
        requete.Content = Formulaire(photo, ("description", description), ("arretee", arretee ? "true" : "false"));
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task ReparerMachineAsync(Guid panneId, string reparation) =>
        EnvoyerAsync(HttpMethod.Post, $"api/machines/pannes/{panneId}/reparee", new { reparation });

    public async Task<string?> FichierMachineAsync(Guid id)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/machines/fichiers/{id}");
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.NotFound)
            return null;
        await VerifierAsync(reponse);
        var type = reponse.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return $"data:{type};base64,{Convert.ToBase64String(await reponse.Content.ReadAsByteArrayAsync())}";
    }

    public Task AjouterMachinesAsync(IEnumerable<string> modeles, string? nom) =>
        EnvoyerAsync(HttpMethod.Post, "api/admin/machines", new { modeles, nom });

    public Task ModifierMachineAsync(Guid id, SaisieMachine s) => PutAsync($"api/admin/machines/{id}", s);

    public async Task EnvoyerFichierMachineAsync(Guid id, bool notice, byte[] contenu, string type)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/admin/machines/{id}/fichier?notice={(notice ? "true" : "false")}");
        var fichier = new ByteArrayContent(contenu);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(type);
        requete.Content = new MultipartFormDataContent { { fichier, "fichier", "fichier" } };
        await VerifierAsync(await http.SendAsync(requete));
    }

    public Task EnregistrerTacheMachineAsync(Guid machineId, SaisieTacheMachine s) => s.Id is { } id
        ? PutAsync($"api/admin/machines/taches/{id}", s)
        : EnvoyerAsync(HttpMethod.Post, $"api/admin/machines/{machineId}/taches", s);

    public Task LierAchatMachineAsync(Guid achatId, Guid? machineId) => PutAsync($"api/achats/{achatId}/machine", new { machineId });

    private sealed record ResultatEntretien(bool HorsLimite);

    private static MultipartFormDataContent Formulaire(byte[]? photo, params (string Nom, string? Valeur)[] champs)
    {
        // Un champ toujours présent : un formulaire vide serait illisible pour le serveur.
        var formulaire = new MultipartFormDataContent { { new StringContent("1"), "version" } };
        foreach (var (nom, valeur) in champs)
            if (!string.IsNullOrWhiteSpace(valeur))
                formulaire.Add(new StringContent(valeur), nom);
        if (photo is not null)
        {
            var f = new ByteArrayContent(photo);
            f.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            formulaire.Add(f, "photo", "photo.jpg");
        }
        return formulaire;
    }

    private static object SaisieEmploye(EmployeEquipe e) => new { e.Nom, e.Telephone, e.Postes, e.SalaireMensuel, e.EmbaucheLe, e.Note };

    private static string Iso(DateOnly jour) => jour.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private sealed record NombreCopies(int Copies);

    private async Task<T?> EnvoyerLireAsync<T>(HttpMethod methode, string url, object corps)
    {
        using var requete = await RequeteAsync(methode, url);
        requete.Content = JsonContent.Create(corps, options: Json);
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<T>(Json);
    }

    private async Task<T?> GetAsync<T>(string url)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, url);
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<T>(Json);
    }

    private Task PutAsync(string url, object corps) => EnvoyerAsync(HttpMethod.Put, url, corps);

    private async Task EnvoyerAsync(HttpMethod methode, string url, object corps)
    {
        using var requete = await RequeteAsync(methode, url);
        requete.Content = JsonContent.Create(corps, options: Json);
        await VerifierAsync(await http.SendAsync(requete));
    }

    private async Task<HttpRequestMessage> RequeteAsync(HttpMethod methode, string url)
    {
        var requete = new HttpRequestMessage(methode, url);
        if (await etat.JetonAsync() is { } jeton)
            requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        return requete;
    }

    private async Task VerifierAsync(HttpResponseMessage reponse)
    {
        if (reponse.IsSuccessStatusCode)
            return;
        if (reponse.StatusCode == HttpStatusCode.Unauthorized)
        {
            await etat.DeconnecterAsync();
            throw new ErreurApi("Session expirée : reconnectez-vous.");
        }
        if (reponse.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.Forbidden)
        {
            ErreurDetail? detail = null;
            try
            {
                detail = await reponse.Content.ReadFromJsonAsync<ErreurDetail>(Json);
            }
            catch (JsonException)
            {
                // 403 sans corps : accès refusé par le rôle.
            }
            throw new ErreurApi(detail?.Erreur ?? (reponse.StatusCode == HttpStatusCode.Forbidden ? "Accès refusé pour votre profil." : "Valeurs refusées."));
        }
        throw new ErreurApi($"Erreur du serveur ({(int)reponse.StatusCode}).");
    }

    private sealed record ErreurDetail(string? Erreur);

    private sealed record IdCree(Guid Id);
}

public sealed class ErreurApi(string message) : Exception(message);
