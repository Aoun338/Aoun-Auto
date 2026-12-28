using System.Security.Claims;
using System.Threading.RateLimiting;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Identity;

namespace AounAuto.Api.Comptes;

public sealed record DemandeCode(string? Telephone);
public sealed record ReponseCode(string Message, string? CodeSimulation);
public sealed record DemandeConnexion(string? Telephone, string? Code);
public sealed record ReponseConnexion(string Jeton, string Nom, IList<string> Roles, bool NomARenseigner);
public sealed record Moi(string Nom, string Telephone, string[] Roles);

/// <summary>Limite les demandes de code : 3 par numéro et par 10 minutes.</summary>
public sealed class LimiteurDemandesCode : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiteur = PartitionedRateLimiter.Create<string, string>(
        telephone => RateLimitPartition.GetFixedWindowLimiter(telephone, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
        }));

    public bool Autoriser(string telephone)
    {
        using var bail = _limiteur.AttemptAcquire(telephone);
        return bail.IsAcquired;
    }

    public void Dispose() => _limiteur.Dispose();
}

public static class AuthEndpoints
{
    /// <summary>Modèle Meta à faire valider, catégorie « Authentification », avec le bouton « Copier le code ».</summary>
    public const string ModeleCodeConnexion = "code_connexion";

    private const string MessageEnvoi = "Un code de connexion vient d'être envoyé sur WhatsApp.";

    private const string MessageCodeDansLaConsole = "Mode test : le code de ce compte s'affiche seulement dans la fenêtre de l'API, sur le PC.";

    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app, bool simulation)
    {
        var groupe = app.MapGroup("/api/auth").WithTags("Connexion");

        groupe.MapPost("/code", async (DemandeCode demande, ServiceConnexion connexion, LimiteurDemandesCode limiteur,
            LimiteurNouveauxNumeros nouveaux, HttpContext http, AounAutoDbContext db, IEnvoiWhatsApp envoi, ILogger<DemandeCode> journal, CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(demande.Telephone, out var telephone))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            if (!limiteur.Autoriser(telephone))
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            // Inscription ouverte : les codes vers des numéros sans compte sont plafonnés par heure.
            if (!await connexion.ACompteAsync(telephone, ct))
            {
                var limite = await db.Reglages.AsNoTracking().Select(r => r.LimiteCodesNouveauxParHeure).SingleAsync(ct);
                if (!nouveaux.Autoriser(limite))
                    return Results.Json(new { erreur = "Trop de demandes en ce moment, réessayez plus tard." },
                        statusCode: StatusCodes.Status429TooManyRequests);
            }

            var code = await connexion.DemanderCodeAsync(telephone, ct);
            // La réponse est la même que le numéro soit inscrit ou non : on ne révèle pas qui est client.
            if (code is not null && !simulation)
            {
                try
                {
                    await envoi.EnvoyerCodeConnexionAsync(telephone, ModeleCodeConnexion, "fr", code, ct);
                }
                catch (ErreurWhatsApp e)
                {
                    // Même réponse qu'en cas de succès : l'erreur ne doit pas révéler si le numéro est inscrit.
                    journal.LogError("Code de connexion non envoyé à {Telephone} : {Erreur}", telephone, e.Message);
                }
            }
            // Par un lien public (tunnel), le code d'un compte de l'équipe n'est jamais renvoyé : le numéro suffirait pour entrer comme admin.
            if (simulation && code is not null && !OrigineLocale.Est(http) && await connexion.EstDeLEquipeAsync(telephone, ct))
            {
                journal.LogWarning("Mode test, demande venue d'un lien public : code de connexion de {Telephone} = {Code}", telephone, code);
                return Results.Ok(new ReponseCode(MessageCodeDansLaConsole, null));
            }
            return Results.Ok(new ReponseCode(MessageEnvoi, simulation ? code : null));
        });

        groupe.MapPost("/connexion", async (DemandeConnexion demande, ServiceConnexion connexion,
            UserManager<Utilisateur> utilisateurs, EmetteurJeton emetteur, CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(demande.Telephone, out var telephone) || string.IsNullOrWhiteSpace(demande.Code))
                return Results.Unauthorized();

            var utilisateur = await connexion.VerifierCodeAsync(telephone, demande.Code.Trim(), ct);
            if (utilisateur is null)
                return Results.Unauthorized();

            var roles = await utilisateurs.GetRolesAsync(utilisateur);
            return Results.Ok(new ReponseConnexion(emetteur.Emettre(utilisateur, roles), utilisateur.NomAffiche, roles,
                roles.Contains(Roles.Client) && string.IsNullOrWhiteSpace(utilisateur.NomAffiche)));
        });

        groupe.MapGet("/moi", (ClaimsPrincipal moi) => new Moi(
            moi.FindFirstValue("name") ?? "",
            moi.FindFirstValue("phone_number") ?? "",
            moi.FindAll("role").Select(r => r.Value).ToArray()))
            .RequireAuthorization();

        return app;
    }
}
