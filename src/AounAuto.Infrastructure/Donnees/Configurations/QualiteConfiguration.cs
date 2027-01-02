using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class PointControleConfiguration : IEntityTypeConfiguration<PointControle>
{
    public void Configure(EntityTypeBuilder<PointControle> builder)
    {
        builder.ToTable("PointsControle");
        // Les points de départ ont les numéros 1 à 34 (remise) et 101 à 112 (arrivée) : ceux de l'admin commencent à 1000.
        builder.Property(p => p.Id).HasIdentityOptions(startValue: 1000);
        builder.Property(p => p.Section).HasMaxLength(PointControle.SectionMaximum).IsRequired();
        builder.Property(p => p.Libelle).HasMaxLength(PointControle.LibelleMaximum).IsRequired();
        // integer[] PostgreSQL, comme les postes d'un employé.
        builder.Property(p => p.Postes)
            .HasConversion(
                postes => postes.Select(p => (int)p).ToArray(),
                valeurs => valeurs.Select(v => (TypePoste)v).ToArray(),
                new ValueComparer<TypePoste[]>(
                    (a, b) => a!.SequenceEqual(b!),
                    postes => postes.Aggregate(0, (h, p) => HashCode.Combine(h, p)),
                    postes => postes.ToArray()));
        builder.HasData(DonneesDepart.PointsControle);
    }
}

internal sealed class ControleQualiteConfiguration : IEntityTypeConfiguration<ControleQualite>
{
    public void Configure(EntityTypeBuilder<ControleQualite> builder)
    {
        builder.ToTable("ControlesQualite");
        builder.HasIndex(c => c.PassageId).IsUnique();
        builder.HasOne<Passage>().WithOne().HasForeignKey<ControleQualite>(c => c.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(c => c.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.DemandePar).HasMaxLength(ControleQualite.NomMaximum);
        builder.Property(c => c.ControlePar).HasMaxLength(ControleQualite.NomMaximum);
        builder.Property(c => c.Remarque).HasMaxLength(ControleQualite.RemarqueMaximum);
        builder.Ignore(c => c.Defauts);
        // Les réponses vivent avec le contrôle : une colonne jsonb suffit.
        builder.OwnsMany(c => c.Reponses, r =>
        {
            r.ToJson();
            r.Property(x => x.Resultat).HasConversion<string>();
        });
    }
}

internal sealed class DemandeAccesMecaniqueConfiguration : IEntityTypeConfiguration<DemandeAccesMecanique>
{
    public void Configure(EntityTypeBuilder<DemandeAccesMecanique> builder)
    {
        builder.ToTable("DemandesAccesMecanique");
        builder.Property(d => d.NomCompte).HasMaxLength(100).IsRequired();
        builder.Property(d => d.Motif).HasMaxLength(DemandeAccesMecanique.MotifMaximum);
        builder.Property(d => d.DecideePar).HasMaxLength(100);
        builder.Property(d => d.Statut).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(d => new { d.CompteId, d.Jour });
        builder.HasIndex(d => d.Jour);
    }
}

internal sealed class DroitProfilConfiguration : IEntityTypeConfiguration<AounAuto.Domain.Comptes.DroitProfil>
{
    public void Configure(EntityTypeBuilder<AounAuto.Domain.Comptes.DroitProfil> builder)
    {
        builder.ToTable("DroitsProfils");
        builder.HasKey(d => new { d.Role, d.Module });
        builder.Property(d => d.Role).HasMaxLength(30);
        builder.Property(d => d.Module).HasMaxLength(30);
        // Accès de départ : ce que chaque profil faisait avant la page des accès.
        builder.HasData(AounAuto.Domain.Comptes.Modules.ParDefaut
            .SelectMany(p => p.Value.Select(m => new AounAuto.Domain.Comptes.DroitProfil { Role = p.Key, Module = m })).ToArray());
    }
}
