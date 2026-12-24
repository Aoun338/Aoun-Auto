using AounAuto.UI.Services;

namespace AounAuto.Tests.UI;

/// <summary>Règles du formulaire « Nouvelle voiture » de l'atelier (avant l'envoi à l'API).</summary>
public class SaisieNouvelleVoitureTests
{
    private static readonly List<ModeleVehicule> Modeles =
    [
        new(1, "BMW", "Série 3", 2, null),
        new(2, "BMW", "X5", 4, null),
        new(3, "Volkswagen", "Golf 8", 1, null),
    ];

    private static readonly List<ServiceCatalogue> Services =
    [
        new(10, "Lavage", "Lavage complet", 45, null, false),
        new(11, "Mecanique", "Vidange", 60, null, false),
        new(12, "Detailing", "Polissage", null, null, true),
    ];

    private static SaisieNouvelleVoiture Valide()
    {
        var s = new SaisieNouvelleVoiture { Telephone = "53 106 714", Immatriculation = "123 TU 4567" };
        s.ChoisirPrestation(10, Services);
        return s;
    }

    private static List<string> Champs(SaisieNouvelleVoiture s) => s.Valider(Modeles, Services).Select(e => e.Champ).ToList();

    [Fact]
    public void Dates_des_papiers_facultatives_mais_jamais_passees()
    {
        var jour = SaisieNouvelleVoiture.Aujourdhui;
        var s = Valide();
        (s.ControleTechniqueLe, s.AssuranceLe) = (jour.AddDays(-1), jour.AddYears(20));
        Assert.Equal([SaisieNouvelleVoiture.ChampControle, SaisieNouvelleVoiture.ChampAssurance], Champs(s));
        (s.ControleTechniqueLe, s.AssuranceLe) = (jour, null);
        Assert.Empty(Champs(s));
        Assert.Equal(jour, s.VersPassage(Modeles, Services).ControleTechniqueLe);
    }

    [Fact]
    public void Formulaire_vide_liste_les_obligatoires_dans_l_ordre_de_l_ecran()
    {
        Assert.Equal(
            [SaisieNouvelleVoiture.ChampTelephone, SaisieNouvelleVoiture.ChampImmatriculation, SaisieNouvelleVoiture.ChampPrestation,
             SaisieNouvelleVoiture.ChampPoste, SaisieNouvelleVoiture.ChampDuree],
            Champs(new SaisieNouvelleVoiture()));
    }

    [Fact]
    public void Formulaire_valide_sans_nom_ni_voiture_ni_montant()
    {
        var s = Valide();
        Assert.Empty(Champs(s));
        var passage = s.VersPassage(Modeles, Services);
        Assert.Null(passage.Nom);
        Assert.Null(passage.Modele);
        Assert.Null(passage.MontantTtc);
        Assert.Equal("Lavage complet", passage.Travaux);
        Assert.Equal("Lavage", passage.Poste);
        Assert.Equal(45, passage.DureeMinutes);
    }

    [Theory]
    [InlineData("", "Renseignez")]
    [InlineData("5310671", "8 chiffres")]
    [InlineData("53 106 71a", "8 chiffres")]
    public void Telephone_manquant_ou_mal_forme(string telephone, string message)
    {
        var s = Valide();
        s.Telephone = telephone;
        var erreur = Assert.Single(s.Valider(Modeles, Services));
        Assert.Equal(SaisieNouvelleVoiture.ChampTelephone, erreur.Champ);
        Assert.Contains(message, erreur.Message);
    }

    [Theory]
    [InlineData("53106714")]
    [InlineData("+216 53 106 714")]
    [InlineData("0021653106714")]
    [InlineData("53.106.714")]
    public void Telephone_accepte_les_memes_formats_que_l_api(string telephone)
    {
        Assert.True(SaisieNouvelleVoiture.TelephoneValide(telephone));
    }

    [Fact]
    public void Immatriculation_manquante()
    {
        var s = Valide();
        s.Immatriculation = "  ";
        Assert.Equal([SaisieNouvelleVoiture.ChampImmatriculation], Champs(s));
    }

    [Fact]
    public void Marque_sans_modele_demande_le_modele()
    {
        var s = Valide();
        s.ChoisirMarque("BMW");
        Assert.Equal([SaisieNouvelleVoiture.ChampModele], Champs(s));

        s.ChoisirModele(1, Modeles);
        Assert.Empty(Champs(s));
        Assert.Equal(2, s.CategorieVehiculeId); // BMW Série 3 → Berline (catégorie 2)
        Assert.Equal("BMW Série 3", s.Modele(Modeles));
    }

    [Fact]
    public void Changer_de_marque_retire_le_modele_et_la_taille()
    {
        var s = Valide();
        s.ChoisirMarque("BMW");
        s.ChoisirModele(2, Modeles);
        Assert.Equal(4, s.CategorieVehiculeId);

        s.ChoisirMarque("Volkswagen");
        Assert.Null(s.ModeleId);
        Assert.Null(s.CategorieVehiculeId);
        Assert.Equal("123 TU 4567", s.Immatriculation); // le reste ne bouge pas
        Assert.Equal([SaisieNouvelleVoiture.ChampModele], Champs(s));
    }

