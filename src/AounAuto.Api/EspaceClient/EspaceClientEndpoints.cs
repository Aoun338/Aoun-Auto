using System.Security.Claims;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

public sealed record NomClient(string? Nom);

/// <summary>Espace du client : chaque route ne lit et n'écrit que la fiche du numéro porté par le jeton.</summary>
public static class EspaceClientEndpoints
{
    public const int NomMaximum = 60;

    public static IEndpointRouteBuilder MapEspaceClient(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/client").RequireAuthorization("Client").WithTags("Espace client");

        groupe.MapPut("/nom", async (NomClient n, ClaimsPrincipal moi, AounAutoDbContext db, UserManager<Utilisateur> utilisateurs,
            EmetteurJeton emetteur, CancellationToken ct) =>
        {
            var nom = n.Nom?.Trim();
            if (string.IsNullOrEmpty(nom) || nom.Length > NomMaximum)
                return Results.BadRequest(new { erreur = $"Indiquez votre prénom ({NomMaximum} caractères au maximum)." });
            var telephone = Telephone(moi);
            var utilisateur = await utilisateurs.FindByNameAsync(telephone);
            if (utilisateur is null)
                return Results.NotFound();
            await db.Clients.Where(c => c.Telephone == telephone).ExecuteUpdateAsync(c => c.SetProperty(x => x.Nom, nom), ct);
            utilisateur.NomAffiche = nom;
            await utilisateurs.UpdateAsync(utilisateur);
            return Results.Ok(new { jeton = emetteur.Emettre(utilisateur, await utilisateurs.GetRolesAsync(utilisateur)) });
        });

        return app;
    }

    /// <summary>Numéro E.164 du client connecté (il est aussi la clé de sa fiche).</summary>
    public static string Telephone(ClaimsPrincipal moi) => moi.FindFirstValue("phone_number") ?? "";
}
