using AounAuto.Domain.Caisse;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class DepenseConfiguration : IEntityTypeConfiguration<Depense>
{
    public void Configure(EntityTypeBuilder<Depense> builder)
    {
        builder.ToTable("Depenses");
        builder.Property(d => d.Libelle).HasMaxLength(Depense.LibelleMaximum);
        builder.Property(d => d.Colonne).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(d => d.Jour);
        builder.HasIndex(d => d.AchatId);
        builder.HasIndex(d => d.ReglementId);
    }
}

internal sealed class ClotureCaisseConfiguration : IEntityTypeConfiguration<ClotureCaisse>
{
    public void Configure(EntityTypeBuilder<ClotureCaisse> builder)
    {
        builder.ToTable("CloturesCaisse");
        // Une seule fermeture par jour : deux fermetures simultanées n'en créent qu'une.
        builder.HasKey(c => c.Jour);
    }
}

internal sealed class DemandeCorrectionConfiguration : IEntityTypeConfiguration<DemandeCorrection>
{
    public void Configure(EntityTypeBuilder<DemandeCorrection> builder)
    {
        builder.ToTable("DemandesCorrection");
        builder.Property(d => d.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(d => d.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Colonne).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Poste).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Libelle).HasMaxLength(Depense.LibelleMaximum);
        builder.Property(d => d.Motif).HasMaxLength(DemandeCorrection.MotifMaximum);
        builder.HasIndex(d => d.Statut);
    }
}
