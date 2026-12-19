using System.Text.Json;
using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Diagnostic.Services;

/// <summary>Une information retenue pour un champ, avec ses éventuelles valeurs concurrentes.</summary>
public sealed record ChampVue(
    string Nom,
    string Libelle,
    string? ValeurRetenue,
    bool Confirme,
    bool Conflit,
    IReadOnlyList<ValeurChampVue> Valeurs);

public sealed record ValeurChampVue(Guid Id, string Valeur, SourceInfo Source, Confiance Confiance, bool Confirme, string? ConfirmePar, DateTimeOffset RecueLe);

public sealed record FicheVue(Guid Id, string Immatriculation, int? Serie, Guid? VehiculeAtelierId, IReadOnlyList<ChampVue> Champs, IReadOnlyList<string> Manquants);

public sealed record ResultatLectureCarteGrise(bool Lisible, string? Remarque, int ChampsProposes, FicheVue Fiche);

/// <summary>
/// Registre plaque → véhicule. Aucune API officielle n'existe en Tunisie : la plaque sert de clé, les informations viennent
/// de la carte grise (lue par l'IA puis confirmée), du VIN et de la saisie. Rien n'est confirmé sans une personne.
/// </summary>
public sealed class ServiceIdentite(DiagnosticDbContext db, ServiceIA ia, TimeProvider horloge)
{
    public const int TaillePhotoMaximum = 8 * 1024 * 1024;

    private static readonly JsonSerializerOptions Lecture = new() { PropertyNameCaseInsensitive = true };

    // Informations indispensables avant de faire confiance à des valeurs attendues propres à un moteur.
    private static readonly string[] Essentiels = [ChampsVehicule.Marque, ChampsVehicule.Modele, ChampsVehicule.Motorisation, ChampsVehicule.Energie];

    public async Task<FicheVue?> TrouverAsync(string plaque, CancellationToken ct)
    {
        var normalisee = Plaque.Normaliser(plaque) ?? throw new ErreurMetier("Plaque invalide.");
        var fiche = await db.FichesVehicules.Include(f => f.Champs).AsNoTracking().FirstOrDefaultAsync(f => f.Immatriculation == normalisee, ct);
        return fiche is null ? null : Vue(fiche);
    }

    public async Task<FicheVue> LireAsync(Guid id, CancellationToken ct) =>
        Vue(await db.FichesVehicules.Include(f => f.Champs).AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new KeyNotFoundException());

