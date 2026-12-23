using System.Globalization;
using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Matin;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Reparations;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Reparations;

/// <summary>Messages des devis (au client et au propriétaire) et report du total accepté sur la voiture.</summary>
public sealed class ServiceDevis(AounAutoDbContext db, MessagesClient messages, IEnvoiWhatsApp envoi, IConfiguration configuration,
    TimeProvider horloge, ILogger<ServiceDevis> journal)
{
    /// <summary>
    /// Modèle Meta à faire valider (Utilité) : « Bonjour {{1}}, voici le devis de votre voiture {{2}} : {{3}} DT.
    /// Pour voir le détail et répondre : {{4}} (valable jusqu'au {{5}}). »
    /// </summary>
    public const string ModeleClient = "devis_a_accepter";

    /// <summary>Modèle Meta à faire valider (Utilité) : « Devis à valider : {{1}} a préparé celui de {{2}} : {{3}} DT. Ouvrez l'appli pour le valider. »</summary>
    public const string ModeleAValider = "devis_a_valider";

    /// <summary>Modèle Meta à faire valider (Utilité) : « Devis de {{1}} ({{2}} DT) : le client a {{3}}. »</summary>
    public const string ModeleReponse = "devis_reponse";

    public DateOnly Aujourdhui => HeureTunisie.Jour(horloge.GetUtcNow());

    /// <summary>Adresse du site client : SiteClient:Origine, sinon celle déjà donnée pour Google Wallet (production), sinon le poste de développement.</summary>
    public string Lien(string jeton)
    {
        var origine = configuration["SiteClient:Origine"] is { Length: > 0 } s ? s
            : configuration["GoogleWallet:Origine"] is { Length: > 0 } g ? g : "http://localhost:3000";
        return $"{origine.TrimEnd('/')}/devis/{jeton}";
    }

    /// <summary>Envoie le devis au client et garde le résultat sur le devis. Un échec n'annule pas la validation : l'écran propose de renvoyer.</summary>
    public async Task<string> EnvoyerAuClientAsync(Devis devis, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule).SingleAsync(p => p.Id == devis.PassageId, ct);
        var nom = passage.Client.Nom ?? "cher client";
        var montant = Dinars(devis.Total);
        var lien = Lien(devis.Jeton!);
        var fin = devis.ValableJusquau!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var resultat = await messages.PrevenirAsync(passage.Client,
            $"Bonjour {nom}, voici le devis de votre voiture {passage.Vehicule.Immatriculation} : {montant} DT. "
            + $"Pour voir le détail et répondre : {lien} (valable jusqu'au {fin}).",
            ModeleClient, [nom, passage.Vehicule.Immatriculation, montant, lien, fin], AuteurMessage.Gerant, ct);
        devis.NoterEnvoi(resultat);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            journal.LogWarning("Devis {Numero} : le client a répondu avant que le résultat de l'envoi soit noté", devis.Numero);
        }
        return resultat;
    }

    /// <summary>Prévient le propriétaire qu'un devis attend sa validation (sauf s'il l'a préparé lui-même).</summary>
    public async Task PrevenirAValiderAsync(Devis devis, ClaimsPrincipal moi, CancellationToken ct)
    {
        if (!moi.IsInRole(Roles.Admin))
            await PrevenirAdminAsync(ModeleAValider, [moi.Identity?.Name ?? "L'équipe", await VoitureAsync(devis, ct), Dinars(devis.Total)], devis, ct);
    }

    public async Task PrevenirReponseAsync(Devis devis, CancellationToken ct) =>
        await PrevenirAdminAsync(ModeleReponse, [await VoitureAsync(devis, ct), Dinars(devis.Total),
            devis.Statut == StatutDevis.Accepte ? "accepté" : devis.Motif is null ? "refusé" : $"refusé ({devis.Motif})"], devis, ct);

    private async Task PrevenirAdminAsync(string modele, IReadOnlyList<string> parametres, Devis devis, CancellationToken ct)
    {
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : devis {Numero} visible seulement dans l'appli", devis.Numero);
            return;
        }
        try
        {
            await envoi.EnvoyerModeleAsync(admin, modele, "fr", parametres, ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte {Modele} du devis {Numero} non envoyée ; le devis reste visible dans l'appli", modele, devis.Numero);
        }
    }

    /// <summary>
    /// Sauvegarde un changement qui touche aux devis acceptés d'une voiture, et garde le montant de la voiture égal à leur total.
    /// Un montant saisi à la main (ou une voiture avec un avantage) n'est jamais remplacé.
    /// </summary>
    public async Task SauverAvecMontantAsync(Devis devis, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Deux devis de la même voiture acceptés en même temps : l'un après l'autre.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Passages\" WHERE \"Id\" = {devis.PassageId} FOR UPDATE", ct);
        var avant = await TotalAccepteAsync(devis.PassageId, ct);
        await db.SaveChangesAsync(ct);
        var apres = await TotalAccepteAsync(devis.PassageId, ct);
        if (avant != apres)
        {
            decimal? ancien = avant == 0 ? null : avant;
            decimal? nouveau = apres == 0 ? null : apres;
            await db.Passages.Where(p => p.Id == devis.PassageId && p.BonId == null && p.MontantTtc == ancien
                    && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.MontantTtc, nouveau), ct);
        }
        await transaction.CommitAsync(ct);
    }

    private async Task<decimal> TotalAccepteAsync(Guid passageId, CancellationToken ct) =>
        await db.Devis.AsNoTracking().Where(d => d.PassageId == passageId && d.Statut == StatutDevis.Accepte).SumAsync(d => (decimal?)d.Total, ct) ?? 0m;

    private async Task<string> VoitureAsync(Devis devis, CancellationToken ct)
    {
        var v = await db.Passages.AsNoTracking().Where(p => p.Id == devis.PassageId)
            .Select(p => new { p.Vehicule.Modele, p.Vehicule.Immatriculation }).SingleAsync(ct);
        return string.IsNullOrWhiteSpace(v.Modele) ? v.Immatriculation : $"{v.Modele} {v.Immatriculation}";
    }

    /// <summary>« 340,000 », sans l'unité (elle est écrite dans le modèle).</summary>
    private static string Dinars(decimal montant) => PageDuMatin.Montant(montant)[..^3];
}
