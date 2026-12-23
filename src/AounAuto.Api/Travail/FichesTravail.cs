using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Travail;

public sealed record LigneTravailDto(Guid Id, string Section, string Libelle, string? Consigne, bool Securite, StatutLigne Statut, string? Par,
    DateTimeOffset? Le, string? Note);

public sealed record CompteRenduDto(int Kilometrage, string? Constat, string TravauxFaits, string? Pieces, string? AFairePlusTard,
    int? ProchainKilometrage, DateOnly? ProchaineDate, string? Par, DateTimeOffset Le);

public sealed record SignalementDto(Guid Id, TypeSignalement Type, string Titre, string Texte, string? Par, DateTimeOffset Le, string? Reponse,
    string? ReponduPar, DateTimeOffset? ReponduLe);


public sealed record ControlePasseDto(StatutControle Statut, int Tour, string? Par, DateTimeOffset? Le, string? Remarque, List<string> Defauts, bool AutoControle);

/// <summary>Ce que l'atelier a fait pendant un passage : ni nom du client, ni montant.</summary>
public sealed record TravailPasseDto(Guid PassageId, DateTimeOffset RecueLe, TypePoste Poste, string Travaux, EtapePassage Etape, int? Kilometrage,
    CompteRenduDto? CompteRendu, List<LigneTravailDto> Etapes, ControlePasseDto? Controle, List<string> Produits, List<SignalementDto> Signalements,
    string? Exception);

/// <summary>Règles et lectures communes aux fiches de travail et à l'historique d'une voiture.</summary>
public static class FichesTravail
{
    /// <summary>Copie la méthode du service sur la voiture si ce n'est pas encore fait.</summary>
    public static async Task AssurerAsync(AounAutoDbContext db, Passage passage, CancellationToken ct)
    {
        if (await db.LignesTravail.AnyAsync(l => l.PassageId == passage.Id, ct))
            return;
        db.LignesTravail.AddRange((await MethodeAsync(db, passage, ct)).Select(e => LigneTravail.Copier(passage.Id, e)));
    }

    public static async Task<List<EtapeTravail>> MethodeAsync(AounAutoDbContext db, Passage passage, CancellationToken ct) =>
        EtapeTravail.PourVoiture(await db.EtapesTravail.AsNoTracking().Where(e => e.Actif).ToListAsync(ct), passage.ServiceId, passage.Poste);

    /// <summary>Ce qui manque avant le contrôle qualité ; null si tout est fait ou si l'admin a rendu les étapes facultatives.</summary>
    public static async Task<string?> ManqueAsync(AounAutoDbContext db, Passage passage, CancellationToken ct)
    {
        if (!await db.Reglages.Select(r => r.EtapesObligatoires).SingleAsync(ct))
            return null;
        var lignes = await db.LignesTravail.AsNoTracking().Where(l => l.PassageId == passage.Id).OrderBy(l => l.Ordre).ToListAsync(ct);
        if (lignes.Count == 0 && (await MethodeAsync(db, passage, ct)).Count > 0)
            return "Commencez la voiture et cochez ses étapes une par une.";
        var reste = lignes.Where(l => l.Statut == StatutLigne.AFaire).ToList();
        if (reste.Count > 0)
            return $"Il reste {reste.Count} étape(s) à cocher : « {reste[0].Libelle} »" + (reste.Count > 1 ? "…" : ".");
        if (passage.Poste == TypePoste.Mecanique && !await db.ComptesRendusMecanique.AnyAsync(c => c.PassageId == passage.Id, ct))
            return "Remplissez le compte rendu : kilométrage et travaux faits.";
        return null;
    }

    public static LigneTravailDto Dto(LigneTravail l) => new(l.Id, l.Section, l.Libelle, l.Consigne, l.Securite, l.Statut, l.Par, l.Le, l.Note);

    public static CompteRenduDto Dto(CompteRenduMecanique c) => new(c.Kilometrage, c.Constat, c.TravauxFaits, c.Pieces, c.AFairePlusTard,
        c.ProchainKilometrage, c.ProchaineDate, c.Par, c.Le);