    /// <summary>Retrouve la fiche de cette plaque ou la crée.</summary>
    public async Task<FicheVue> OuvrirAsync(string plaque, Guid? vehiculeAtelierId, CancellationToken ct)
    {
        var normalisee = Plaque.Normaliser(plaque) ?? throw new ErreurMetier("Plaque invalide : 2 à 15 lettres ou chiffres.");
        var fiche = await db.FichesVehicules.Include(f => f.Champs).FirstOrDefaultAsync(f => f.Immatriculation == normalisee, ct);
        if (fiche is null)
        {
            fiche = new FicheVehicule { Id = Guid.NewGuid(), GarageId = db.GarageId, Immatriculation = normalisee, CreeLe = horloge.GetUtcNow() };
            db.FichesVehicules.Add(fiche);
        }
        if (vehiculeAtelierId is not null)
            fiche.VehiculeAtelierId ??= vehiculeAtelierId;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Deux ouvertures simultanées de la même plaque : on relit celle qui vient d'être créée.
            db.ChangeTracker.Clear();
            fiche = await db.FichesVehicules.Include(f => f.Champs).FirstAsync(f => f.Immatriculation == normalisee, ct);
        }
        return Vue(fiche);
    }

    /// <summary>Information tapée par l'atelier : confirmée d'office, par la personne qui la saisit.</summary>
    public Task<FicheVue> SaisirAsync(Guid ficheId, string nom, string valeur, string auteur, CancellationToken ct) =>
        SaisirPlusieursAsync(ficheId, new Dictionary<string, string?> { [nom] = valeur }, auteur, ct, videRefusee: true);

    /// <summary>
    /// Formulaire de la fiche : toutes les informations d'un coup. Une valeur vide ne change rien (rien n'est effacé) ;
    /// une valeur identique à celle retenue n'ajoute rien ; tout est vérifié avant d'enregistrer quoi que ce soit.
    /// </summary>
    public async Task<FicheVue> SaisirPlusieursAsync(Guid ficheId, IReadOnlyDictionary<string, string?> valeurs, string auteur, CancellationToken ct,
        bool videRefusee = false)
    {
        var propres = new List<(string Nom, string Valeur, LectureVin? Vin)>();
        foreach (var (nom, valeur) in valeurs)
        {
            if (!ChampsVehicule.Existe(nom))
                throw new ErreurMetier($"Information inconnue : {nom}.");
            var propre = valeur?.Trim() ?? "";
            if (propre.Length == 0)
            {
                if (videRefusee)
                    throw new ErreurMetier("Valeur obligatoire (200 caractères au plus).");
                continue;
            }
            if (propre.Length > 200)
                throw new ErreurMetier($"{ChampsVehicule.Libelle(nom)} : 200 caractères au plus.");
            LectureVin? vin = null;
            if (nom == ChampsVehicule.Vin)
            {
                vin = Vin.Lire(propre);
                if (!vin.FormatValide)
                    throw new ErreurMetier(vin.Erreur!);
                propre = vin.Vin;
            }
            propres.Add((nom, propre, vin));
        }
        var fiche = await db.FichesVehicules.Include(f => f.Champs).FirstOrDefaultAsync(f => f.Id == ficheId, ct) ?? throw new KeyNotFoundException();
        var maintenant = horloge.GetUtcNow();
        foreach (var (nom, propre, vin) in propres)
        {
            // La même valeur déjà présente (saisie, carte grise, VIN) : on la confirme au lieu de la répéter.
            if (fiche.Champs.FirstOrDefault(c => c.Nom == nom && string.Equals(c.Valeur, propre, StringComparison.OrdinalIgnoreCase)) is { } existante)
            {
                if (!existante.Confirme)
                {
                    existante.Confirme = true;
                    existante.ConfirmePar = auteur;
                    existante.ConfirmeLe = maintenant;
                }
                continue;
            }
            if (vin is not null)
                AjouterDepuisVin(fiche, vin, maintenant);
            fiche.Champs.Add(new ChampIdentite
            {
                Id = Guid.NewGuid(), Nom = nom, Valeur = propre, Source = SourceInfo.Saisie, Confiance = Confiance.Haute,
                Confirme = true, ConfirmePar = auteur, RecueLe = maintenant, ConfirmeLe = maintenant,
            });
        }
        await db.SaveChangesAsync(ct);
        return Vue(fiche);
    }

    public async Task<FicheVue> ConfirmerAsync(Guid ficheId, Guid champId, string auteur, CancellationToken ct)
    {
        var fiche = await db.FichesVehicules.Include(f => f.Champs).FirstOrDefaultAsync(f => f.Id == ficheId, ct) ?? throw new KeyNotFoundException();
        var champ = fiche.Champs.FirstOrDefault(c => c.Id == champId) ?? throw new KeyNotFoundException();
        champ.Confirme = true;
        champ.ConfirmePar = auteur;
        champ.ConfirmeLe = horloge.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Vue(fiche);
    }

    /// <summary>Retire une proposition non confirmée (lecture fausse). Une information confirmée reste dans l'historique.</summary>
    public async Task<FicheVue> RejeterAsync(Guid ficheId, Guid champId, CancellationToken ct)
    {
        var fiche = await db.FichesVehicules.Include(f => f.Champs).FirstOrDefaultAsync(f => f.Id == ficheId, ct) ?? throw new KeyNotFoundException();
        var champ = fiche.Champs.FirstOrDefault(c => c.Id == champId) ?? throw new KeyNotFoundException();
        if (champ.Confirme)
            throw new ErreurMetier("Une information confirmée ne se retire pas : saisissez la bonne valeur, l'écart sera visible.");
        fiche.Champs.Remove(champ);
        db.ChampsIdentite.Remove(champ);
        await db.SaveChangesAsync(ct);
        return Vue(fiche);
    }

    /// <summary>
    /// Lit la photo d'une carte grise. Les champs lus sont des propositions à confirmer une par une.
    /// La photo n'est pas conservée (elle contient le nom et l'adresse du propriétaire).
    /// </summary>
    public async Task<ResultatLectureCarteGrise> LireCarteGriseAsync(Guid ficheId, byte[] photo, CancellationToken ct)
    {
        if (photo.Length == 0 || photo.Length > TaillePhotoMaximum)
            throw new ErreurMetier("Photo vide ou trop lourde (8 Mo au plus).");
        var type = TypeImage(photo) ?? throw new ErreurMetier("Format refusé : JPEG, PNG ou WebP seulement.");
        var fiche = await db.FichesVehicules.Include(f => f.Champs).FirstOrDefaultAsync(f => f.Id == ficheId, ct) ?? throw new KeyNotFoundException();

        var sortie = await ia.LireCarteGriseAsync(photo, type, ct);
        LectureCarteGrise? lecture = null;
        var debut = sortie.Texte.IndexOf('{');
        var fin = sortie.Texte.LastIndexOf('}');
        if (debut >= 0 && fin > debut)
        {
            try
            {
                lecture = JsonSerializer.Deserialize<LectureCarteGrise>(sortie.Texte[debut..(fin + 1)], Lecture);
            }
            catch (JsonException)
            {
                lecture = null;
            }
        }
        if (lecture is null)
            return new(false, "La lecture n'a rien donné d'exploitable : saisissez les informations à la main.", 0, Vue(fiche));

        var maintenant = horloge.GetUtcNow();
        var ajoutes = 0;
        foreach (var lu in (lecture.Champs ?? []).Where(c => ChampsVehicule.Existe(c.Nom) && !string.IsNullOrWhiteSpace(c.Valeur)).Take(12))
        {
            var valeur = lu.Valeur!.Trim();
            if (valeur.Length > 200)
                continue;
            var confiance = lu.Confiance?.ToLowerInvariant() switch { "haute" => Confiance.Haute, "moyenne" => Confiance.Moyenne, _ => Confiance.Basse };
            if (lu.Nom == ChampsVehicule.Vin)
            {
                var vin = Vin.Lire(valeur);
                if (vin.FormatValide)
                {
                    valeur = vin.Vin;
                    AjouterDepuisVin(fiche, vin, maintenant);
                }
                else
                    confiance = Confiance.Basse;
            }
            // Une même valeur déjà présente n'est pas répétée.
            if (fiche.Champs.Any(c => c.Nom == lu.Nom && string.Equals(c.Valeur, valeur, StringComparison.OrdinalIgnoreCase)))
                continue;
            fiche.Champs.Add(new ChampIdentite
            {
                Id = Guid.NewGuid(), Nom = lu.Nom!, Valeur = valeur, Source = SourceInfo.CarteGriseLue, Confiance = confiance, RecueLe = maintenant,
            });
            ajoutes++;
        }
        await db.SaveChangesAsync(ct);
        return new(lecture.Lisible, lecture.Remarque, ajoutes, Vue(fiche));
    }

    /// <summary>Le code constructeur du VIN propose une marque (non confirmée).</summary>
    private static void AjouterDepuisVin(FicheVehicule fiche, LectureVin vin, DateTimeOffset maintenant)
    {
        if (vin.Constructeur is null)
            return;
        var marque = vin.Constructeur.Split(" (")[0];
        if (fiche.Champs.Any(c => c.Nom == ChampsVehicule.Marque && string.Equals(c.Valeur, marque, StringComparison.OrdinalIgnoreCase)))
            return;
        fiche.Champs.Add(new ChampIdentite
        {
            Id = Guid.NewGuid(), Nom = ChampsVehicule.Marque, Valeur = marque, Source = SourceInfo.Vin, Confiance = Confiance.Moyenne, RecueLe = maintenant,
        });
    }

    internal static string? TypeImage(byte[] debut)
    {
        if (debut.Length >= 3 && debut[0] == 0xFF && debut[1] == 0xD8 && debut[2] == 0xFF)
            return "image/jpeg";
        if (debut.Length >= 8 && debut.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";
        if (debut.Length >= 12 && debut.AsSpan(0, 4).SequenceEqual("RIFF"u8) && debut.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";
        return null;
    }

    /// <summary>Vue d'une fiche : valeur retenue = la dernière confirmée ; conflit = plusieurs valeurs différentes.</summary>
    public static FicheVue Vue(FicheVehicule fiche)
    {
        var champs = new List<ChampVue>();
        foreach (var (cle, libelle) in ChampsVehicule.Tous)
        {
            var valeurs = fiche.Champs.Where(c => c.Nom == cle).OrderByDescending(c => c.Confirme).ThenByDescending(c => c.ConfirmeLe ?? c.RecueLe).ToList();
            if (valeurs.Count == 0)
                continue;
            var retenue = valeurs.FirstOrDefault(v => v.Confirme);
            var distinctes = valeurs.Select(v => v.Valeur.Trim().ToUpperInvariant()).Distinct().Count();
            champs.Add(new(cle, libelle, retenue?.Valeur, retenue is not null, distinctes > 1,
                valeurs.Select(v => new ValeurChampVue(v.Id, v.Valeur, v.Source, v.Confiance, v.Confirme, v.ConfirmePar, v.RecueLe)).ToList()));
        }
        var manquants = Essentiels.Where(e => champs.All(c => c.Nom != e || !c.Confirme)).Select(ChampsVehicule.Libelle).ToList();
        return new(fiche.Id, fiche.Immatriculation, Plaque.Serie(fiche.Immatriculation), fiche.VehiculeAtelierId, champs, manquants);
    }
}
