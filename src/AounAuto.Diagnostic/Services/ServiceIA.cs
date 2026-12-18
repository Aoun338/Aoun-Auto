using System.Diagnostics;
using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.Services;

/// <summary>Une règle métier refuse l'action ; le message est montré tel quel à l'atelier.</summary>
public sealed class ErreurMetier(string message, bool conflit = false) : Exception(message)
{
    public bool Conflit { get; } = conflit;
}

/// <summary>
/// Passage obligé de tout appel à un modèle : plafond mensuel pour les modèles payants, journal (jetons, coût, durée),
/// erreurs du fournisseur transformées en message clair. Si le fournisseur tombe, le dossier reste utilisable.
/// </summary>
public sealed class ServiceIA(DiagnosticDbContext db, IModeleDiagnostic modele, IOptions<OptionsDiagnostic> options, TimeProvider horloge)
{
    public string Fournisseur => modele.Fournisseur;

    public async Task<decimal> DepenseDuMoisAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var debut = new DateTimeOffset(maintenant.Year, maintenant.Month, 1, 0, 0, 0, TimeSpan.Zero);
        return await db.AppelsIA.Where(a => a.CreeLe >= debut).SumAsync(a => (decimal?)a.CoutUsd, ct) ?? 0m;
    }

    public Task<SortieModele> AnalyserAsync(Guid dossierId, DossierPreuves preuves, CancellationToken ct) =>
        AppelerAsync(modele, dossierId, "analyse", m => m.AnalyserAsync(preuves, ct), ct);

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct) =>
        AppelerAsync(modele, null, "carte-grise", m => m.LireCarteGriseAsync(image, typeMime, ct), ct);

    /// <summary>Appel journalisé avec un autre modèle (banc de comparaison).</summary>
    public Task<SortieModele> AppelerAvecAsync(IModeleDiagnostic autre, Guid dossierId, DossierPreuves preuves, CancellationToken ct) =>
        AppelerAsync(autre, dossierId, "comparaison", m => m.AnalyserAsync(preuves, ct), ct);

    private async Task<SortieModele> AppelerAsync(IModeleDiagnostic m, Guid? dossierId, string usage,
        Func<IModeleDiagnostic, Task<SortieModele>> appel, CancellationToken ct)
    {
        if (m.Payant && await DepenseDuMoisAsync(ct) >= options.Value.BudgetMensuelUsd)
            throw new ErreurMetier($"Plafond IA du mois atteint ({options.Value.BudgetMensuelUsd} $). L'admin peut le relever dans les réglages.", conflit: true);

        var chrono = Stopwatch.StartNew();
        var journal = new AppelIA
        {
            Id = Guid.NewGuid(),
            GarageId = db.GarageId,
            DossierId = dossierId,
            Usage = usage,
            Fournisseur = m.Fournisseur,
            Modele = "",
            CreeLe = horloge.GetUtcNow(),
        };
        try
        {
            var sortie = await appel(m);
            journal.Modele = sortie.Modele;
            journal.JetonsEntree = sortie.JetonsEntree;
            journal.JetonsSortie = sortie.JetonsSortie;
            journal.CoutUsd = sortie.CoutUsd;
            journal.Reussi = true;
            return sortie;
        }
        catch (ErreurModele ex)
        {
            journal.Erreur = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            throw new ErreurMetier(ex.Message + " Le dossier reste ouvert : vous pouvez continuer à la main.", conflit: true);
        }
        finally
        {
            journal.DureeMs = (int)chrono.ElapsedMilliseconds;
            db.AppelsIA.Add(journal);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }
}
