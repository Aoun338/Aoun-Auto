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

    private async Task<T?> GetAsync<T>(string url)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, url);
        var reponse = await http.SendAsync(requete);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<T>(Json);
    }

    private async Task PutAsync(string url, object corps)
    {
        using var requete = await RequeteAsync(HttpMethod.Put, url);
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
        if (reponse.StatusCode == HttpStatusCode.BadRequest)
        {
            var detail = await reponse.Content.ReadFromJsonAsync<ErreurDetail>(Json);
            throw new ErreurApi(detail?.Erreur ?? "Valeurs refusées.");
        }
        throw new ErreurApi($"Erreur du serveur ({(int)reponse.StatusCode}).");
    }

    private sealed record ErreurDetail(string? Erreur);
}

public sealed class ErreurApi(string message) : Exception(message);
