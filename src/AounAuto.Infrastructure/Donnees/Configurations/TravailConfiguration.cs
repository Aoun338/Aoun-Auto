using AounAuto.Domain.Atelier;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Comptes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class EtapeTravailConfiguration : IEntityTypeConfiguration<EtapeTravail>
{
    public void Configure(EntityTypeBuilder<EtapeTravail> builder)
    {
        builder.ToTable("EtapesTravail");
        builder.Property(e => e.Id).HasIdentityOptions(startValue: 10000);
        builder.Property(e => e.Poste).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Section).HasMaxLength(EtapeTravail.SectionMaximum);
        builder.Property(e => e.Libelle).HasMaxLength(EtapeTravail.LibelleMaximum);
        builder.Property(e => e.Consigne).HasMaxLength(EtapeTravail.ConsigneMaximum);
        builder.HasOne<Service>().WithMany().HasForeignKey(e => e.ServiceId).OnDelete(DeleteBehavior.Cascade);
        // Étapes de départ : migration MethodesProfessionnelles (DonneesTravail.InsertionEtapes).
    }
}

internal sealed class LigneTravailConfiguration : IEntityTypeConfiguration<LigneTravail>
{
    public void Configure(EntityTypeBuilder<LigneTravail> builder)
    {
        builder.ToTable("LignesTravail");
        builder.Property(l => l.Id).ValueGeneratedNever();
        // Pas de clé étrangère vers la méthode : la ligne est une copie, gardée comme preuve.
        builder.HasIndex(l => new { l.PassageId, l.EtapeId }).IsUnique();
        builder.HasOne<Passage>().WithMany().HasForeignKey(l => l.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(l => l.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.Section).HasMaxLength(EtapeTravail.SectionMaximum);
        builder.Property(l => l.Libelle).HasMaxLength(EtapeTravail.LibelleMaximum);
        builder.Property(l => l.Consigne).HasMaxLength(EtapeTravail.ConsigneMaximum);
        builder.Property(l => l.Par).HasMaxLength(100);
        builder.Property(l => l.Note).HasMaxLength(LigneTravail.NoteMaximum);
    }
}

internal sealed class CompteRenduMecaniqueConfiguration : IEntityTypeConfiguration<CompteRenduMecanique>
{
    public void Configure(EntityTypeBuilder<CompteRenduMecanique> builder)
    {
        builder.ToTable("ComptesRendusMecanique");
        builder.HasKey(c => c.PassageId);
        builder.HasOne<Passage>().WithOne().HasForeignKey<CompteRenduMecanique>(c => c.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(c => c.Constat).HasMaxLength(CompteRenduMecanique.TexteMaximum);
        builder.Property(c => c.TravauxFaits).HasMaxLength(CompteRenduMecanique.TexteMaximum);
        builder.Property(c => c.Pieces).HasMaxLength(CompteRenduMecanique.TexteMaximum);
        builder.Property(c => c.AFairePlusTard).HasMaxLength(CompteRenduMecanique.TexteMaximum);
        builder.Property(c => c.Par).HasMaxLength(100);
    }
}

internal sealed class SignalementConfiguration : IEntityTypeConfiguration<Signalement>
{
    public void Configure(EntityTypeBuilder<Signalement> builder)
    {
        builder.ToTable("Signalements");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.HasOne<Passage>().WithMany().HasForeignKey(s => s.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => s.ReponduLe);
        builder.Property(s => s.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(s => s.Texte).HasMaxLength(Signalement.TexteMaximum);
        builder.Property(s => s.Reponse).HasMaxLength(Signalement.TexteMaximum);
        builder.Property(s => s.Par).HasMaxLength(100);
        builder.Property(s => s.ReponduPar).HasMaxLength(100);
    }
}

internal sealed class RoutineConfiguration : IEntityTypeConfiguration<TacheRoutine>, IEntityTypeConfiguration<RoutineFaite>
{
    public void Configure(EntityTypeBuilder<TacheRoutine> builder)
    {
        builder.ToTable("TachesRoutine");
        builder.Property(t => t.Id).HasIdentityOptions(startValue: 1000);
        builder.Property(t => t.Moment).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Libelle).HasMaxLength(TacheRoutine.LibelleMaximum);
        builder.HasData(DonneesTravail.Routines);
    }

    public void Configure(EntityTypeBuilder<RoutineFaite> builder)
    {
        builder.ToTable("RoutinesFaites");
        builder.HasKey(r => new { r.Jour, r.TacheId });
        builder.HasOne<TacheRoutine>().WithMany().HasForeignKey(r => r.TacheId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(r => r.Par).HasMaxLength(100);
    }
}

internal sealed class AbsenceAdminConfiguration : IEntityTypeConfiguration<AbsenceAdmin>
{
    public void Configure(EntityTypeBuilder<AbsenceAdmin> builder)
    {
        builder.ToTable("AbsencesAdmin");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasOne<Utilisateur>().WithMany().HasForeignKey(a => a.RemplacantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.Au);
    }
}

internal sealed class ExceptionAtelierConfiguration : IEntityTypeConfiguration<ExceptionAtelier>
{
    public void Configure(EntityTypeBuilder<ExceptionAtelier> builder)
    {
        builder.ToTable("ExceptionsAtelier");
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.HasOne<Passage>().WithMany().HasForeignKey(e => e.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => e.Le);
        builder.Property(e => e.Motif).HasMaxLength(ExceptionAtelier.MotifMaximum);
        builder.Property(e => e.Par).HasMaxLength(100);
    }
}

internal sealed class DefautReleveConfiguration : IEntityTypeConfiguration<DefautReleve>
{
    public void Configure(EntityTypeBuilder<DefautReleve> builder)
    {
        builder.ToTable("DefautsReleves");
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.HasOne<Passage>().WithMany().HasForeignKey(d => d.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => new { d.Poste, d.Le });
        builder.Property(d => d.Libelle).HasMaxLength(200);
    }
}
