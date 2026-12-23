using System.Globalization;
using System.Security.Claims;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

/// <summary>Alerte WhatsApp à l'admin quand une nouvelle commande fournisseur attend sa validation (sauf si c'est lui qui la prépare).</summary>
public sealed class AlerteCommande(AounAutoDbContext db, IEnvoiWhatsApp envoi, IConfiguration configuration, ILogger<AlerteCommande> journal)
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « Commande fournisseur à valider : {{1}}, {{2}} produit(s). Ouvrez l'appli pour décider. »</summary>
    public const string Modele = "commande_a_valider";

    public async Task PrevenirAdminAsync(CommandeFournisseur commande, ClaimsPrincipal? moi, CancellationToken ct)
    {
        if (moi?.IsInRole(Roles.Admin) == true)
            return;
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : commande {Numero} visible seulement dans l'appli", commande.Numero);
            return;
        }
        var fournisseur = commande.FournisseurId is { } id
            ? await db.Fournisseurs.AsNoTracking().Where(f => f.Id == id).Select(f => f.Nom).SingleOrDefaultAsync(ct)
            : null;
        try
        {
            await envoi.EnvoyerModeleAsync(admin, Modele, "fr",
                [fournisseur ?? "fournisseur à choisir", commande.Lignes.Count.ToString(CultureInfo.InvariantCulture)], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte de la commande {Numero} non envoyée à l'admin ; elle reste visible dans l'appli", commande.Numero);
        }
    }
}

/// <summary>
/// Prépare les commandes fournisseurs : chaque produit sous son seuil, pas déjà commandé, rejoint la commande « à valider »
/// de son fournisseur habituel. Rien n'est envoyé ni engagé : l'admin valide. Lancé toutes les 5 minutes et depuis la page Commandes.
/// </summary>
public sealed class PreparationCommandes(AounAutoDbContext db, AlerteCommande alerte, TimeProvider horloge, ILogger<PreparationCommandes> journal)
{
    [AutomaticRetry(Attempts = 0)] // le passage suivant s'en charge
    [DisableConcurrentExecution(60)]
    public Task ExecuterAsync(CancellationToken ct) => PreparerAsync(ct);

    /// <summary>Renvoie le nombre de produits ajoutés aux commandes à valider.</summary>
    public async Task<int> PreparerAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var limite = maintenant.AddDays(-Produit.JoursEcarte);