    public static SignalementDto Dto(Signalement s) => new(s.Id, s.Type, Signalement.Libelle(s.Type), s.Texte, s.Par, s.Le, s.Reponse, s.ReponduPar, s.ReponduLe);

    /// <summary>
    /// Tous les passages d'une plaque, du plus récent au plus ancien, même si la voiture a changé de propriétaire.
    /// Les espaces de la plaque ne comptent pas.
    /// </summary>
    public static async Task<List<TravailPasseDto>> HistoriqueAsync(AounAutoDbContext db, string immatriculation, CancellationToken ct)
    {
        var plaque = immatriculation.Replace(" ", "");
        var passages = await db.Passages.AsNoTracking().Where(p => p.Vehicule.Immatriculation.Replace(" ", "") == plaque)
            .OrderByDescending(p => p.RecueLe).ToListAsync(ct);
        var ids = passages.Select(p => p.Id).ToList();
        var lignes = (await db.LignesTravail.AsNoTracking().Where(l => ids.Contains(l.PassageId)).OrderBy(l => l.Ordre).ToListAsync(ct)).ToLookup(l => l.PassageId);
        var comptesRendus = await db.ComptesRendusMecanique.AsNoTracking().Where(c => ids.Contains(c.PassageId)).ToDictionaryAsync(c => c.PassageId, ct);
        var controles = await db.ControlesQualite.AsNoTracking().Where(c => ids.Contains(c.PassageId)).ToDictionaryAsync(c => c.PassageId, ct);
        var signalements = (await db.Signalements.AsNoTracking().Where(s => ids.Contains(s.PassageId)).OrderBy(s => s.Le).ToListAsync(ct)).ToLookup(s => s.PassageId);
        var exceptions = (await db.ExceptionsAtelier.AsNoTracking().Where(e => ids.Contains(e.PassageId)).ToListAsync(ct)).ToLookup(e => e.PassageId);
        var kilometrages = await db.Inspections.AsNoTracking().Where(i => ids.Contains(i.PassageId) && i.Kilometrage != null)
            .Select(i => new { i.PassageId, i.Kilometrage }).ToDictionaryAsync(i => i.PassageId, i => i.Kilometrage, ct);
        // Une sortie annulée et son annulation se compensent.
        var produits = (await db.MouvementsStock.AsNoTracking().Where(m => m.PassageId != null && ids.Contains(m.PassageId.Value))
                .Join(db.Produits, m => m.ProduitId, p => p.Id, (m, p) => new { PassageId = m.PassageId!.Value, p.Nom, p.Unite, m.Quantite }).ToListAsync(ct))
            .GroupBy(m => (m.PassageId, m.Nom, m.Unite)).Select(g => (g.Key.PassageId, g.Key.Nom, g.Key.Unite, Quantite: -g.Sum(m => m.Quantite)))
            .Where(p => p.Quantite > 0).ToLookup(p => p.PassageId);

        return passages.Select(p =>
        {
            var c = controles.GetValueOrDefault(p.Id);
            var cr = comptesRendus.GetValueOrDefault(p.Id);
            return new TravailPasseDto(p.Id, p.RecueLe, p.Poste, p.Travaux, p.Etape, cr?.Kilometrage ?? kilometrages.GetValueOrDefault(p.Id),
                cr is null ? null : Dto(cr), lignes[p.Id].Select(Dto).ToList(),
                c is null ? null : new ControlePasseDto(c.Statut, c.Tour, c.ControlePar, c.ControleLe, c.Remarque,
                    c.Defauts.Select(d => d.Note is null ? d.Libelle : $"{d.Libelle} : {d.Note}").ToList(), c.AutoControle),
                produits[p.Id].OrderBy(x => x.Nom).Select(x => $"{x.Nom} : {x.Quantite.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))} {Unite(x.Unite)}").ToList(),
                signalements[p.Id].Select(Dto).ToList(),
                exceptions[p.Id].Select(e => $"Annoncée prête sans contrôle par {e.Par ?? "un responsable"} : {e.Motif}").FirstOrDefault());
        }).ToList();
    }

    private static string Unite(Domain.Achats.UniteProduit unite) => unite.ToString().ToLowerInvariant();
}
