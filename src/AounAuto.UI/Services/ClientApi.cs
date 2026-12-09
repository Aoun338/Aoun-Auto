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

    public Task<ReglagesGarage?> ReglagesAsync() => GetAsync<ReglagesGarage>("api/gerant/reglages");

    public Task ModifierReglagesAsync(ReglagesGarage r) => PutAsync("api/gerant/reglages", r);

    public Task<List<ConversationResume>?> ConversationsAsync() => GetAsync<List<ConversationResume>>("api/gerant/conversations");

    public Task<ConversationDetail?> ConversationAsync(Guid id) => GetAsync<ConversationDetail>($"api/gerant/conversations/{id}");

    public Task RepondreAsync(Guid id, string texte) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/conversations/{id}/reponse", new { texte });

    public Task RendreAlAgentAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/conversations/{id}/rendre-a-l-agent", new { });

    public Task<List<PassageAtelier>?> PassagesAsync() => GetAsync<List<PassageAtelier>>("api/gerant/passages");

    public Task CreerPassageAsync(NouveauPassage p) => EnvoyerAsync(HttpMethod.Post, "api/gerant/passages", p);

    public Task<List<RdvGerant>?> RendezVousAsync() => GetAsync<List<RdvGerant>>("api/gerant/rdv");

    /// <param name="action">« valider », « refuser » ou « prevenir » (renvoyer le message au client).</param>
    public async Task<ResultatEtape?> AgirSurRendezVousAsync(Guid id, string action)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/gerant/rdv/{id}/{action}");
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<ResultatEtape>(Json);
    }

    public Task ChangerDureeAsync(Guid id, int dureeMinutes) => PutAsync($"api/gerant/passages/{id}/fin-prevue", new { dureeMinutes });

    public async Task<ResultatEtape?> ChangerEtapeAsync(Guid id, string etape, decimal? montantTtc)
    {
        using var requete = await RequeteAsync(HttpMethod.Put, $"api/gerant/passages/{id}/etape");
        requete.Content = JsonContent.Create(new { etape, montantTtc }, options: Json);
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

    public Task<List<DemandeCorrection>?> DemandesAsync(string? statut = null) =>
        GetAsync<List<DemandeCorrection>>(statut is null ? "api/caisse/demandes" : $"api/caisse/demandes?statut={statut}");

    public Task AccepterDemandeAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/demandes/{id}/accepter", new { });

    public Task RefuserDemandeAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/gerant/demandes/{id}/refuser", new { });

    public Task CorrigerPassageAsync(Guid id, decimal montantTtc, string poste) =>
        PutAsync($"api/gerant/passages/{id}/correction", new { montantTtc, poste });

    // Comptes

    public Task<List<CompteEquipe>?> ComptesAsync() => GetAsync<List<CompteEquipe>>("api/gerant/comptes");

    public Task CreerCompteAsync(string telephone, string nom) => EnvoyerAsync(HttpMethod.Post, "api/gerant/comptes", new { telephone, nom });

    public Task ChangerActifAsync(Guid id, bool actif) => PutAsync($"api/gerant/comptes/{id}/actif", new { actif });

    // Espace client

    public Task<AccueilClient?> AccueilClientAsync() => GetAsync<AccueilClient>("api/client/accueil");

    public Task<NouveauJeton?> RenseignerNomAsync(string nom) => EnvoyerLireAsync<NouveauJeton>(HttpMethod.Put, "api/client/nom", new { nom });

    public Task<ProfilDuClient?> ProfilAsync() => GetAsync<ProfilDuClient>("api/client/profil");

    public Task ModifierProfilAsync(DateOnly? dateNaissance, bool accepteOffres) =>
        PutAsync("api/client/profil", new { dateNaissance, accepteOffres });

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
            throw new ErreurApi(detail?.Erreur ?? (reponse.StatusCode == HttpStatusCode.Forbidden ? "Accès réservé à l'admin." : "Valeurs refusées."));
        }
        throw new ErreurApi($"Erreur du serveur ({(int)reponse.StatusCode}).");
    }

    private sealed record ErreurDetail(string? Erreur);
}

public sealed class ErreurApi(string message) : Exception(message);
