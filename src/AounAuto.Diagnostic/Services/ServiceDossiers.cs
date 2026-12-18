using System.Text.Json;
using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.Donnees;
using AounAuto.Diagnostic.IA;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Diagnostic.Services;

public sealed record ObservationVue(Guid Id, TypeObservation Type, string Texte, string? Valeur, string? Unite, SourceInfo Source,
    MomentObservation Moment, string Auteur, DateTimeOffset CreeLe);

public sealed record AnalyseVue(Guid Id, int Numero, string Fournisseur, string Modele, bool Comparaison, int? Note, DateTimeOffset CreeLe, ResultatAnalyse Resultat);

public sealed record DossierVue(
    Guid Id, EtatDossier Etat, string Plainte, int? Kilometrage, Guid? PassageAtelierId, string OuvertPar, DateTimeOffset OuvertLe,
    FicheVue Vehicule, IReadOnlyList<ObservationVue> Observations, AnalyseVue? DerniereAnalyse, IReadOnlyList<AnalyseVue> Comparaisons,
    string? CauseConfirmee, string? TravauxRealises, string? PiecesRemplacees, string? EssaiRoutier, bool? SymptomeDisparu,
    string? CloturePar, DateTimeOffset? ClotureLe);

public sealed record DossierResume(Guid Id, EtatDossier Etat, string Immatriculation, string? Vehicule, string Plainte, int Codes,
    DateTimeOffset OuvertLe, string OuvertPar);

public sealed record SaisieCloture(string? CauseConfirmee, string? TravauxRealises, string? PiecesRemplacees, string? EssaiRoutier, bool SymptomeDisparu);

/// <summary>
/// Le dossier de diagnostic : l'atelier saisit les faits, l'IA propose des hypothèses et des tests, le code vérifie,
/// le mécanicien confirme. Seul un dossier confirmé (mesure saisie, symptôme disparu) alimente la base de connaissances.
/// </summary>
public sealed class ServiceDossiers(DiagnosticDbContext db, ServiceIA ia, ServiceConnaissances connaissances, TimeProvider horloge)
{
    public const int PlainteMaximum = 2000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<DossierResume>> ListerAsync(EtatDossier? etat, Guid? ficheId, CancellationToken ct)
    {
        var requete = db.Dossiers.AsNoTracking().Include(d => d.FicheVehicule).ThenInclude(f => f.Champs).Include(d => d.Observations).AsQueryable();
        if (etat is not null)
            requete = requete.Where(d => d.Etat == etat);
        if (ficheId is not null)
            requete = requete.Where(d => d.FicheVehiculeId == ficheId);
        var dossiers = await requete.OrderByDescending(d => d.OuvertLe).Take(100).ToListAsync(ct);
        return dossiers.Select(d => new DossierResume(d.Id, d.Etat, d.FicheVehicule.Immatriculation, Libelle(d.FicheVehicule),
            d.Plainte, d.Observations.Count(o => o.Type == TypeObservation.CodeDefaut), d.OuvertLe, d.OuvertPar)).ToList();
    }

    public async Task<DossierVue> OuvrirAsync(Guid ficheId, Guid? passageId, string? plainte, int? kilometrage, string auteur, CancellationToken ct)
    {
        var texte = plainte?.Trim() ?? "";
        if (texte.Length is 0 or > PlainteMaximum)
            throw new ErreurMetier("Décrivez la plainte du client (2 000 caractères au plus).");
        if (kilometrage is < 0 or > 3_000_000)
            throw new ErreurMetier("Kilométrage invalide.");
        if (!await db.FichesVehicules.AnyAsync(f => f.Id == ficheId, ct))
            throw new KeyNotFoundException();
        var dossier = new DossierDiagnostic
        {
            Id = Guid.NewGuid(), GarageId = db.GarageId, FicheVehiculeId = ficheId, PassageAtelierId = passageId,
            Plainte = texte, Kilometrage = kilometrage, OuvertPar = auteur, OuvertLe = horloge.GetUtcNow(),
        };
        db.Dossiers.Add(dossier);
        await db.SaveChangesAsync(ct);
        return await LireAsync(dossier.Id, ct);
    }

