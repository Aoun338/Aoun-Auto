using AounAuto.Domain.Catalogue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class CategorieVehiculeConfiguration : IEntityTypeConfiguration<CategorieVehicule>
{
    public void Configure(EntityTypeBuilder<CategorieVehicule> builder)
    {
        builder.ToTable("CategoriesVehicule");
        builder.Property(c => c.Nom).HasMaxLength(60).IsRequired();
        builder.Property(c => c.Silhouette).HasMaxLength(20).IsRequired();
        builder.HasData(DonneesDepart.CategoriesVehicule);
    }
}

internal sealed class ModeleVehiculeConfiguration : IEntityTypeConfiguration<ModeleVehicule>
{
    public void Configure(EntityTypeBuilder<ModeleVehicule> builder)
    {
        builder.ToTable("ModelesVehicule");
        builder.Property(m => m.Marque).HasMaxLength(60).IsRequired();
        builder.Property(m => m.Modele).HasMaxLength(60).IsRequired();
        builder.Property(m => m.Photo).HasMaxLength(200);
        builder.Ignore(m => m.NomComplet);
        builder.HasIndex(m => new { m.Marque, m.Modele }).IsUnique();
        builder.HasOne(m => m.Categorie).WithMany().HasForeignKey(m => m.CategorieVehiculeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(DonneesDepart.ModelesVehicule);
    }
}

internal sealed class TarifServiceConfiguration : IEntityTypeConfiguration<TarifService>
{
    public void Configure(EntityTypeBuilder<TarifService> builder)
    {
        builder.ToTable("TarifsServices");
        builder.HasIndex(t => new { t.ServiceId, t.CategorieVehiculeId }).IsUnique();
        builder.HasOne<Service>().WithMany().HasForeignKey(t => t.ServiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CategorieVehicule>().WithMany().HasForeignKey(t => t.CategorieVehiculeId).OnDelete(DeleteBehavior.Cascade);
        // Aucune donnée de départ : la grille commence vide (« prix à confirmer »), aucun prix inventé.
    }
}
