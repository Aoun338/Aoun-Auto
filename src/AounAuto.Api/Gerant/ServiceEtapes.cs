using System.Globalization;
using System.Security.Claims;
using AounAuto.Api.Achats;
using AounAuto.Api.Caisse;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using AounAuto.Infrastructure.Wallet;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

/// <summary>
/// Ce qui se passe quand une voiture change d'étape : annonce au client, sortie du stock, paiement, annulation.
/// Chaque action sur l'argent s'écrit dans le journal financier. Les contrôles de la demande restent dans la route.
/// </summary>
public sealed class ServiceEtapes(AounAutoDbContext db, MessagesClient messages, ServiceOffres offres, ServiceConsommation consommation,
    FileMisesAJourWallet wallet, TimeProvider horloge, ILogger<ServiceEtapes> journal)
{
    /// <summary>Modèle Meta à faire valider : « Bonjour {{1}}, votre voiture {{2}} est prête. Montant : {{3}} DT. »</summary>
    public const string ModeleVoiturePrete = "voiture_prete";

    /// <summary>La voiture vient de passer à « prête » : trace du montant, produits sortis du stock, message au client.</summary>
    /// <returns>Résultat de l'envoi WhatsApp : « texte », « modele » ou « échec : … ».</returns>
    public async Task<string> ApresPreteAsync(Passage passage, string? avantage, DateTimeOffset maintenant, ClaimsPrincipal moi, CancellationToken ct)
    {
        Ecrire(passage, "Montant annoncé au client", null, maintenant, moi);
        await db.SaveChangesAsync(ct);
        await SortirConsommationAsync(passage.Id, maintenant, moi, ct);
        return await AnnoncerAsync(passage, avantage, ct);
    }

    /// <summary>Encaisse une voiture prête. false = elle n'était pas prête ; un double clic ne compte pas deux fois.</summary>
    public async Task<bool> PayerAsync(Passage passage, DateTimeOffset maintenant, ClaimsPrincipal moi, CancellationToken ct)
    {
        // En une seule requête SQL : un double clic ne réécrit pas l'heure du paiement.
        await using var paiement = await db.Database.BeginTransactionAsync(ct);
        var payee = await db.Passages
            .Where(p => p.Id == passage.Id && p.Etape == EtapePassage.Prete)
            .ExecuteUpdateAsync(p => p
                .SetProperty(x => x.Etape, EtapePassage.Payee)
                .SetProperty(x => x.PayeeLe, maintenant), ct);
        if (payee == 0)
            return passage.Etape == EtapePassage.Prete; // payée entre-temps par un autre clic
        await offres.AttribuerApresPaiementAsync(passage.Id, ct); // tampons et bons gagnés, dans la même transaction
        Ecrire(passage, "Voiture payée", null, maintenant, moi);
        await db.SaveChangesAsync(ct);
        await paiement.CommitAsync(ct);
        wallet.Signaler(passage.ClientId); // nouveau tampon : la carte du téléphone suit
        return true;
    }

    /// <summary>La voiture payée redevient « prête », sans nouveau message au client. true = un bon gagné avec ce paiement est déjà utilisé.</summary>
    public async Task<bool> AnnulerPaiementAsync(Passage passage, ClaimsPrincipal moi, CancellationToken ct)
    {
        await using var annulation = await db.Database.BeginTransactionAsync(ct);
        var annulee = await db.Passages.Where(p => p.Id == passage.Id && p.Etape == EtapePassage.Payee)
            .ExecuteUpdateAsync(p => p
                .SetProperty(x => x.Etape, EtapePassage.Prete)
                .SetProperty(x => x.PayeeLe, (DateTimeOffset?)null), ct);
        if (annulee == 0)
            return false;
        // Les bons gagnés par ce paiement disparaissent ; un bon déjà utilisé reste (l'admin est prévenu).
        var bonDejaUtilise = await offres.RetirerBonsNesDuPassageAsync(passage.Id, ct);
        Ecrire(passage, "Paiement annulé", null, horloge.GetUtcNow(), moi);
        await db.SaveChangesAsync(ct);
        await annulation.CommitAsync(ct);
        wallet.Signaler(passage.ClientId); // tampons repris : la carte du téléphone suit
        return bonDejaUtilise;
    }

    /// <summary>Une voiture annoncée prête revient à l'atelier ; son montant pourra être changé. false = elle n'est plus « prête ».</summary>
    public async Task<bool> RemettreALAtelierAsync(Passage passage, EtapePassage etape, string motif, DateTimeOffset maintenant, ClaimsPrincipal moi,
        CancellationToken ct)
    {
        await using var retour = await db.Database.BeginTransactionAsync(ct);
        if (await db.Passages.Where(p => p.Id == passage.Id && p.Etape == EtapePassage.Prete)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.Etape, etape).SetProperty(x => x.PreteLe, (DateTimeOffset?)null), ct) == 0)
            return false;
        Ecrire(passage, "Remise à l'atelier après l'annonce", motif, maintenant, moi);
        await db.SaveChangesAsync(ct);
        await retour.CommitAsync(ct);
        return true;
    }

    private void Ecrire(Passage passage, string action, string? motif, DateTimeOffset le, ClaimsPrincipal moi) =>
        JournalFinancier.Ecrire(db, "Passage", passage.Id, null, action, new { passage.Vehicule.Immatriculation, Montant = passage.MontantTtc }, motif,
            CaisseEndpoints.IdDe(moi), le);

    /// <summary>
    /// Les produits de la fiche de consommation du service sortent du stock (si le réglage est actif).
    /// Un souci de stock n'empêche jamais d'annoncer la voiture : après un deuxième essai, il est montré sur la voiture.
    /// </summary>
    private async Task SortirConsommationAsync(Guid passageId, DateTimeOffset maintenant, ClaimsPrincipal moi, CancellationToken ct)
    {
        if (!await db.Reglages.AnyAsync(r => r.ConsommationAutomatique, ct) || !await db.ModuleActifAsync(ModulesGarage.AchatsStock, ct))
            return;
        for (var essai = 1; ; essai++)
        {
            db.ChangeTracker.Clear(); // les quantités sont relues à chaque essai
            try
            {
                if (await consommation.AppliquerAsync(passageId, CaisseEndpoints.IdDe(moi), maintenant, ct) > 0)
                    await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateConcurrencyException) when (essai < 2)
            {
                // Le stock vient de changer (achat, autre voiture) : un nouvel essai suffit presque toujours.
            }
            catch (Exception e) when (e is DbUpdateException or ArgumentException)
            {
                db.ChangeTracker.Clear();
                journal.LogWarning(e, "Fiche de consommation non appliquée à la voiture {Id}", passageId);
                await db.Passages.Where(p => p.Id == passageId).ExecuteUpdateAsync(p => p.SetProperty(x => x.StockNonSorti, true), ct);
                return;
            }
        }
    }

    private async Task<string> AnnoncerAsync(Passage passage, string? avantage, CancellationToken ct)
    {
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var nom = passage.Client.Nom ?? "cher client";
        var immatriculation = passage.Vehicule.Immatriculation;
        var montant = passage.MontantTtc!.Value.ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',');
        return await messages.PrevenirAsync(passage.Client,
            // Le modèle Meta reste à 3 paramètres : le nom de l'avantage n'apparaît que dans le texte libre (fenêtre de 24 h).
            $"Bonjour {nom}, votre voiture {immatriculation} est prête. Montant : {montant} DT"
            + (avantage is null ? "" : $" (avantage : {avantage})") + $". À tout à l'heure chez {nomGarage} !",
            ModeleVoiturePrete, [nom, immatriculation, montant], AuteurMessage.Gerant, ct);
    }
}
