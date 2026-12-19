using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using AounAuto.Diagnostic.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.Api;

public sealed record SaisiePlaque(string? Plaque, Guid? VehiculeAtelierId);

public sealed record SaisieChamp(string? Nom, string? Valeur);

/// <summary>Formulaire de la fiche : clé d'information (marque, modele, energie…) → valeur ; vide = inchangé.</summary>
public sealed record SaisieIdentite(Dictionary<string, string?>? Champs);

public sealed record SaisieDossier(Guid FicheId, Guid? PassageAtelierId, string? Plainte, int? Kilometrage);

public sealed record SaisieObservation(TypeObservation Type, string? Texte, string? Valeur, string? Unite,
    SourceInfo Source = SourceInfo.Saisie, MomentObservation Moment = MomentObservation.AvantReparation);

public sealed record SaisieNote(int Note);

public sealed record SaisieConnaissance(string? Titre, string? Contenu, string? Source, int Niveau, string? Code,
    string? Marque, string? Modele, string? Motorisation);

public sealed record ConnaissanceVue(Guid Id, bool Commune, TypeConnaissance Type, string? CodeDefaut, string Titre, string Contenu,
    string? Marque, string? Modele, string? Motorisation, string Source, int NiveauSource, string Niveau, bool Invalidee,
    Guid? DossierId, string? AjouteePar, DateTimeOffset CreeLe);

public sealed record EtatDiagnostic(string Fournisseur, bool Payant, bool ComparaisonActive, decimal BudgetMensuelUsd, decimal DepenseDuMoisUsd,
    string? Modele, VerificationOllama? Ollama);

public sealed record LigneCout(string Fournisseur, string Modele, int Appels, int Echecs, long JetonsEntree, long JetonsSortie, decimal CoutUsd);

public sealed record CoutsDuMois(int Annee, int Mois, decimal BudgetMensuelUsd, decimal TotalUsd, IReadOnlyList<LigneCout> Lignes);

/// <summary>
/// API du module Diagnostic, sous /api/diagnostic. La politique d'accès est donnée par l'application hôte
/// (module « diagnostic » de la page Accès des profils) : le module ne connaît pas les rôles de l'appli.
/// </summary>
public static class DiagnosticEndpoints
{
    public const string PolitiqueLimite = "diagnostic-ia";

