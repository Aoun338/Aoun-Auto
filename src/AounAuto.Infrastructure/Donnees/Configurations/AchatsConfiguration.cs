using AounAuto.Domain.Achats;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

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
        builder.HasIndex(m => m.PassageId);
        // Une sortie ne s'annule qu'une fois.
        builder.HasIndex(m => m.MouvementAnnuleId).IsUnique().HasFilter("\"MouvementAnnuleId\" IS NOT NULL");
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
        builder.HasOne<LigneCommande>().WithMany().HasForeignKey(l => l.LigneCommandeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Produit>().WithMany().HasForeignKey(l => l.ProduitId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CommandeFournisseurConfiguration : IEntityTypeConfiguration<CommandeFournisseur>
{
    public void Configure(EntityTypeBuilder<CommandeFournisseur> builder)
    {
        builder.ToTable("CommandesFournisseur");
        builder.Property(c => c.Numero).HasDefaultValueSql("nextval('\"NumerosCommande\"')").ValueGeneratedOnAdd();
        builder.HasIndex(c => c.Numero).IsUnique();
        builder.Property(c => c.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Note).HasMaxLength(CommandeFournisseur.NoteMaximum);
        builder.Property(c => c.Motif).HasMaxLength(CommandeFournisseur.MotifMaximum);
        builder.Property(c => c.Version).IsConcurrencyToken();
        builder.Ignore(c => c.EnCours);
        builder.Ignore(c => c.PeutRecevoir);
        builder.Ignore(c => c.TotalEstime);
        builder.HasOne<Fournisseur>().WithMany().HasForeignKey(c => c.FournisseurId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Lignes).WithOne().HasForeignKey(l => l.CommandeId).OnDelete(DeleteBehavior.Cascade);
        // Une seule commande à valider par fournisseur (et une seule sans fournisseur) : l'appli complète la même.
        builder.HasIndex(c => c.FournisseurId).IsUnique().AreNullsDistinct(false).HasFilter("\"Statut\" = 'AValider'");
        builder.HasIndex(c => c.Statut);
    }
}

internal sealed class LigneCommandeConfiguration : IEntityTypeConfiguration<LigneCommande>
{
    public void Configure(EntityTypeBuilder<LigneCommande> builder)
    {
        builder.ToTable("LignesCommande");
        // L'identifiant est donné par le code : une ligne ajoutée à une commande déjà en base est bien une insertion.
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Libelle).HasMaxLength(LigneCommande.LibelleMaximum);
        builder.Ignore(l => l.Reste);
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

internal sealed class DemandeRemboursementConfiguration : IEntityTypeConfiguration<DemandeRemboursement>
{
    public void Configure(EntityTypeBuilder<DemandeRemboursement> builder)
    {
        builder.ToTable("DemandesRemboursement");
        builder.Property(d => d.Beneficiaire).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Statut).HasConversion<string>().HasMaxLength(30);
        builder.Property(d => d.Note).HasMaxLength(DemandeRemboursement.NoteMaximum);
        builder.Property(d => d.MotifRefus).HasMaxLength(DemandeRemboursement.MotifMaximum);
        builder.Property(d => d.TotalVerse).IsConcurrencyToken();
        builder.Ignore(d => d.Reste);
        builder.Ignore(d => d.Active);
        builder.HasOne<Achat>().WithMany().HasForeignKey(d => d.AchatId).OnDelete(DeleteBehavior.Restrict);
        // Une seule demande en cours par achat (une demande refusée n'empêche pas d'en refaire une).
        builder.HasIndex(d => d.AchatId).IsUnique().HasFilter("\"Statut\" <> 'Refusee'");
        builder.HasIndex(d => d.Statut);
    }
}

internal sealed class ReglementConfiguration : IEntityTypeConfiguration<Reglement>
{
    public void Configure(EntityTypeBuilder<Reglement> builder)
    {
        builder.ToTable("Reglements");
        builder.Property(r => r.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.Mode).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.Note).HasMaxLength(Reglement.NoteMaximum);
        builder.Ignore(r => r.EstAnnulation);
        builder.Ignore(r => r.Annule);
        builder.Ignore(r => r.SortDeLaCaisse);
        builder.HasOne<Achat>().WithMany().HasForeignKey(r => r.AchatId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DemandeRemboursement>().WithMany().HasForeignKey(r => r.DemandeRemboursementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => r.AchatId);
        // Un règlement ne s'annule qu'une fois.
        builder.HasIndex(r => r.AnnuleReglementId).IsUnique().HasFilter("\"AnnuleReglementId\" IS NOT NULL");
    }
}

internal sealed class EcritureJournalConfiguration : IEntityTypeConfiguration<EcritureJournal>
{
    public void Configure(EntityTypeBuilder<EcritureJournal> builder)
    {
        builder.ToTable("JournalFinancier");
        builder.Property(e => e.Objet).HasMaxLength(30);
        builder.Property(e => e.Action).HasMaxLength(60);
        builder.Property(e => e.Details).HasColumnType("jsonb");
        builder.Property(e => e.Motif).HasMaxLength(EcritureJournal.MotifMaximum);
        builder.HasIndex(e => new { e.Objet, e.ObjetId });
        builder.HasIndex(e => e.AchatId);
        builder.HasIndex(e => e.Le);
    }
}

internal sealed class ConsommationServiceConfiguration : IEntityTypeConfiguration<ConsommationService>
{
    public void Configure(EntityTypeBuilder<ConsommationService> builder)
    {
        builder.ToTable("ConsommationsService");
        builder.Property(c => c.Note).HasMaxLength(ConsommationService.NoteMaximum);
        builder.HasOne<Domain.Catalogue.Service>().WithMany().HasForeignKey(c => c.ServiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Produit>().WithMany().HasForeignKey(c => c.ProduitId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Domain.Catalogue.CategorieVehicule>().WithMany().HasForeignKey(c => c.CategorieVehiculeId).OnDelete(DeleteBehavior.Cascade);
        // Un produit une seule fois par service et par catégorie (NULLS NOT DISTINCT : une seule ligne « toutes catégories »).
        builder.HasIndex(c => new { c.ServiceId, c.ProduitId, c.CategorieVehiculeId }).IsUnique().AreNullsDistinct(false);
    }
}
