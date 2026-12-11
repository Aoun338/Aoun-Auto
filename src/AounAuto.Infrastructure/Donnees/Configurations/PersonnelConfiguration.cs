using AounAuto.Domain.Garage;
using AounAuto.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class EmployeConfiguration : IEntityTypeConfiguration<Employe>
{
    public void Configure(EntityTypeBuilder<Employe> builder)
    {
        builder.ToTable("Employes");
        builder.Property(e => e.Nom).HasMaxLength(Employe.NomMaximum).IsRequired();
        builder.Property(e => e.Telephone).HasMaxLength(20);
        builder.Property(e => e.Note).HasMaxLength(Employe.NoteMaximum);
        // Stocké en integer[] PostgreSQL (mêmes valeurs que TypePoste).
        builder.Property(e => e.Postes)
            .HasConversion(
                postes => postes.Select(p => (int)p).ToArray(),
                valeurs => valeurs.Select(v => (TypePoste)v).ToArray(),
                new ValueComparer<TypePoste[]>(
                    (a, b) => a!.SequenceEqual(b!),
                    postes => postes.Aggregate(0, (h, p) => HashCode.Combine(h, p)),
                    postes => postes.ToArray()));
    }
}

internal sealed class CreneauPlanningConfiguration : IEntityTypeConfiguration<CreneauPlanning>
{
    public void Configure(EntityTypeBuilder<CreneauPlanning> builder)
    {
        builder.ToTable("Planning");
        // Un seul créneau par employé et par jour.
        builder.HasKey(c => new { c.EmployeId, c.Jour });
        builder.Property(c => c.Poste).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(c => c.Duree);
        builder.HasOne<Employe>().WithMany().HasForeignKey(c => c.EmployeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => c.Jour);
    }
}

internal sealed class PresenceConfiguration : IEntityTypeConfiguration<Presence>
{
    public void Configure(EntityTypeBuilder<Presence> builder)
    {
        builder.ToTable("Presences");
        builder.HasKey(p => new { p.EmployeId, p.Jour });
        builder.Property(p => p.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Note).HasMaxLength(Presence.NoteMaximum);
        builder.Ignore(p => p.ATravaille);
        builder.HasOne<Employe>().WithMany().HasForeignKey(p => p.EmployeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => p.Jour);
    }
}
