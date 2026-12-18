using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Diagnostic.Services;

/// <summary>
/// Base de connaissances locale, dans PostgreSQL (recherche plein texte en français). Pas de base vectorielle au départ :
/// on l'ajoutera (pgvector) seulement si la recherche par mots ne suffit plus.
/// </summary>
public sealed class ServiceConnaissances(DiagnosticDbContext db, TimeProvider horloge)
{
    public async Task<List<FicheConnaissance>> RechercherAsync(string? texte, string? code, string? marque, bool avecInvalidees, CancellationToken ct)
    {
        var requete = db.Connaissances.AsNoTracking().AsQueryable();
        if (!avecInvalidees)
            requete = requete.Where(f => !f.Invalidee);
        if (!string.IsNullOrWhiteSpace(code))
        {
            var c = code.Trim().ToUpperInvariant();
            requete = requete.Where(f => f.CodeDefaut == c);
        }
        if (!string.IsNullOrWhiteSpace(marque))
        {
            var m = marque.Trim();
            requete = requete.Where(f => f.Marque == null || EF.Functions.ILike(f.Marque, m));
        }
        if (!string.IsNullOrWhiteSpace(texte))
        {
            var t = texte.Trim();
            requete = requete.Where(f => f.Recherche.Matches(EF.Functions.WebSearchToTsQuery("french", t)));
        }
        return await requete.OrderBy(f => f.NiveauSource).ThenBy(f => f.Type).ThenByDescending(f => f.CreeLe).Take(50).ToListAsync(ct);
    }

    /// <summary>Extraits pour un dossier : définitions des codes saisis, puis cas confirmés de la même marque avec ces codes.</summary>
    public async Task<List<ExtraitConnaissance>> ExtraitsAsync(IReadOnlyCollection<string> codes, string? marque, CancellationToken ct)
    {
        if (codes.Count == 0)
            return [];
        var fiches = await db.Connaissances.AsNoTracking()
            .Where(f => !f.Invalidee && f.CodeDefaut != null && codes.Contains(f.CodeDefaut))
            .Where(f => f.Type != TypeConnaissance.CasConfirme || marque == null || f.Marque == null || f.Marque == marque)
            .OrderBy(f => f.NiveauSource).ThenByDescending(f => f.CreeLe)
            .Take(20).ToListAsync(ct);
        return fiches.Select(f => new ExtraitConnaissance(f.Titre, f.Contenu, $"{f.Source} ({NiveauxSource.Libelle(f.NiveauSource)})", f.NiveauSource)).ToList();
    }

    public async Task<FicheConnaissance> AjouterAsync(string titre, string contenu, string source, int niveau, string? code,
        string? marque, string? modele, string? motorisation, string auteur, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(titre) || titre.Length > 300)
            throw new ErreurMetier("Titre obligatoire (300 caractères au plus).");
        if (string.IsNullOrWhiteSpace(contenu) || contenu.Length > 4000)
            throw new ErreurMetier("Contenu obligatoire (4 000 caractères au plus).");
        if (string.IsNullOrWhiteSpace(source) || source.Length > 500)
            throw new ErreurMetier("La source est obligatoire : sans source, une information ne peut pas servir au diagnostic.");
        if (niveau is < NiveauxSource.Constructeur or > NiveauxSource.WebNonVerifie || niveau == NiveauxSource.CasConfirme)
            throw new ErreurMetier("Niveau de source invalide (les cas confirmés viennent seulement des dossiers clos).");
        var fiche = new FicheConnaissance
        {
            Id = Guid.NewGuid(),
            GarageId = db.GarageId,
            Type = TypeConnaissance.Documentation,
            CodeDefaut = Code(code),
            Titre = titre.Trim(),
            Contenu = contenu.Trim(),
            Source = source.Trim(),
            NiveauSource = niveau,
            Marque = Vide(marque),
            Modele = Vide(modele),
            Motorisation = Vide(motorisation),
            AjouteePar = auteur,
            CreeLe = horloge.GetUtcNow(),
        };
        db.Connaissances.Add(fiche);
        await db.SaveChangesAsync(ct);
        return fiche;
    }

    /// <summary>Une fiche fausse est invalidée (elle ne sert plus), jamais effacée : on garde la trace.</summary>
    public async Task InvaliderAsync(Guid id, string auteur, CancellationToken ct)
    {
        var fiche = await db.Connaissances.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new KeyNotFoundException();
        if (fiche.GarageId is null)
            throw new ErreurMetier("Les définitions de la norme ne s'invalident pas.");
        fiche.Invalidee = true;
        fiche.InvalideePar = auteur;
        await db.SaveChangesAsync(ct);
    }

    internal static string? Code(string? code)
    {
        var c = code?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(c) ? null : c.Length > 10 ? c[..10] : c;
    }

    private static string? Vide(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
