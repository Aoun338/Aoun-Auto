using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace AounAuto.UI.Services;

// Module Diagnostic IA (/api/diagnostic).
public sealed partial class ClientApi
{
    /// <summary>La fiche de cette plaque, ou null si le garage ne l'a pas encore.</summary>
    public async Task<FicheVehiculeDiag?> FicheParPlaqueAsync(string plaque)
    {
        using var requete = await RequeteAsync(HttpMethod.Get, $"api/diagnostic/vehicules?plaque={Uri.EscapeDataString(plaque)}");
        var reponse = await http.SendAsync(requete);
        if (reponse.StatusCode == HttpStatusCode.NotFound)
            return null;
        await VerifierAsync(reponse);
        return await reponse.Content.ReadFromJsonAsync<FicheVehiculeDiag>(Json);
    }

    public Task<FicheVehiculeDiag?> OuvrirFicheAsync(string plaque, Guid? vehiculeAtelierId = null) =>
        EnvoyerLireAsync<FicheVehiculeDiag>(HttpMethod.Post, "api/diagnostic/vehicules", new { plaque, vehiculeAtelierId });

    public Task<FicheVehiculeDiag?> SaisirChampAsync(Guid ficheId, string nom, string valeur) =>
        EnvoyerLireAsync<FicheVehiculeDiag>(HttpMethod.Post, $"api/diagnostic/vehicules/{ficheId}/champs", new { nom, valeur });

    public Task<FicheVehiculeDiag?> EnregistrerIdentiteAsync(Guid ficheId, Dictionary<string, string?> champs) =>
        EnvoyerLireAsync<FicheVehiculeDiag>(HttpMethod.Put, $"api/diagnostic/vehicules/{ficheId}/identite", new { champs });

    public Task<FicheVehiculeDiag?> ConfirmerChampAsync(Guid ficheId, Guid champId) =>
        EnvoyerLireAsync<FicheVehiculeDiag>(HttpMethod.Post, $"api/diagnostic/vehicules/{ficheId}/champs/{champId}/confirmer", new { });

    public Task<FicheVehiculeDiag?> RejeterChampAsync(Guid ficheId, Guid champId) =>
        EnvoyerLireAsync<FicheVehiculeDiag>(HttpMethod.Post, $"api/diagnostic/vehicules/{ficheId}/champs/{champId}/rejeter", new { });

    public async Task<LectureCarteGriseDiag?> LireCarteGriseAsync(Guid ficheId, Stream contenu, string type)
    {
        using var requete = await RequeteAsync(HttpMethod.Post, $"api/diagnostic/vehicules/{ficheId}/carte-grise");
        var fichier = new StreamContent(contenu);
        fichier.Headers.ContentType = new MediaTypeHeaderValue(type);
        requete.Content = new MultipartFormDataContent { { fichier, "photo", "carte-grise.jpg" } };
        var reponse = await EnvoyerVerifierAsync(requete);
        return await reponse.Content.ReadFromJsonAsync<LectureCarteGriseDiag>(Json);
    }

    public Task<List<DossierResumeDiag>?> DossiersDiagnosticAsync(Guid? ficheId = null, string? etat = null)
    {
        var filtres = new List<string>();
        if (ficheId is not null) filtres.Add($"ficheId={ficheId}");
        if (etat is not null) filtres.Add($"etat={etat}");
        return GetAsync<List<DossierResumeDiag>>("api/diagnostic/dossiers" + (filtres.Count == 0 ? "" : "?" + string.Join('&', filtres)));
    }

    public Task<DossierDiag?> OuvrirDossierAsync(Guid ficheId, string plainte, int? kilometrage, Guid? passageAtelierId = null) =>
        EnvoyerLireAsync<DossierDiag>(HttpMethod.Post, "api/diagnostic/dossiers", new { ficheId, plainte, kilometrage, passageAtelierId });

    public Task<DossierDiag?> DossierDiagnosticAsync(Guid id) => GetAsync<DossierDiag>($"api/diagnostic/dossiers/{id}");

    public Task<DossierDiag?> AjouterObservationAsync(Guid id, string type, string texte, string? valeur, string? unite, string source, string moment) =>
        EnvoyerLireAsync<DossierDiag>(HttpMethod.Post, $"api/diagnostic/dossiers/{id}/observations", new { type, texte, valeur, unite, source, moment });

    public Task<DossierDiag?> AnalyserDossierAsync(Guid id) =>
        EnvoyerLireAsync<DossierDiag>(HttpMethod.Post, $"api/diagnostic/dossiers/{id}/analyser", new { });

    public Task<DossierDiag?> CloreDossierAsync(Guid id, SaisieClotureDiag saisie) =>
        EnvoyerLireAsync<DossierDiag>(HttpMethod.Post, $"api/diagnostic/dossiers/{id}/clore", saisie);

    public Task<ResultatComparaisonDiag?> ComparerDossierAsync(Guid id) =>
        EnvoyerLireAsync<ResultatComparaisonDiag>(HttpMethod.Post, $"api/diagnostic/dossiers/{id}/comparer", new { });

    public Task NoterAnalyseAsync(Guid id, Guid analyseId, int note) =>
        EnvoyerAsync(HttpMethod.Post, $"api/diagnostic/dossiers/{id}/analyses/{analyseId}/note", new { note });

    public Task<List<ConnaissanceDiag>?> ConnaissancesAsync(string? texte, string? code) =>
        GetAsync<List<ConnaissanceDiag>>($"api/diagnostic/connaissances?q={Uri.EscapeDataString(texte ?? "")}&code={Uri.EscapeDataString(code ?? "")}");

    public Task<ConnaissanceDiag?> AjouterConnaissanceAsync(SaisieConnaissanceDiag saisie) =>
        EnvoyerLireAsync<ConnaissanceDiag>(HttpMethod.Post, "api/diagnostic/connaissances", saisie);

    public Task InvaliderConnaissanceAsync(Guid id) => EnvoyerAsync(HttpMethod.Post, $"api/diagnostic/connaissances/{id}/invalider", new { });

    public Task<EtatDiag?> EtatDiagnosticAsync() => GetAsync<EtatDiag>("api/diagnostic/etat");
}