    public static RouteGroupBuilder MapDiagnostic(this IEndpointRouteBuilder app, string politique)
    {
        var g = app.MapGroup("/api/diagnostic").RequireAuthorization(politique).AddEndpointFilter<FiltreErreurs>().WithTags("Diagnostic");

        // Identification du véhicule (registre plaque → véhicule)
        g.MapGet("/vehicules", async (string? plaque, ServiceIdentite s, CancellationToken ct) =>
            await s.TrouverAsync(plaque ?? "", ct) is { } fiche ? Results.Ok(fiche) : Results.NotFound());
        g.MapGet("/vehicules/{id:guid}", (Guid id, ServiceIdentite s, CancellationToken ct) => s.LireAsync(id, ct));
        g.MapPost("/vehicules", (SaisiePlaque saisie, ServiceIdentite s, CancellationToken ct) =>
            s.OuvrirAsync(saisie.Plaque ?? "", saisie.VehiculeAtelierId, ct));
        g.MapPost("/vehicules/{id:guid}/champs", (Guid id, SaisieChamp saisie, HttpContext http, ServiceIdentite s, CancellationToken ct) =>
            s.SaisirAsync(id, saisie.Nom ?? "", saisie.Valeur ?? "", Auteur(http), ct));
        g.MapPut("/vehicules/{id:guid}/identite", (Guid id, SaisieIdentite saisie, HttpContext http, ServiceIdentite s, CancellationToken ct) =>
            s.SaisirPlusieursAsync(id, saisie.Champs ?? [], Auteur(http), ct));
        g.MapPost("/vehicules/{id:guid}/champs/{champId:guid}/confirmer", (Guid id, Guid champId, HttpContext http, ServiceIdentite s, CancellationToken ct) =>
            s.ConfirmerAsync(id, champId, Auteur(http), ct));
        g.MapPost("/vehicules/{id:guid}/champs/{champId:guid}/rejeter", (Guid id, Guid champId, ServiceIdentite s, CancellationToken ct) =>
            s.RejeterAsync(id, champId, ct));
        g.MapPost("/vehicules/{id:guid}/carte-grise", async (Guid id, IFormFile? photo, ServiceIdentite s, CancellationToken ct) =>
        {
            if (photo is null || photo.Length == 0)
                throw new ErreurMetier("Ajoutez la photo de la carte grise.");
            if (photo.Length > ServiceIdentite.TaillePhotoMaximum)
                throw new ErreurMetier("Photo trop lourde (8 Mo au plus).");
            using var memoire = new MemoryStream();
            await photo.CopyToAsync(memoire, ct);
            return await s.LireCarteGriseAsync(id, memoire.ToArray(), ct);
        }).DisableAntiforgery() // appel authentifié par jeton Bearer, pas par cookie : pas de risque CSRF
          .RequireRateLimiting(PolitiqueLimite);
        g.MapGet("/vin/{vin}", (string vin) => Vin.Lire(vin) is { FormatValide: true } lecture
            ? Results.Ok(lecture) : Results.BadRequest(new { erreur = Vin.Lire(vin).Erreur }));

        // Dossiers
        g.MapGet("/dossiers", (EtatDossier? etat, Guid? ficheId, ServiceDossiers s, CancellationToken ct) => s.ListerAsync(etat, ficheId, ct));
        g.MapPost("/dossiers", (SaisieDossier saisie, HttpContext http, ServiceDossiers s, CancellationToken ct) =>
            s.OuvrirAsync(saisie.FicheId, saisie.PassageAtelierId, saisie.Plainte, saisie.Kilometrage, Auteur(http), ct));
        g.MapGet("/dossiers/{id:guid}", (Guid id, ServiceDossiers s, CancellationToken ct) => s.LireAsync(id, ct));
        g.MapPost("/dossiers/{id:guid}/observations", (Guid id, SaisieObservation o, HttpContext http, ServiceDossiers s, CancellationToken ct) =>
            s.AjouterObservationAsync(id, o.Type, o.Texte, o.Valeur, o.Unite, o.Source, o.Moment, Auteur(http), ct));
        g.MapPost("/dossiers/{id:guid}/analyser", (Guid id, ServiceDossiers s, CancellationToken ct) => s.AnalyserAsync(id, ct))
            .RequireRateLimiting(PolitiqueLimite);
        g.MapPost("/dossiers/{id:guid}/clore", (Guid id, SaisieCloture saisie, HttpContext http, ServiceDossiers s, CancellationToken ct) =>
            s.CloreAsync(id, saisie, Auteur(http), ct));
        g.MapPost("/dossiers/{id:guid}/comparer", async (Guid id, BancComparaison banc, ServiceDossiers s, CancellationToken ct) =>
        {
            var ajoutees = await banc.ExecuterAsync(id, ct);
            return new { ajoutees, dossier = await s.LireAsync(id, ct) };
        }).RequireRateLimiting(PolitiqueLimite);
        g.MapPost("/dossiers/{id:guid}/analyses/{analyseId:guid}/note", async (Guid id, Guid analyseId, SaisieNote saisie, ServiceDossiers s, CancellationToken ct) =>
        {
            await s.NoterAsync(id, analyseId, saisie.Note, ct);
            return Results.NoContent();
        });

        // Base de connaissances locale
        g.MapGet("/connaissances", async (string? q, string? code, string? marque, bool? invalidees, ServiceConnaissances s, CancellationToken ct) =>
            (await s.RechercherAsync(q, code, marque, invalidees ?? false, ct)).Select(Vue).ToList());
        g.MapPost("/connaissances", async (SaisieConnaissance c, HttpContext http, ServiceConnaissances s, CancellationToken ct) =>
            Vue(await s.AjouterAsync(c.Titre ?? "", c.Contenu ?? "", c.Source ?? "", c.Niveau, c.Code, c.Marque, c.Modele, c.Motorisation, Auteur(http), ct)));
        g.MapPost("/connaissances/{id:guid}/invalider", async (Guid id, HttpContext http, ServiceConnaissances s, CancellationToken ct) =>
        {
            await s.InvaliderAsync(id, Auteur(http), ct);
            return Results.NoContent();
        });

        // Coûts et état
        g.MapGet("/etat", async (IModeleDiagnostic modele, BancComparaison banc, ServiceIA ia, EtatOllama ollama, IOptions<OptionsDiagnostic> options, CancellationToken ct) =>
        {
            var o = options.Value;
            var nom = modele.Fournisseur switch { "ollama" => o.ModeleOllama, "claude" => o.ModeleClaude, _ => null };
            return new EtatDiagnostic(modele.Fournisseur, modele.Payant, banc.Actif, o.BudgetMensuelUsd, await ia.DepenseDuMoisAsync(ct), nom,
                modele.Fournisseur == "ollama" ? await ollama.VerifierAsync(ct) : null);
        });
        g.MapGet("/couts", async (DiagnosticDbContext db, IOptions<OptionsDiagnostic> options, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var debut = new DateTimeOffset(maintenant.Year, maintenant.Month, 1, 0, 0, 0, TimeSpan.Zero);
            var appels = await db.AppelsIA.AsNoTracking().Where(a => a.CreeLe >= debut).ToListAsync(ct);
            var lignes = appels.GroupBy(a => (a.Fournisseur, a.Modele))
                .Select(x => new LigneCout(x.Key.Fournisseur, x.Key.Modele, x.Count(), x.Count(a => !a.Reussi),
                    x.Sum(a => (long)a.JetonsEntree), x.Sum(a => (long)a.JetonsSortie), x.Sum(a => a.CoutUsd)))
                .OrderByDescending(l => l.CoutUsd).ToList();
            return new CoutsDuMois(debut.Year, debut.Month, options.Value.BudgetMensuelUsd, lignes.Sum(l => l.CoutUsd), lignes);
        });

        return g;
    }

    private static string Auteur(HttpContext http) => http.User.Identity?.Name is { Length: > 0 } nom ? nom : "inconnu";

    private static ConnaissanceVue Vue(FicheConnaissance f) => new(f.Id, f.GarageId is null, f.Type, f.CodeDefaut, f.Titre, f.Contenu,
        f.Marque, f.Modele, f.Motorisation, f.Source, f.NiveauSource, NiveauxSource.Libelle(f.NiveauSource), f.Invalidee,
        f.DossierId, f.AjouteePar, f.CreeLe);

    /// <summary>Erreurs métier en JSON <c>{ erreur }</c>, comme le reste de l'API.</summary>
    private sealed class FiltreErreurs : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            try
            {
                return await next(context);
            }
            catch (ErreurMetier e)
            {
                return e.Conflit ? Results.Conflict(new { erreur = e.Message }) : Results.BadRequest(new { erreur = e.Message });
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound();
            }
        }
    }
}
