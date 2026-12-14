namespace AounAuto.Infrastructure.Atelier;

/// <summary>Fichiers des photos d'inspection. Les noms sont générés par l'appli, jamais repris du téléphone.</summary>
public interface IStockagePhotos
{
    Task EnregistrerAsync(string fichier, Stream contenu, CancellationToken ct);
    Stream? Ouvrir(string fichier);
    void Supprimer(string fichier);
}

/// <summary>
/// Photos rangées dans un dossier du serveur (volume Docker « photos » en production, copié par la sauvegarde quotidienne).
/// Sous-dossier par mois pour garder des dossiers de taille raisonnable.
/// </summary>
public sealed class StockagePhotosDisque(string dossier) : IStockagePhotos
{
    public string Dossier { get; } = Path.GetFullPath(dossier);

    public async Task EnregistrerAsync(string fichier, Stream contenu, CancellationToken ct)
    {
        var chemin = Chemin(fichier);
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        var temporaire = chemin + ".partiel";
        await using (var sortie = File.Create(temporaire))
            await contenu.CopyToAsync(sortie, ct);
        File.Move(temporaire, chemin);
    }

    public Stream? Ouvrir(string fichier)
    {
        var chemin = Chemin(fichier);
        return File.Exists(chemin) ? File.OpenRead(chemin) : null;
    }

    public void Supprimer(string fichier)
    {
        var chemin = Chemin(fichier);
        if (File.Exists(chemin))
            File.Delete(chemin);
    }

    /// <summary>« 2026-12/xxxx.jpg » → chemin absolu, refusé s'il sort du dossier.</summary>
    private string Chemin(string fichier)
    {
        var chemin = Path.GetFullPath(Path.Combine(Dossier, fichier));
        if (!chemin.StartsWith(Dossier + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Nom de fichier invalide.", nameof(fichier));
        return chemin;
    }
}

/// <summary>Reconnaît une image à ses premiers octets (le type annoncé par le navigateur ne prouve rien).</summary>
public static class FormatImage
{
    /// <summary>Renvoie (type MIME, extension) ou null si ce n'est pas un JPEG, PNG ou WebP.</summary>
    public static (string Type, string Extension)? Detecter(ReadOnlySpan<byte> debut)
    {
        if (debut.Length >= 3 && debut[0] == 0xFF && debut[1] == 0xD8 && debut[2] == 0xFF)
            return ("image/jpeg", "jpg");
        if (debut.Length >= 8 && debut[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return ("image/png", "png");
        if (debut.Length >= 12 && debut[..4].SequenceEqual("RIFF"u8) && debut[8..12].SequenceEqual("WEBP"u8))
            return ("image/webp", "webp");
        return null;
    }
}

/// <summary>Factures et justificatifs d'achat (photos ou PDF), rangés à part des photos d'inspection.</summary>
public interface IStockageFactures : IStockagePhotos;

public sealed class StockageFacturesDisque(string dossier) : IStockageFactures
{
    private readonly StockagePhotosDisque _disque = new(dossier);

    public Task EnregistrerAsync(string fichier, Stream contenu, CancellationToken ct) => _disque.EnregistrerAsync(fichier, contenu, ct);
    public Stream? Ouvrir(string fichier) => _disque.Ouvrir(fichier);
    public void Supprimer(string fichier) => _disque.Supprimer(fichier);
}

/// <summary>Un justificatif : une photo (JPEG, PNG, WebP) ou un PDF, reconnu à ses premiers octets.</summary>
public static class FormatJustificatif
{
    public static (string Type, string Extension)? Detecter(ReadOnlySpan<byte> debut)
    {
        if (FormatImage.Detecter(debut) is { } image)
            return image;
        if (debut.Length >= 5 && debut[..5].SequenceEqual("%PDF-"u8))
            return ("application/pdf", "pdf");
        return null;
    }
}
