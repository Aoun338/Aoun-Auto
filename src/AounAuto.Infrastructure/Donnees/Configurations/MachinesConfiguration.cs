using AounAuto.Domain.Machines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class MachineConfiguration : IEntityTypeConfiguration<Machine>
{
    public void Configure(EntityTypeBuilder<Machine> builder)
    {
        builder.ToTable("Machines");
        builder.Property(m => m.Nom).HasMaxLength(Machine.NomMaximum).IsRequired();
        builder.Property(m => m.Emplacement).HasMaxLength(Machine.TexteMaximum);
        builder.Property(m => m.Marque).HasMaxLength(Machine.TexteMaximum);
        builder.Property(m => m.NumeroSerie).HasMaxLength(Machine.TexteMaximum);
        builder.Property(m => m.Technicien1).HasMaxLength(Machine.TexteMaximum);
        builder.Property(m => m.Telephone1).HasMaxLength(Machine.TelephoneMaximum);
        builder.Property(m => m.Technicien2).HasMaxLength(Machine.TexteMaximum);
        builder.Property(m => m.Telephone2).HasMaxLength(Machine.TelephoneMaximum);
        builder.Property(m => m.Note).HasMaxLength(Machine.NoteMaximum);
    }
}

internal sealed class TacheEntretienConfiguration : IEntityTypeConfiguration<TacheEntretien>
{
    public void Configure(EntityTypeBuilder<TacheEntretien> builder)
    {
        builder.ToTable("TachesEntretien");
        builder.Property(t => t.Libelle).HasMaxLength(TacheEntretien.LibelleMaximum).IsRequired();
        builder.Property(t => t.Consigne).HasMaxLength(TacheEntretien.ConsigneMaximum);
        builder.Property(t => t.FaitPar).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Unite).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Moment).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Mesure).HasMaxLength(TacheEntretien.MesureMaximum);
        builder.Property(t => t.UniteMesure).HasMaxLength(15);
        builder.HasOne<Machine>().WithMany().HasForeignKey(t => t.MachineId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExecutionEntretienConfiguration : IEntityTypeConfiguration<ExecutionEntretien>
{
    public void Configure(EntityTypeBuilder<ExecutionEntretien> builder)
    {
        builder.ToTable("ExecutionsEntretien");
        builder.Property(e => e.Par).HasMaxLength(100).IsRequired();
        builder.Property(e => e.Note).HasMaxLength(ExecutionEntretien.NoteMaximum);
        builder.HasOne<TacheEntretien>().WithMany().HasForeignKey(e => e.TacheId).OnDelete(DeleteBehavior.Restrict);
        // Un double appui ne compte pas deux fois.
        builder.HasIndex(e => new { e.TacheId, e.Jour }).IsUnique();
        builder.HasIndex(e => new { e.MachineId, e.Le });
    }
}

internal sealed class PanneMachineConfiguration : IEntityTypeConfiguration<PanneMachine>
{
    public void Configure(EntityTypeBuilder<PanneMachine> builder)
    {
        builder.ToTable("PannesMachines");
        builder.Property(p => p.Description).HasMaxLength(PanneMachine.TexteMaximum).IsRequired();
        builder.Property(p => p.Reparation).HasMaxLength(PanneMachine.TexteMaximum);
        builder.Property(p => p.SignaleePar).HasMaxLength(100).IsRequired();
        builder.Property(p => p.RepareePar).HasMaxLength(100);
        builder.HasOne<Machine>().WithMany().HasForeignKey(p => p.MachineId).OnDelete(DeleteBehavior.Restrict);
        // Une seule panne ouverte par machine.
        builder.HasIndex(p => p.MachineId).IsUnique().HasFilter("\"RepareeLe\" IS NULL").HasDatabaseName("IX_PannesMachines_Ouverte");
    }
}

internal sealed class FichierMachineConfiguration : IEntityTypeConfiguration<FichierMachine>
{
    public void Configure(EntityTypeBuilder<FichierMachine> builder)
    {
        builder.ToTable("FichiersMachines");
        builder.Property(f => f.Fichier).HasMaxLength(100).IsRequired();
        builder.Property(f => f.TypeContenu).HasMaxLength(50).IsRequired();
        builder.HasOne<Machine>().WithMany().HasForeignKey(f => f.MachineId).OnDelete(DeleteBehavior.Restrict);
    }
}
