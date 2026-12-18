using AounAuto.Diagnostic.Domaine;
using AounAuto.Diagnostic.IA;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.Donnees;

/// <summary>Le garage pour lequel on travaille (un seul aujourd'hui, réglé dans « Diagnostic:GarageId »).</summary>
public interface IGarageCourant
{
    Guid GarageId { get; }
}

public sealed class GarageDepuisReglages(IOptions<OptionsDiagnostic> options) : IGarageCourant
{
    public Guid GarageId => options.Value.GarageId;
}

/// <summary>
/// Base du module, dans le schéma « diagnostic » de la même base PostgreSQL, avec son propre historique de migrations.
/// Chaque requête est filtrée sur le garage courant.
/// </summary>
public sealed class DiagnosticDbContext(DbContextOptions<DiagnosticDbContext> options, IGarageCourant garage) : DbContext(options)
{
    public const string Schema = "diagnostic";
    public const string TableHistorique = "__HistoriqueMigrations";

    public Guid GarageId => garage.GarageId;

    public DbSet<FicheVehicule> FichesVehicules => Set<FicheVehicule>();
    public DbSet<ChampIdentite> ChampsIdentite => Set<ChampIdentite>();
    public DbSet<DossierDiagnostic> Dossiers => Set<DossierDiagnostic>();
    public DbSet<Observation> Observations => Set<Observation>();
    public DbSet<Analyse> Analyses => Set<Analyse>();
    public DbSet<AppelIA> AppelsIA => Set<AppelIA>();
    public DbSet<FicheConnaissance> Connaissances => Set<FicheConnaissance>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<FicheVehicule>(e =>
        {
            e.ToTable("FichesVehicules");
            e.Property(x => x.Immatriculation).HasMaxLength(15);
            e.HasIndex(x => new { x.GarageId, x.Immatriculation }).IsUnique();
            e.HasMany(x => x.Champs).WithOne().HasForeignKey(c => c.FicheVehiculeId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.GarageId == GarageId);
        });
        b.Entity<ChampIdentite>(e =>
        {
            e.ToTable("ChampsIdentite");
            e.Property(x => x.Nom).HasMaxLength(40);
            e.Property(x => x.Valeur).HasMaxLength(200);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Confiance).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.ConfirmePar).HasMaxLength(200);
        });
        b.Entity<DossierDiagnostic>(e =>
        {
            e.ToTable("Dossiers");
            e.Property(x => x.Etat).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Plainte).HasMaxLength(2000);
            e.Property(x => x.OuvertPar).HasMaxLength(200);
            e.Property(x => x.CauseConfirmee).HasMaxLength(1000);
            e.Property(x => x.TravauxRealises).HasMaxLength(2000);
            e.Property(x => x.PiecesRemplacees).HasMaxLength(1000);
            e.Property(x => x.EssaiRoutier).HasMaxLength(1000);
            e.Property(x => x.CloturePar).HasMaxLength(200);
            e.HasIndex(x => new { x.GarageId, x.Etat });
            e.HasOne(x => x.FicheVehicule).WithMany().HasForeignKey(x => x.FicheVehiculeId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Observations).WithOne().HasForeignKey(o => o.DossierId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Analyses).WithOne().HasForeignKey(a => a.DossierId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.GarageId == GarageId);
        });
        b.Entity<Observation>(e =>
        {
            e.ToTable("Observations");
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Moment).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Texte).HasMaxLength(1000);
            e.Property(x => x.Valeur).HasMaxLength(100);
            e.Property(x => x.Unite).HasMaxLength(20);
            e.Property(x => x.Auteur).HasMaxLength(200);
        });
        b.Entity<Analyse>(e =>
        {
            e.ToTable("Analyses");
            e.Property(x => x.Fournisseur).HasMaxLength(60);
            e.Property(x => x.Modele).HasMaxLength(100);
            e.Property(x => x.ResultatJson).HasColumnType("jsonb");
        });
        b.Entity<AppelIA>(e =>
        {
            e.ToTable("AppelsIA");
            e.Property(x => x.Usage).HasMaxLength(30);
            e.Property(x => x.Fournisseur).HasMaxLength(60);
            e.Property(x => x.Modele).HasMaxLength(100);
            e.Property(x => x.CoutUsd).HasPrecision(12, 6);
            e.Property(x => x.Erreur).HasMaxLength(500);
            e.HasIndex(x => new { x.GarageId, x.CreeLe });
            e.HasQueryFilter(x => x.GarageId == GarageId);
        });
        b.Entity<FicheConnaissance>(e =>
        {
            e.ToTable("Connaissances");
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CodeDefaut).HasMaxLength(10);
            e.Property(x => x.Titre).HasMaxLength(300);
            e.Property(x => x.Contenu).HasMaxLength(4000);
            e.Property(x => x.Marque).HasMaxLength(60);
            e.Property(x => x.Modele).HasMaxLength(100);
            e.Property(x => x.Motorisation).HasMaxLength(100);
            e.Property(x => x.Source).HasMaxLength(500);
            e.Property(x => x.AjouteePar).HasMaxLength(200);
            e.Property(x => x.InvalideePar).HasMaxLength(200);
            e.HasIndex(x => x.CodeDefaut);
            // Recherche plein texte en français, sans base vectorielle (voir docs/diagnostic.md).
            e.HasGeneratedTsVectorColumn(x => x.Recherche, "french", x => new { x.Titre, x.Contenu, x.CodeDefaut, x.Marque, x.Modele })
                .HasIndex(x => x.Recherche).HasMethod("GIN");
            // Commun à tous (GarageId nul) ou propre au garage courant.
            e.HasQueryFilter(x => x.GarageId == null || x.GarageId == GarageId);
            e.HasData(DefinitionsCodes.Toutes);
        });

        // Les identifiants sont créés par le code (Guid.NewGuid) : une ligne ajoutée à une collection déjà chargée
        // doit être insérée, pas prise pour une ligne existante à mettre à jour.
        foreach (var type in b.Model.GetEntityTypes())
            if (type.FindProperty("Id") is { ClrType: var t } id && t == typeof(Guid))
                id.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
    }
}

/// <summary>Pour « dotnet ef migrations add … -p src/AounAuto.Diagnostic -s src/AounAuto.Diagnostic ».</summary>
public sealed class FabriqueDiagnosticDbContext : IDesignTimeDbContextFactory<DiagnosticDbContext>
{
    public DiagnosticDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<DiagnosticDbContext>()
                .UseNpgsql("Host=localhost;Database=conception", o => o.MigrationsHistoryTable(DiagnosticDbContext.TableHistorique, DiagnosticDbContext.Schema))
                .Options,
            new GarageDepuisReglages(Options.Create(new OptionsDiagnostic())));
}
