namespace AounAuto.Diagnostic.IA;

/// <summary>Un modèle capable d'analyser un dossier de preuves et de lire une carte grise. Changer de modèle = changer de réglage.</summary>
public interface IModeleDiagnostic
{
    string Fournisseur { get; }

    /// <summary>Un modèle payant passe par le plafond mensuel.</summary>
    bool Payant { get; }

    Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct);

    Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct);
}

/// <summary>Le fournisseur ne répond pas ou répond mal.</summary>
public sealed class ErreurModele(string message, Exception? interne = null) : Exception(message, interne);
