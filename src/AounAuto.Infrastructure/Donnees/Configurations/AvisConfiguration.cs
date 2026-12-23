using AounAuto.Domain.Atelier;
using AounAuto.Domain.Avis;
using AounAuto.Domain.Messagerie;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class DemandeAvisConfiguration : IEntityTypeConfiguration<DemandeAvis>
{
    public void Configure(EntityTypeBuilder<DemandeAvis> builder)
    {
        builder.ToTable("DemandesAvis", t => t.HasCheckConstraint("CK_DemandesAvis_Note", "\"Note\" IS NULL OR (\"Note\" >= 1 AND \"Note\" <= 5)"));
        builder.Property(d => d.Jeton).HasMaxLength(30).IsRequired();
        builder.Property(d => d.Resultat).HasMaxLength(DemandeAvis.ResultatMaximum);
        builder.Property(d => d.Commentaire).HasMaxLength(DemandeAvis.CommentaireMaximum);
        builder.Property(d => d.TraiteePar).HasMaxLength(100);
        builder.Property(d => d.Suivi).HasMaxLength(DemandeAvis.SuiviMaximum);
        builder.HasIndex(d => d.Jeton).IsUnique();
        // Une seule demande par visite, même si la tâche du matin passe deux fois.
        builder.HasIndex(d => d.PassageId).IsUnique();
        builder.HasIndex(d => new { d.ClientId, d.DemandeLe });
        builder.HasOne<Passage>().WithMany().HasForeignKey(d => d.PassageId);
        builder.HasOne<Client>().WithMany().HasForeignKey(d => d.ClientId);
    }
}

internal sealed class ReglagesAvisConfiguration : IEntityTypeConfiguration<ReglagesAvis>
{
    public void Configure(EntityTypeBuilder<ReglagesAvis> builder)
    {
        builder.ToTable("ReglagesAvis");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.LienGoogle).HasMaxLength(ReglagesAvis.LienMaximum);
        builder.HasData(new ReglagesAvis());
    }
}