        // Un produit écarté dont le stock est remonté (ou dont le délai est passé) sera proposé à la prochaine baisse.
        await db.Produits.Where(p => p.CommandeEcarteeLe != null
                && (p.CommandeEcarteeLe < limite || p.SeuilMinimum == null || p.Quantite > p.SeuilMinimum))
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.CommandeEcarteeLe, (DateTimeOffset?)null), ct);

        var bas = await db.Produits.AsNoTracking()
            .Where(p => p.Actif && p.SeuilMinimum != null && p.Quantite <= p.SeuilMinimum && p.CommandeEcarteeLe == null)
            .OrderBy(p => p.Nom).ToDictionaryAsync(p => p.Id, ct);
        var brouillons = await db.CommandesFournisseur.Include(c => c.Lignes).Where(c => c.Statut == StatutCommande.AValider).ToListAsync(ct);
        var attendus = (await db.LignesCommande.AsNoTracking()
            .Where(l => l.ProduitId != null && l.QuantiteRecue < l.Quantite && db.CommandesFournisseur.Any(c => c.Id == l.CommandeId
                && (c.Statut == StatutCommande.Validee || c.Statut == StatutCommande.Envoyee || c.Statut == StatutCommande.RecueEnPartie)))
            .Select(l => l.ProduitId!.Value).ToListAsync(ct)).ToHashSet();
        var actifs = (await db.Fournisseurs.AsNoTracking().Where(f => f.Actif).Select(f => f.Id).ToListAsync(ct)).ToHashSet();
        Guid? FournisseurDe(Produit p) => p.FournisseurId is { } f && actifs.Contains(f) ? f : null;

        // Les lignes que personne n'a touchées suivent le stock ; un produit qui a reçu son fournisseur habituel change de commande.
        foreach (var commande in brouillons)
            foreach (var ligne in commande.Lignes.Where(l => l.Automatique && l.ProduitId is not null).ToList())
            {
                if (!bas.TryGetValue(ligne.ProduitId!.Value, out var p) || attendus.Contains(p.Id)
                    || (commande.FournisseurId is null && FournisseurDe(p) is not null))
                    commande.Retirer(ligne.Id);
                else
                    commande.Recalculer(ligne.Id, QuantiteACommander.Pour(p));
            }

        var dejaPrepares = brouillons.SelectMany(c => c.Lignes).Select(l => l.ProduitId).ToHashSet();
        var nouvelles = new List<CommandeFournisseur>();
        var ajoutes = 0;
        foreach (var p in bas.Values.Where(p => !attendus.Contains(p.Id) && !dejaPrepares.Contains(p.Id)))
        {
            var fournisseurId = FournisseurDe(p);
            var commande = brouillons.FirstOrDefault(c => c.FournisseurId == fournisseurId);
            if (commande is null)
            {
                commande = CommandeFournisseur.Creer(fournisseurId, null, maintenant);
                db.CommandesFournisseur.Add(commande);
                brouillons.Add(commande);
                nouvelles.Add(commande);
            }
            if (commande.Lignes.Count >= CommandeFournisseur.LignesMaximum)
                continue; // la suite partira dans la commande suivante
            commande.Ajouter(p.Id, p.Nom, QuantiteACommander.Pour(p), await DernierPrixAsync(db, p.Id, ct), automatique: true);
            ajoutes++;
        }
        db.CommandesFournisseur.RemoveRange(brouillons.Where(c => c.Lignes.Count == 0));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e)
        {
            // Quelqu'un modifie une commande au même instant : le prochain passage reprend le calcul.
            journal.LogInformation(e, "Commandes fournisseurs modifiées pendant la préparation : reprise au prochain passage");
            db.ChangeTracker.Clear();
            return 0;
        }
        foreach (var commande in nouvelles)
            await alerte.PrevenirAdminAsync(commande, null, ct);
        return ajoutes;
    }

    /// <summary>Prix TTC d'une unité au dernier achat non annulé ; null si le produit n'a jamais été acheté avec un prix.</summary>
    internal static async Task<decimal?> DernierPrixAsync(AounAutoDbContext db, Guid produitId, CancellationToken ct)
    {
        var ligne = await (from l in db.LignesAchat.AsNoTracking()
                           join a in db.Achats.AsNoTracking() on l.AchatId equals a.Id
                           where l.ProduitId == produitId && a.Statut != StatutAchat.Annule && l.TotalTtc > 0
                           orderby a.Date descending, a.CreeLe descending
                           select l).FirstOrDefaultAsync(ct);
        return ligne?.CoutUnitaire;
    }

    /// <summary>
    /// Quantités reçues des commandes touchées par un achat, recalculées depuis les achats non annulés. À appeler avant SaveChanges :
    /// <paramref name="nouveau"/> est l'achat en cours de création, <paramref name="annule"/> celui en cours d'annulation.
    /// </summary>
    internal static async Task MettreAJourReceptionsAsync(AounAutoDbContext db, IEnumerable<Guid?> lignesCommande, Achat? nouveau, Guid? annule,
        DateTimeOffset le, CancellationToken ct)
    {
        var touchees = lignesCommande.Where(l => l is not null).Select(l => l!.Value).Distinct().ToList();
        if (touchees.Count == 0)
            return;
        var commandes = await db.CommandesFournisseur.Include(c => c.Lignes).Where(c => c.Lignes.Any(l => touchees.Contains(l.Id))).ToListAsync(ct);
        var ids = commandes.SelectMany(c => c.Lignes).Select(l => l.Id).ToList();
        var recu = await db.LignesAchat.AsNoTracking()
            .Where(l => l.LigneCommandeId != null && ids.Contains(l.LigneCommandeId.Value) && l.AchatId != annule
                && db.Achats.Any(a => a.Id == l.AchatId && a.Statut != StatutAchat.Annule))
            .GroupBy(l => l.LigneCommandeId!.Value).Select(g => new { g.Key, Total = g.Sum(l => l.Quantite) })
            .ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        foreach (var l in nouveau?.Lignes.Where(l => l.LigneCommandeId is not null) ?? [])
            recu[l.LigneCommandeId!.Value] = recu.GetValueOrDefault(l.LigneCommandeId.Value) + l.Quantite;
        foreach (var c in commandes)
            c.MettreAJourReception(recu, le);
    }
}
