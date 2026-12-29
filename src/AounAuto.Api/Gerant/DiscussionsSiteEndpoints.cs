using AounAuto.Api.Comptes;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record DiscussionResume(Guid Id, string? Nom, string? Telephone, bool TelephoneVerifie, string? Voiture, StatutConversation Statut,
    bool AttendReponse, string? Raison, string? DernierMessage, DateTimeOffset DernierMessageLe);
public sealed record MessageDiscussionDto(Guid Id, AuteurMessage Auteur, string Texte, bool Photo, DateTimeOffset Le);
public sealed record DiscussionDetail(DiscussionResume Discussion, List<MessageDiscussionDto> Messages);

/// <summary>Discussions du chat du site, vues par le garage (même module d'accès que les messages WhatsApp).</summary>
public static class DiscussionsSiteEndpoints
{
    public static IEndpointRouteBuilder MapDiscussionsSite(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/discussions-site").RequireAuthorization(AccesModuleHandler.Politique(Modules.Messages)).WithTags("Gérant");

        groupe.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var discussions = await db.DiscussionsSite.AsNoTracking().OrderByDescending(d => d.AttendReponse).ThenByDescending(d => d.DernierMessageLe)
                .Take(200).ToListAsync(ct);
            var ids = discussions.Select(d => d.Id).ToList();
            var derniers = await db.MessagesSite.AsNoTracking().Where(m => ids.Contains(m.DiscussionId)).GroupBy(m => m.DiscussionId)
                .Select(g => g.OrderByDescending(m => m.Numero).Select(m => new { m.DiscussionId, Texte = m.PhotoFichier != null ? "Photo" : m.Texte }).First())
                .ToDictionaryAsync(m => m.DiscussionId, m => m.Texte, ct);
            return discussions.Select(d => Resume(d, derniers.GetValueOrDefault(d.Id))).ToList();
        });

        groupe.MapGet("/{id:guid}", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var d = await db.DiscussionsSite.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (d is null)
                return Results.NotFound();
            var messages = await db.MessagesSite.AsNoTracking().Where(m => m.DiscussionId == id).OrderBy(m => m.Numero)
                .Select(m => new MessageDiscussionDto(m.Id, m.Auteur, m.Texte, m.PhotoFichier != null, m.Le)).ToListAsync(ct);
            return Results.Ok(new DiscussionDetail(Resume(d, messages.LastOrDefault()?.Texte), messages));
        });

        groupe.MapGet("/photos/{id:guid}", async (Guid id, AounAutoDbContext db, IStockagePhotos stockage, CancellationToken ct) =>
        {
            var m = await db.MessagesSite.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.PhotoFichier != null, ct);
            return m is null || stockage.Ouvrir(m.PhotoFichier!) is not { } flux ? Results.NotFound() : Results.File(flux, m.PhotoType!);
        });

        groupe.MapPost("/{id:guid}/reponse", async (Guid id, ReponseGerant reponse, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var texte = reponse.Texte?.Trim();
            if (string.IsNullOrEmpty(texte))
                return Results.BadRequest(new { erreur = "Le message est vide." });
            if (texte.Length > MessageSite.TexteMaximum)
                return Results.BadRequest(new { erreur = $"Message trop long ({MessageSite.TexteMaximum} caractères au maximum)." });
            var d = await db.DiscussionsSite.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (d is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            db.MessagesSite.Add(new MessageSite { DiscussionId = id, Auteur = AuteurMessage.Gerant, Texte = texte, Le = maintenant });
            // Le gérant a pris la main : l'assistant se tait dans cette discussion.
            (d.Statut, d.AttendReponse, d.RaisonATraiter, d.DernierMessageLe) = (StatutConversation.Gerant, false, null, maintenant);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Client rappelé ou demande réglée : l'assistant reprend.
        groupe.MapPost("/{id:guid}/traitee", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var d = await db.DiscussionsSite.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (d is null)
                return Results.NotFound();
            (d.Statut, d.AttendReponse, d.RaisonATraiter) = (StatutConversation.Agent, false, null);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static DiscussionResume Resume(DiscussionSite d, string? dernier) => new(d.Id, d.Nom, d.Telephone, d.TelephoneVerifie, d.Voiture, d.Statut,
        d.AttendReponse, d.RaisonATraiter, string.IsNullOrEmpty(dernier) ? "Photo" : dernier, d.DernierMessageLe);
}
