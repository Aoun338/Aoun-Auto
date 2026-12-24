using AounAuto.Domain.EspaceClient;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Domain.Personnel;
using AounAuto.Domain.Planning;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.Reglages;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Comptes;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Donnees;

public class AounAutoDbContext(DbContextOptions<AounAutoDbContext> options)
    : IdentityDbContext<Utilisateur, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Service> Services => Set<Service>();
    public DbSet<OptionService> Options => Set<OptionService>();
    public DbSet<ReglagesGarage> Reglages => Set<ReglagesGarage>();
    public DbSet<CategorieVehicule> CategoriesVehicule => Set<CategorieVehicule>();
    public DbSet<ModeleVehicule> ModelesVehicule => Set<ModeleVehicule>();
    public DbSet<TarifService> Tarifs => Set<TarifService>();
    public DbSet<CodeConnexion> CodesConnexion => Set<CodeConnexion>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<MessageWhatsApp> Messages => Set<MessageWhatsApp>();
    public DbSet<JournalAgent> JournalAgent => Set<JournalAgent>();
    public DbSet<FonctionActivable> FonctionsActivables => Set<FonctionActivable>();
    public DbSet<Vehicule> Vehicules => Set<Vehicule>();
    public DbSet<Passage> Passages => Set<Passage>();
    public DbSet<Inspection> Inspections => Set<Inspection>();
    public DbSet<PhotoInspection> PhotosInspection => Set<PhotoInspection>();
    public DbSet<DemandeRdv> RendezVous => Set<DemandeRdv>();
    public DbSet<Depense> Depenses => Set<Depense>();
    public DbSet<ClotureCaisse> CloturesCaisse => Set<ClotureCaisse>();
    public DbSet<DemandeCorrection> DemandesCorrection => Set<DemandeCorrection>();
    public DbSet<Offre> Offres => Set<Offre>();
    public DbSet<Participation> Participations => Set<Participation>();
    public DbSet<Bon> Bons => Set<Bon>();
    public DbSet<EnvoiOffre> EnvoisOffres => Set<EnvoiOffre>();
    public DbSet<Employe> Employes => Set<Employe>();
    public DbSet<CreneauPlanning> Planning => Set<CreneauPlanning>();
    public DbSet<Presence> Presences => Set<Presence>();
    public DbSet<CategorieProduit> CategoriesProduit => Set<CategorieProduit>();
    public DbSet<Fournisseur> Fournisseurs => Set<Fournisseur>();
    public DbSet<Produit> Produits => Set<Produit>();
    public DbSet<MouvementStock> MouvementsStock => Set<MouvementStock>();
    public DbSet<Achat> Achats => Set<Achat>();
    public DbSet<LigneAchat> LignesAchat => Set<LigneAchat>();
    public DbSet<PieceJointe> PiecesJointes => Set<PieceJointe>();
    public DbSet<DemandeRemboursement> DemandesRemboursement => Set<DemandeRemboursement>();
    public DbSet<Reglement> Reglements => Set<Reglement>();
    public DbSet<EcritureJournal> JournalFinancier => Set<EcritureJournal>();
    public DbSet<ConsommationService> ConsommationsService => Set<ConsommationService>();
    public DbSet<PointControle> PointsControle => Set<PointControle>();
    public DbSet<ControleQualite> ControlesQualite => Set<ControleQualite>();
    public DbSet<EtapeTravail> EtapesTravail => Set<EtapeTravail>();
    public DbSet<LigneTravail> LignesTravail => Set<LigneTravail>();
    public DbSet<CompteRenduMecanique> ComptesRendusMecanique => Set<CompteRenduMecanique>();
    public DbSet<Signalement> Signalements => Set<Signalement>();
    public DbSet<TacheRoutine> TachesRoutine => Set<TacheRoutine>();
    public DbSet<RoutineFaite> RoutinesFaites => Set<RoutineFaite>();
    public DbSet<AbsenceAdmin> AbsencesAdmin => Set<AbsenceAdmin>();
    public DbSet<ExceptionAtelier> ExceptionsAtelier => Set<ExceptionAtelier>();
    public DbSet<DefautReleve> DefautsReleves => Set<DefautReleve>();
    public DbSet<DemandeAccesMecanique> DemandesAccesMecanique => Set<DemandeAccesMecanique>();
    public DbSet<DroitProfil> DroitsProfils => Set<DroitProfil>();
    public DbSet<AppareilClient> AppareilsClients => Set<AppareilClient>();
    public DbSet<AbonnementPush> AbonnementsPush => Set<AbonnementPush>();
    public DbSet<CarteWallet> CartesWallet => Set<CarteWallet>();
    public DbSet<CleServeur> ClesServeur => Set<CleServeur>();
    public DbSet<RythmeEntretien> RythmesEntretien => Set<RythmeEntretien>();
    public DbSet<RelanceEntretien> RelancesEntretien => Set<RelanceEntretien>();
    public DbSet<RappelPapier> RappelsPapiers => Set<RappelPapier>();
    public DbSet<Affectation> Affectations => Set<Affectation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasSequence<int>("NumerosMembre");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AounAutoDbContext).Assembly);
        modelBuilder.Entity<CodeConnexion>(code =>
        {
            code.ToTable("CodesConnexion");
            code.Property(c => c.Telephone).HasMaxLength(20);
            code.Property(c => c.CodeHache).HasMaxLength(64);
            code.HasIndex(c => c.Telephone);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Dinars tunisiens : 3 décimales partout.
        configurationBuilder.Properties<decimal>().HavePrecision(10, 3);
}
