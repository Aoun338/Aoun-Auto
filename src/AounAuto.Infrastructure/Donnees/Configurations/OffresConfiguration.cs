using AounAuto.Domain.Offres;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class OffreConfiguration : IEntityTypeConfiguration<Offre>
{
    public void Configure(EntityTypeBuilder<Offre> builder)
    {
        builder.ToTable("Offres", t => t.HasCheckConstraint("CK_Offres_Pourcentage", "\"Pourcentage\" IS NULL OR (\"Pourcentage\" > 0 AND \"Pourcentage\" <= 100)"));
        builder.Property(o => o.Nom).HasMaxLength(Offre.NomMaximum).IsRequired();
        builder.Property(o => o.Description).HasMaxLength(Offre.DescriptionMaximum);
        builder.Property(o => o.Etat).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.Declencheur).HasConversion<string>().HasMaxLength(30);
        builder.Property(o => o.Cadeau).HasConversion<string>().HasMaxLength(30);
        builder.Property(o => o.PosteDeclencheur).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.PosteCadeau).HasConversion<string>().HasMaxLength(20);
        builder.HasData(DonneesDepart.Offres);
    }
}

internal sealed class ParticipationConfiguration : IEntityTypeConfiguration<Participation>
{
    public void Configure(EntityTypeBuilder<Participation> builder)
    {
        builder.ToTable("Participations");
        builder.HasKey(p => new { p.OffreId, p.ClientId });
        builder.HasOne<Offre>().WithMany().HasForeignKey(p => p.OffreId);
    }
}

internal sealed class BonConfiguration : IEntityTypeConfiguration<Bon>
{
    public void Configure(EntityTypeBuilder<Bon> builder)
    {
        builder.ToTable("Bons");
        builder.HasOne(b => b.Offre).WithMany().HasForeignKey(b => b.OffreId);
        builder.HasIndex(b => b.ClientId);
        builder.HasIndex(b => b.PassageOrigineId);
        // Un seul avantage par passage, même avec deux clics simultanés.
        builder.HasIndex(b => b.PassageUtiliseId).IsUnique().HasFilter("\"PassageUtiliseId\" IS NOT NULL");
        // Un seul bon d'anniversaire par an.
        builder.HasIndex(b => new { b.OffreId, b.ClientId, b.AnneeAnniversaire }).IsUnique().HasFilter("\"AnneeAnniversaire\" IS NOT NULL");
    }
}

internal sealed class EnvoiOffreConfiguration : IEntityTypeConfiguration<EnvoiOffre>
{
    public void Configure(EntityTypeBuilder<EnvoiOffre> builder)
    {
        builder.ToTable("EnvoisOffres");
        builder.Property(e => e.Resultat).HasMaxLength(300);
        // Une promo par client et par offre ; un message d'anniversaire par an.
        builder.HasIndex(e => new { e.OffreId, e.ClientId, e.Annee }).IsUnique();
    }
}
