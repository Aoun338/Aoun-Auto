using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Personnel;
using AounAuto.Domain.Planning;
using AounAuto.Domain.Relances;
using AounAuto.Domain.RendezVous;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class RythmeEntretienConfiguration : IEntityTypeConfiguration<RythmeEntretien>
{
    public void Configure(EntityTypeBuilder<RythmeEntretien> builder)
    {
        builder.ToTable("RythmesEntretien");
        builder.HasKey(r => r.ServiceId);
        builder.Property(r => r.ServiceId).ValueGeneratedNever();
        builder.HasOne<Service>().WithOne().HasForeignKey<RythmeEntretien>(r => r.ServiceId).OnDelete(DeleteBehavior.Cascade);
        // Vidange tous les 6 mois : hypothèse de départ du projet, modifiable par l'admin sur la page Relances.
        builder.HasData(new RythmeEntretien { ServiceId = 9, Mois = 6 });
    }
}

internal sealed class RelanceEntretienConfiguration : IEntityTypeConfiguration<RelanceEntretien>
{
    public void Configure(EntityTypeBuilder<RelanceEntretien> builder)
    {
        builder.ToTable("RelancesEntretien");
        builder.Property(r => r.Id).ValueGeneratedNever();
        // Une relance par échéance : deux envois simultanés n'en laissent passer qu'un.
        builder.HasIndex(r => r.PassageId).IsUnique();
        builder.HasIndex(r => r.Le);
        builder.HasOne<Passage>().WithOne().HasForeignKey<RelanceEntretien>(r => r.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(r => r.Etat).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Par).HasMaxLength(100);
        builder.Property(r => r.Resultat).HasMaxLength(RelanceEntretien.ResultatMaximum);
    }
}

internal sealed class RappelPapierConfiguration : IEntityTypeConfiguration<RappelPapier>
{
    public void Configure(EntityTypeBuilder<RappelPapier> builder)
    {
        builder.ToTable("RappelsPapiers");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasIndex(r => new { r.VehiculeId, r.Type, r.Echeance }).IsUnique();
        builder.HasIndex(r => r.Le);
        builder.HasOne<Vehicule>().WithMany().HasForeignKey(r => r.VehiculeId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(r => r.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Etat).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Par).HasMaxLength(100);
        builder.Property(r => r.Resultat).HasMaxLength(RelanceEntretien.ResultatMaximum);
    }
}

internal sealed class AffectationConfiguration : IEntityTypeConfiguration<Affectation>
{
    public void Configure(EntityTypeBuilder<Affectation> builder)
    {
        builder.ToTable("Affectations", t => t.HasCheckConstraint("CK_Affectations_Travail", "(\"RdvId\" IS NULL) <> (\"PassageId\" IS NULL)"));
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasIndex(a => a.RdvId).IsUnique();
        builder.HasIndex(a => a.PassageId).IsUnique();
        builder.HasOne<DemandeRdv>().WithOne().HasForeignKey<Affectation>(a => a.RdvId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Passage>().WithOne().HasForeignKey<Affectation>(a => a.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Employe>().WithMany().HasForeignKey(a => a.EmployeId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(a => a.Par).HasMaxLength(100);
        builder.Property(a => a.Note).HasMaxLength(Affectation.NoteMaximum);
    }
}
