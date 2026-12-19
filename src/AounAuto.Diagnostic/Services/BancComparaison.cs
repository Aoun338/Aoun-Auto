using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.Services;

/// <summary>
/// Banc de comparaison (préparé, coupé par défaut : « Diagnostic:Comparaison:Actif »). Rejoue un dossier anonymisé sur
/// d'autres modèles (gratuits via Ollama, payants via une API compatible OpenAI) et garde leurs réponses à côté du dossier.
/// Elles ne sont jamais montrées comme réponse ; le mécanicien les note une fois la panne confirmée.
/// </summary>
public sealed class BancComparaison(
    DiagnosticDbContext db, ServiceDossiers dossiers, ServiceIA ia, IHttpClientFactory http,
    IOptions<OptionsDiagnostic> options, IConfiguration configuration)
{
    public bool Actif => options.Value.Comparaison.Actif && options.Value.Comparaison.Fournisseurs.Count > 0;

    /// <summary>Nombre d'analyses de comparaison ajoutées. Un fournisseur en panne n'arrête pas les autres.</summary>
    public async Task<int> ExecuterAsync(Guid dossierId, CancellationToken ct)
    {
        if (!Actif)
            throw new ErreurMetier("Le banc de comparaison n'est pas activé.", conflit: true);
        var d = await dossiers.Charger(dossierId, suivi: true, ct);
        var preuves = await dossiers.PreuvesAsync(d, anonymiser: true, ct);
        var ajoutees = 0;
        foreach (var reglage in options.Value.Comparaison.Fournisseurs)
        {
            IModeleDiagnostic modele = reglage.Type == "openai"
                ? new ModeleCompatibleOpenAI(http.CreateClient("diagnostic-comparaison"), reglage,
                    reglage.CleApiConfig is null ? null : configuration[reglage.CleApiConfig])
                : new ModeleOllamaComparaison(http.CreateClient("diagnostic-comparaison"), reglage);
            try
            {
                var sortie = await ia.AppelerAvecAsync(modele, d.Id, preuves, ct);
                dossiers.Enregistrer(d, sortie, preuves, comparaison: true);
                ajoutees++;
            }
            catch (ErreurMetier)
            {
                // Déjà inscrit au journal des appels ; on passe au fournisseur suivant.
            }
        }
        await db.SaveChangesAsync(ct);
        return ajoutees;
    }
}

/// <summary>Un modèle Ollama du banc (gratuit, local), avec son adresse et son nom propres.</summary>
internal sealed class ModeleOllamaComparaison(HttpClient http, FournisseurComparaison reglage) : IModeleDiagnostic
{
    public string Fournisseur => reglage.Nom;
    public bool Payant => false;

    public Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct) =>
        ModeleOllamaDiagnostic.AppelerAsync(reglage.Url, reglage.Modele, PromptDiagnostic.Consignes, PromptDiagnostic.Message(dossier),
            null, PromptDiagnostic.SchemaAnalyse(), http, reglage.Nom, ct);

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct) =>
        throw new ErreurModele("Le banc de comparaison ne lit pas les cartes grises.");
}