    public async Task<DossierVue> LireAsync(Guid id, CancellationToken ct)
    {
        var d = await Charger(id, suivi: false, ct);
        var analyses = d.Analyses.OrderBy(a => a.Numero).Select(VueAnalyse).ToList();
        return new(d.Id, d.Etat, d.Plainte, d.Kilometrage, d.PassageAtelierId, d.OuvertPar, d.OuvertLe,
            ServiceIdentite.Vue(d.FicheVehicule),
            d.Observations.OrderBy(o => o.CreeLe).Select(o => new ObservationVue(o.Id, o.Type, o.Texte, o.Valeur, o.Unite, o.Source, o.Moment, o.Auteur, o.CreeLe)).ToList(),
            analyses.LastOrDefault(a => !a.Comparaison), analyses.Where(a => a.Comparaison).ToList(),
            d.CauseConfirmee, d.TravauxRealises, d.PiecesRemplacees, d.EssaiRoutier, d.SymptomeDisparu, d.CloturePar, d.ClotureLe);
    }

    public async Task<DossierVue> AjouterObservationAsync(Guid id, TypeObservation type, string? texte, string? valeur, string? unite,
        SourceInfo source, MomentObservation moment, string auteur, CancellationToken ct)
    {
        var d = await Charger(id, suivi: true, ct);
        if (d.Etat != EtatDossier.Ouvert && moment == MomentObservation.AvantReparation)
            throw new ErreurMetier("Ce dossier est clos.", conflit: true);
        var t = texte?.Trim() ?? "";
        if (!Enum.IsDefined(type) || !Enum.IsDefined(source) || !Enum.IsDefined(moment))
            throw new ErreurMetier("Type, source ou moment invalide.");
        if (type == TypeObservation.CodeDefaut)
        {
            // Seul le code passe en majuscules (« p0101 débitmètre » → « P0101 débitmètre »).
            var espace = t.IndexOf(' ');
            t = espace < 0 ? t.ToUpperInvariant() : t[..espace].ToUpperInvariant() + t[espace..];
        }
        if (t.Length is 0 or > 1000 || valeur?.Length > 100 || unite?.Length > 20)
            throw new ErreurMetier("Texte obligatoire (1 000 caractères au plus), valeur 100, unité 20.");
        d.Observations.Add(new Observation
        {
            Id = Guid.NewGuid(), DossierId = d.Id, Type = type, Texte = t, Valeur = Vide(valeur), Unite = Vide(unite),
            Source = source, Moment = moment, Auteur = auteur, CreeLe = horloge.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
        return await LireAsync(id, ct);
    }

    /// <summary>Lance une analyse avec le modèle réglé, la vérifie et l'enregistre.</summary>
    public async Task<DossierVue> AnalyserAsync(Guid id, CancellationToken ct)
    {
        var d = await Charger(id, suivi: true, ct);
        if (d.Etat != EtatDossier.Ouvert)
            throw new ErreurMetier("Ce dossier est clos.", conflit: true);
        var preuves = await PreuvesAsync(d, anonymiser: false, ct);
        var sortie = await ia.AnalyserAsync(d.Id, preuves, ct);
        Enregistrer(d, sortie, preuves, comparaison: false);
        await db.SaveChangesAsync(ct);
        return await LireAsync(id, ct);
    }

    public async Task<DossierVue> CloreAsync(Guid id, SaisieCloture saisie, string auteur, CancellationToken ct)
    {
        var d = await Charger(id, suivi: true, ct);
        if (d.Etat != EtatDossier.Ouvert)
            throw new ErreurMetier("Ce dossier est déjà clos.", conflit: true);
        if (saisie.CauseConfirmee?.Length > 1000 || saisie.TravauxRealises?.Length > 2000 || saisie.PiecesRemplacees?.Length > 1000 || saisie.EssaiRoutier?.Length > 1000)
            throw new ErreurMetier("Texte trop long.");
        var confirme = saisie.SymptomeDisparu && !string.IsNullOrWhiteSpace(saisie.CauseConfirmee);
        if (confirme && !d.Observations.Any(o => o.Type is TypeObservation.Mesure or TypeObservation.ResultatTest))
            throw new ErreurMetier("Pour confirmer une panne, saisissez d'abord au moins une mesure ou un résultat de test.");

        d.CauseConfirmee = Vide(saisie.CauseConfirmee);
        d.TravauxRealises = Vide(saisie.TravauxRealises);
        d.PiecesRemplacees = Vide(saisie.PiecesRemplacees);
        d.EssaiRoutier = Vide(saisie.EssaiRoutier);
        d.SymptomeDisparu = saisie.SymptomeDisparu;
        d.CloturePar = auteur;
        d.ClotureLe = horloge.GetUtcNow();
        d.Etat = confirme ? EtatDossier.Confirme : EtatDossier.ClosSansConfirmation;
        if (confirme)
            AjouterCasConfirmes(d, auteur);
        await db.SaveChangesAsync(ct);
        return await LireAsync(id, ct);
    }

    /// <summary>Note d'une analyse de comparaison, une fois la vraie cause connue (1 = fausse piste, 5 = cause trouvée et bons tests).</summary>
    public async Task NoterAsync(Guid id, Guid analyseId, int note, CancellationToken ct)
    {
        if (note is < 1 or > 5)
            throw new ErreurMetier("Note de 1 à 5.");
        var d = await Charger(id, suivi: true, ct);
        if (d.Etat == EtatDossier.Ouvert)
            throw new ErreurMetier("On note les modèles une fois la panne connue (dossier clos).", conflit: true);
        var analyse = d.Analyses.FirstOrDefault(a => a.Id == analyseId) ?? throw new KeyNotFoundException();
        analyse.Note = note;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Dossier de preuves envoyé aux modèles : identité (sans plaque ni VIN), faits, connaissances sourcées, analyses précédentes.
    /// Anonymisé en plus (téléphones, plaque citée dans un texte…) pour un fournisseur de comparaison.
    /// </summary>
    internal async Task<DossierPreuves> PreuvesAsync(DossierDiagnostic d, bool anonymiser, CancellationToken ct)
    {
        var fiche = ServiceIdentite.Vue(d.FicheVehicule);
        string N(string s) => anonymiser ? Anonymiseur.Nettoyer(s, [d.FicheVehicule.Immatriculation]) : s;
        var vehicule = fiche.Champs.Where(c => c.Nom != ChampsVehicule.Vin)
            .Select(c => new ChampPreuve(c.Libelle, c.ValeurRetenue ?? c.Valeurs[0].Valeur,
                c.Confirme ? "confirmé par l'atelier" : c.Valeurs[0].Source.ToString(), c.Confirme, c.Conflit)).ToList();
        var codes = d.Observations.Where(o => o.Type == TypeObservation.CodeDefaut).Select(o => o.Texte.Split(' ')[0]).Distinct().ToList();
        var marque = fiche.Champs.FirstOrDefault(c => c.Nom == ChampsVehicule.Marque)?.ValeurRetenue;
        var extraits = await connaissances.ExtraitsAsync(codes, marque, ct);
        var precedentes = d.Analyses.Where(a => !a.Comparaison).OrderBy(a => a.Numero).TakeLast(2)
            .Select(a => JsonSerializer.Deserialize<ResultatAnalyse>(a.ResultatJson, Json))
            .Where(r => r is not null)
            .Select(r => "Analyse précédente : " + string.Join(" ; ", r!.Hypotheses.Select(h => $"{h.Rang}. {h.Composant} ({h.Niveau})")))
            .ToList();
        return new(vehicule, N(d.Plainte), d.Kilometrage,
            d.Observations.OrderBy(o => o.CreeLe)
                .Select(o => new FaitPreuve(o.Type.ToString(), N(o.Texte), o.Valeur is null ? null : N(o.Valeur), o.Unite, o.Moment.ToString())).ToList(),
            extraits, precedentes);
    }

    internal void Enregistrer(DossierDiagnostic d, SortieModele sortie, DossierPreuves preuves, bool comparaison)
    {
        var texteDossier = d.Plainte + " " + string.Join(' ', preuves.Faits.Select(f => f.Texte));
        var resultat = VerificationAnalyse.Verifier(VerificationAnalyse.Lire(sortie.Texte), d.Observations, texteDossier);
        var analyse = new Analyse
        {
            Id = Guid.NewGuid(), DossierId = d.Id, Numero = d.Analyses.Count + 1, Fournisseur = sortie.Fournisseur, Modele = sortie.Modele,
            Comparaison = comparaison, ResultatJson = JsonSerializer.Serialize(resultat, Json),
            ReponseBrute = sortie.Texte.Length > 20000 ? sortie.Texte[..20000] : sortie.Texte, CreeLe = horloge.GetUtcNow(),
        };
        d.Analyses.Add(analyse);
        db.Analyses.Add(analyse);
    }

    internal async Task<DossierDiagnostic> Charger(Guid id, bool suivi, CancellationToken ct)
    {
        var requete = db.Dossiers.Include(x => x.FicheVehicule).ThenInclude(f => f.Champs).Include(x => x.Observations).Include(x => x.Analyses).AsSplitQuery();
        return await (suivi ? requete : requete.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new KeyNotFoundException();
    }

    /// <summary>Le cas confirmé entre dans la base de connaissances, une fiche par code (ou une seule s'il n'y a pas de code).</summary>
    private void AjouterCasConfirmes(DossierDiagnostic d, string auteur)
    {
        var fiche = ServiceIdentite.Vue(d.FicheVehicule);
        string? Retenue(string nom) => fiche.Champs.FirstOrDefault(c => c.Nom == nom)?.ValeurRetenue;
        var codesAvant = d.Observations.Where(o => o.Type == TypeObservation.CodeDefaut && o.Moment == MomentObservation.AvantReparation)
            .Select(o => o.Texte.Split(' ')[0]).Distinct().Take(5).ToList();
        var codesApres = d.Observations.Where(o => o.Type == TypeObservation.CodeDefaut && o.Moment == MomentObservation.ApresReparation).Select(o => o.Texte).ToList();
        var mesures = d.Observations.Where(o => o.Type is TypeObservation.Mesure or TypeObservation.ResultatTest)
            .Select(o => o.Texte + (o.Valeur is null ? "" : $" = {o.Valeur} {o.Unite}".TrimEnd())).ToList();
        var contenu = $"Plainte : {d.Plainte}\nCause confirmée : {d.CauseConfirmee}\n"
            + (d.TravauxRealises is null ? "" : $"Travaux : {d.TravauxRealises}\n")
            + (d.PiecesRemplacees is null ? "" : $"Pièces remplacées : {d.PiecesRemplacees}\n")
            + (mesures.Count == 0 ? "" : $"Mesures : {string.Join(" ; ", mesures)}\n")
            + $"Codes après réparation : {(codesApres.Count == 0 ? "aucun saisi" : string.Join(", ", codesApres))}\n"
            + $"Validation : symptôme disparu{(d.EssaiRoutier is null ? "" : $", essai routier : {d.EssaiRoutier}")}";
        if (contenu.Length > 4000)
            contenu = contenu[..4000];
        var vehicule = Libelle(d.FicheVehicule) ?? "véhicule";
        foreach (var code in codesAvant.Count == 0 ? [null] : codesAvant.Cast<string?>())
            db.Connaissances.Add(new FicheConnaissance
            {
                Id = Guid.NewGuid(), GarageId = d.GarageId, Type = TypeConnaissance.CasConfirme, CodeDefaut = code,
                Titre = Tronquer($"{(code is null ? "" : code + " · ")}{vehicule} : {d.CauseConfirmee}", 300),
                Contenu = contenu, Marque = Retenue(ChampsVehicule.Marque), Modele = Retenue(ChampsVehicule.Modele),
                Motorisation = Retenue(ChampsVehicule.Motorisation),
                Source = $"Dossier de diagnostic du {d.ClotureLe:dd/MM/yyyy}, confirmé par {auteur}",
                NiveauSource = NiveauxSource.CasConfirme, DossierId = d.Id, AjouteePar = auteur, CreeLe = d.ClotureLe ?? horloge.GetUtcNow(),
            });
    }

    private static AnalyseVue VueAnalyse(Analyse a) => new(a.Id, a.Numero, a.Fournisseur, a.Modele, a.Comparaison, a.Note, a.CreeLe,
        JsonSerializer.Deserialize<ResultatAnalyse>(a.ResultatJson, Json)!);

    private static string? Libelle(FicheVehicule f)
    {
        var vue = ServiceIdentite.Vue(f);
        var morceaux = new[] { ChampsVehicule.Marque, ChampsVehicule.Modele, ChampsVehicule.Motorisation }
            .Select(n => vue.Champs.FirstOrDefault(c => c.Nom == n)).Where(c => c is not null)
            .Select(c => c!.ValeurRetenue ?? c.Valeurs[0].Valeur).ToList();
        return morceaux.Count == 0 ? null : string.Join(' ', morceaux);
    }

    private static string Tronquer(string s, int max) => s.Length > max ? s[..max] : s;

    private static string? Vide(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
