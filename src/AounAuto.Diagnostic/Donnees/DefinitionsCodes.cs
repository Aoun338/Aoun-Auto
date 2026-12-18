using AounAuto.Diagnostic.Domaine;

namespace AounAuto.Diagnostic.Donnees;

/// <summary>
/// Définitions génériques de codes défaut OBD-II courants (norme SAE J2012 / ISO 15031-6), traduites en français.
/// Seulement la définition : aucune cause, aucune valeur. Les définitions propres à un constructeur (P1xxx…) ne sont pas ici.
/// </summary>
public static class DefinitionsCodes
{
    private const string Source = "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)";
    private const string Rappel = " Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.";
    private static readonly DateTimeOffset Date = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

    private static readonly (string Code, string Titre)[] Codes =
    [
        ("P0100", "Débitmètre d'air (MAF) : circuit"),
        ("P0101", "Débitmètre d'air (MAF) : plage ou performance"),
        ("P0106", "Capteur de pression du collecteur (MAP) : plage ou performance"),
        ("P0113", "Capteur de température d'air d'admission : signal haut"),
        ("P0117", "Capteur de température du liquide de refroidissement : signal bas"),
        ("P0118", "Capteur de température du liquide de refroidissement : signal haut"),
        ("P0128", "Thermostat : température du liquide sous la température de régulation"),
        ("P0171", "Mélange trop pauvre (banc 1)"),
        ("P0172", "Mélange trop riche (banc 1)"),
        ("P0300", "Ratés de combustion aléatoires ou multiples détectés"),
        ("P0301", "Ratés de combustion détectés, cylindre 1"),
        ("P0302", "Ratés de combustion détectés, cylindre 2"),
        ("P0303", "Ratés de combustion détectés, cylindre 3"),
        ("P0304", "Ratés de combustion détectés, cylindre 4"),
        ("P0335", "Capteur de position du vilebrequin A : circuit"),
        ("P0340", "Capteur de position de l'arbre à cames A : circuit (banc 1 ou capteur unique)"),
        ("P0401", "Recirculation des gaz d'échappement (EGR) : débit insuffisant détecté"),
        ("P0420", "Efficacité du catalyseur sous le seuil (banc 1)"),
        ("P0500", "Capteur de vitesse du véhicule A"),
        ("P0505", "Système de régulation du ralenti"),
        ("P0562", "Tension du système basse"),
        ("P0606", "Processeur du calculateur de commande"),
        ("P0700", "Système de commande de la boîte de vitesses : défaut signalé (lire le calculateur de boîte)"),
        ("P2002", "Filtre à particules : efficacité sous le seuil (banc 1)"),
        ("U0100", "Perte de communication avec le calculateur moteur (ECM/PCM A)"),
    ];

    public static readonly FicheConnaissance[] Toutes = Codes.Select((c, i) => new FicheConnaissance
    {
        Id = new Guid($"d1a90000-0000-0000-0000-{i + 1:000000000000}"),
        GarageId = null,
        Type = TypeConnaissance.DefinitionCode,
        CodeDefaut = c.Code,
        Titre = $"{c.Code} : {c.Titre}",
        Contenu = c.Titre + "." + Rappel,
        Source = Source,
        NiveauSource = NiveauxSource.FournisseurOfficiel,
        AjouteePar = "Aoun Auto",
        CreeLe = Date,
    }).ToArray();
}
