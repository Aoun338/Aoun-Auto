using AounAuto.Domain.Achats;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class DroitProfilConfiguration : IEntityTypeConfiguration<DroitProfil>
{
    public void Configure(EntityTypeBuilder<DroitProfil> builder)
    {
        builder.ToTable("DroitsProfil");
        builder.HasKey(d => new { d.Role, d.Droit });
        builder.Property(d => d.Role).HasMaxLength(30);
        builder.Property(d => d.Droit).HasMaxLength(60);
        builder.HasData(Droits.ParDefaut.Select(d => new DroitProfil { Role = d.Role, Droit = d.Droit }));
    }
}

internal sealed class CategorieProduitConfiguration : IEntityTypeConfiguration<CategorieProduit>
{
    public void Configure(EntityTypeBuilder<CategorieProduit> builder)
    {
        builder.ToTable("CategoriesProduit");
        builder.Property(c => c.Nom).HasMaxLength(CategorieProduit.NomMaximum).IsRequired();
        builder.Property(c => c.ColonneCaisse).HasConversion<string>().HasMaxLength(20);
        builder.HasData(
            Categorie(1, "Huiles et lubrifiants", ColonneDepense.Mecanique),
            Categorie(2, "Filtres", ColonneDepense.Mecanique),
            Categorie(3, "Pièces mécaniques", ColonneDepense.Mecanique),
            Categorie(4, "Produits de lavage et detailing", ColonneDepense.Lavage),
            Categorie(5, "Outillage et équipement", ColonneDepense.Commun),
            Categorie(6, "Consommables d'atelier", ColonneDepense.Commun),
            Categorie(7, "Autres dépenses", ColonneDepense.Commun));
    }

    private static CategorieProduit Categorie(int id, string nom, ColonneDepense colonne) =>
        new() { Id = id, Nom = nom, Ordre = id, ColonneCaisse = colonne, Active = true };
}

internal sealed class FournisseurConfiguration : IEntityTypeConfiguration<Fournisseur>
{
    public void Configure(EntityTypeBuilder<Fournisseur> builder)
    {
        builder.ToTable("Fournisseurs");
        builder.Property(f => f.Nom).HasMaxLength(Fournisseur.NomMaximum).IsRequired();
        builder.Property(f => f.MatriculeFiscal).HasMaxLength(40);
        builder.Property(f => f.Telephone).HasMaxLength(30);
        builder.Property(f => f.Adresse).HasMaxLength(Fournisseur.TexteMaximum);
        builder.Property(f => f.Note).HasMaxLength(Fournisseur.TexteMaximum);
        builder.HasIndex(f => f.Nom);
    }
}

internal sealed class ProduitConfiguration : IEntityTypeConfiguration<Produit>
{
    public void Configure(EntityTypeBuilder<Produit> builder)
    {
        builder.ToTable("Produits");
        builder.Property(p => p.Nom).HasMaxLength(Produit.NomMaximum).IsRequired();
        builder.Property(p => p.Marque).HasMaxLength(60);
        builder.Property(p => p.Reference).HasMaxLength(60);
        builder.Property(p => p.Compatibilite).HasMaxLength(Produit.TexteMaximum);
        builder.Property(p => p.Emplacement).HasMaxLength(80);
        builder.Property(p => p.Unite).HasConversion<string>().HasMaxLength(20);
        // Deux sorties en même temps ne doivent pas écraser la quantité de l'autre.
        builder.Property(p => p.Quantite).IsConcurrencyToken();
        builder.Ignore(p => p.SousLeSeuil);
        builder.Ignore(p => p.Valeur);
        builder.HasOne<CategorieProduit>().WithMany().HasForeignKey(p => p.CategorieId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Fournisseur>().WithMany().HasForeignKey(p => p.FournisseurId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(p => p.Nom);
        builder.HasIndex(p => p.Reference);
    }
}

internal sealed class MouvementStockConfiguration : IEntityTypeConfiguration<MouvementStock>
{
    public void Configure(EntityTypeBuilder<MouvementStock> builder)
    {
        builder.ToTable("MouvementsStock");
        builder.Property(m => m.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.Motif).HasMaxLength(MouvementStock.MotifMaximum);
        builder.HasOne<Produit>().WithMany().HasForeignKey(m => m.ProduitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.ProduitId, m.Le });
        builder.HasIndex(m => m.AchatId);
    }
}

internal sealed class AchatConfiguration : IEntityTypeConfiguration<Achat>
{
    public void Configure(EntityTypeBuilder<Achat> builder)
    {
        builder.ToTable("Achats");
        builder.Property(a => a.NumeroFacture).HasMaxLength(60);
        builder.Property(a => a.PayePar).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.ModePaiement).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Note).HasMaxLength(Achat.NoteMaximum);
        builder.Property(a => a.MotifAnnulation).HasMaxLength(Achat.MotifMaximum);
        builder.Ignore(a => a.SortDeLaCaisse);
        builder.Ignore(a => a.Ecart);
        builder.HasOne<Fournisseur>().WithMany().HasForeignKey(a => a.FournisseurId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CategorieProduit>().WithMany().HasForeignKey(a => a.CategorieId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(a => a.Lignes).WithOne().HasForeignKey(l => l.AchatId).OnDelete(DeleteBehavior.Cascade);
        // Une facture d'un fournisseur ne s'enregistre qu'une fois (les achats annulés ne comptent pas).
        builder.HasIndex(a => new { a.FournisseurId, a.NumeroFacture }).IsUnique()
            .HasFilter("\"NumeroFacture\" IS NOT NULL AND \"Statut\" <> 'Annule'");
        builder.HasIndex(a => a.Date);
        builder.HasIndex(a => a.CreePar);
    }
}

internal sealed class LigneAchatConfiguration : IEntityTypeConfiguration<LigneAchat>
{
    public void Configure(EntityTypeBuilder<LigneAchat> builder)
    {
        builder.ToTable("LignesAchat");
        builder.Property(l => l.Libelle).HasMaxLength(160);
        builder.Property(l => l.TauxTva).HasPrecision(5, 2);
        builder.Ignore(l => l.CoutUnitaire);
        builder.HasOne<Produit>().WithMany().HasForeignKey(l => l.ProduitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PieceJointeConfiguration : IEntityTypeConfiguration<PieceJointe>
{
    public void Configure(EntityTypeBuilder<PieceJointe> builder)
    {
        builder.ToTable("PiecesJointes");
        builder.Property(p => p.Fichier).HasMaxLength(120);
        builder.Property(p => p.TypeContenu).HasMaxLength(40);
        builder.Property(p => p.Empreinte).HasMaxLength(64);
        builder.HasOne<Achat>().WithMany().HasForeignKey(p => p.AchatId).OnDelete(DeleteBehavior.Restrict);
        // Le même fichier ne justifie jamais deux achats.
        builder.HasIndex(p => p.Empreinte).IsUnique();
        builder.HasIndex(p => p.AchatId);
    }
}
