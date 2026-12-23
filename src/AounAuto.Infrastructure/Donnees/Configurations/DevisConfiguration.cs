using AounAuto.Domain.Achats;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Reparations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class DevisConfiguration : IEntityTypeConfiguration<Devis>
{
    public void Configure(EntityTypeBuilder<Devis> builder)
    {
        builder.ToTable("Devis");
        builder.Property(d => d.Numero).HasDefaultValueSql("nextval('\"NumerosDevis\"')");
        builder.HasIndex(d => d.Numero).IsUnique();
        builder.Property(d => d.Diagnostic).HasMaxLength(Devis.DiagnosticMaximum);
        builder.Property(d => d.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.CreePar).HasMaxLength(Devis.NomMaximum);
        builder.Property(d => d.ValidePar).HasMaxLength(Devis.NomMaximum);
        builder.Property(d => d.ReponseNoteePar).HasMaxLength(Devis.NomMaximum);
        builder.Property(d => d.ARevoir).HasMaxLength(Devis.MotifMaximum);
        builder.Property(d => d.Motif).HasMaxLength(Devis.MotifMaximum);
        builder.Property(d => d.EnvoiWhatsApp).HasMaxLength(200);
        builder.Property(d => d.Jeton).HasMaxLength(32);
        builder.HasIndex(d => d.Jeton).IsUnique();
        builder.HasIndex(d => d.PassageId);
        builder.HasIndex(d => d.Statut);
        builder.HasOne<Passage>().WithMany().HasForeignKey(d => d.PassageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Lignes).WithOne().HasForeignKey(l => l.DevisId).OnDelete(DeleteBehavior.Cascade);
        // Deux personnes sur le même devis (ou le client qui répond pendant une reprise) : la seconde écriture est refusée.
        builder.Property<uint>("Version").IsRowVersion();
    }
}

internal sealed class LigneDevisConfiguration : IEntityTypeConfiguration<LigneDevis>
{
    public void Configure(EntityTypeBuilder<LigneDevis> builder)
    {
        builder.ToTable("LignesDevis");
        // L'identifiant vient du domaine : sans cela, EF prendrait une ligne ajoutée à un devis existant pour une ligne déjà en base.
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.Libelle).HasMaxLength(LigneDevis.LibelleMaximum);
        builder.HasOne<Produit>().WithMany().HasForeignKey(l => l.ProduitId).OnDelete(DeleteBehavior.SetNull);
    }
}