    [Fact]
    public void Autre_modele_et_autre_marque_demandent_le_texte()
    {
        var s = Valide();
        s.ChoisirMarque("BMW");
        s.ChoisirModele(SaisieNouvelleVoiture.Autre, Modeles);
        Assert.Equal([SaisieNouvelleVoiture.ChampModeleLibre], Champs(s));
        s.ModeleLibre = "Série 1";
        Assert.Empty(Champs(s));
        Assert.Equal("BMW Série 1", s.Modele(Modeles));

        s.ChoisirMarque(SaisieNouvelleVoiture.AutreMarque);
        Assert.Equal([SaisieNouvelleVoiture.ChampModeleLibre], Champs(s));
        s.ModeleLibre = "Dacia Logan";
        Assert.Equal("Dacia Logan", s.Modele(Modeles));
    }

    [Fact]
    public void Prestation_manquante_puis_autre_sans_texte()
    {
        var s = new SaisieNouvelleVoiture { Telephone = "53106714", Immatriculation = "1 TU 1", Poste = "Lavage", DureeMinutes = 30 };
        Assert.Equal([SaisieNouvelleVoiture.ChampPrestation], Champs(s));

        s.ChoisirPrestation(SaisieNouvelleVoiture.Autre, Services);
        Assert.Equal([SaisieNouvelleVoiture.ChampTravaux], Champs(s));
        s.TravauxLibres = "Ampoule";
        Assert.Empty(Champs(s));
        Assert.Equal("Ampoule", s.Travaux(Services));
    }

    [Fact]
    public void Changer_de_prestation_remplit_poste_et_duree_et_garde_les_textes()
    {
        var s = Valide();
        s.Precision = "sièges en cuir";
        s.ChoisirPrestation(SaisieNouvelleVoiture.Autre, Services);
        s.TravauxLibres = "Ampoule";

        s.ChoisirPrestation(11, Services);
        Assert.Equal("Mecanique", s.Poste);
        Assert.Equal(60, s.DureeMinutes);
        Assert.Equal("Vidange · sièges en cuir", s.Travaux(Services));

        // Prestation sans durée : la durée déjà saisie reste.
        s.ChoisirPrestation(12, Services);
        Assert.Equal("Detailing", s.Poste);
        Assert.Equal(60, s.DureeMinutes);

        s.ChoisirPrestation(SaisieNouvelleVoiture.Autre, Services);
        Assert.Equal("Ampoule", s.Travaux(Services));
    }

    [Fact]
    public void Plusieurs_manques_puis_correction_progressive()
    {
        var s = new SaisieNouvelleVoiture();
        Assert.Equal(5, Champs(s).Count);

        s.Telephone = "53106714";
        Assert.Equal(4, Champs(s).Count);
        Assert.DoesNotContain(SaisieNouvelleVoiture.ChampTelephone, Champs(s));

        s.Immatriculation = "123 TU 4567";
        Assert.Equal(3, Champs(s).Count);

        s.ChoisirPrestation(10, Services); // remplit aussi poste et durée
        Assert.Empty(Champs(s));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(43201)]
    public void Duree_hors_limites(int minutes)
    {
        var s = Valide();
        s.DureeMinutes = minutes;
        Assert.Equal([SaisieNouvelleVoiture.ChampDuree], Champs(s));
    }

    [Fact]
    public void Textes_trop_longs_signales_avant_l_envoi()
    {
        var s = Valide();
        s.Immatriculation = new string('A', 31);
        Assert.Equal([SaisieNouvelleVoiture.ChampImmatriculation], Champs(s));
    }

    [Fact]
    public void Etat_des_blocs()
    {
        var s = new SaisieNouvelleVoiture();
        var erreurs = s.Valider(Modeles, Services);
        Assert.Equal(EtatSection.ACompleter, s.Etat(SectionVoiture.Client, erreurs));

        s.Telephone = "5310";
        erreurs = s.Valider(Modeles, Services);
        Assert.Equal(EtatSection.EnCours, s.Etat(SectionVoiture.Client, erreurs));

        s.Telephone = "53106714";
        erreurs = s.Valider(Modeles, Services);
        Assert.Equal(EtatSection.Complete, s.Etat(SectionVoiture.Client, erreurs));
        // Véhicule : rien n'est saisi, l'immatriculation manque.
        Assert.Equal(EtatSection.ACompleter, s.Etat(SectionVoiture.Vehicule, erreurs));
    }

    [Fact]
    public void Montant_tape_a_la_main_n_est_plus_marque_comme_venant_de_la_grille()
    {
        var s = Valide();
        s.MontantTtc = 40m;
        s.MontantDeLaGrille = true;
        s.SaisirMontant(35m);
        Assert.False(s.MontantDeLaGrille);
        Assert.Equal(35m, s.VersPassage(Modeles, Services).MontantTtc);
    }

    [Theory]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 h")]
    [InlineData(90, "1 h 30")]
    [InlineData(null, null)]
    public void Duree_lisible(int? minutes, string? attendu)
    {
        Assert.Equal(attendu, SaisieNouvelleVoiture.DureeLisible(minutes));
    }
}
