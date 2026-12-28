using AounAuto.Domain.Atelier;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class VehiculeConfiguration : IEntityTypeConfiguration<Vehicule>
{
    public void Configure(EntityTypeBuilder<Vehicule> builder)
    {
        builder.Property(v => v.Immatriculation).HasMaxLength(30);
        builder.Property(v => v.Modele).HasMaxLength(100);
        builder.Property(v => v.Couleur).HasMaxLength(20);
        builder.HasIndex(v => new { v.ClientId, v.Immatriculation }).IsUnique();
        builder.HasOne(v => v.Categorie).WithMany().HasForeignKey(v => v.CategorieVehiculeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(v => v.ModeleReference).WithMany().HasForeignKey(v => v.ModeleVehiculeId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class PassageConfiguration : IEntityTypeConfiguration<Passage>
{
    public void Configure(EntityTypeBuilder<Passage> builder)
    {
        builder.Property(p => p.Travaux).HasMaxLength(500);
        builder.HasOne<Domain.Catalogue.Service>().WithMany().HasForeignKey(p => p.ServiceId).OnDelete(DeleteBehavior.SetNull);
        // Un rendez-vous = une seule voiture arrivée.
        builder.HasOne<Domain.RendezVous.DemandeRdv>().WithMany().HasForeignKey(p => p.RendezVousId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(p => p.RendezVousId).IsUnique();
        builder.Property(p => p.Poste).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Etape).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(p => new { p.ClientId, p.Etape });
        builder.HasIndex(p => new { p.Etape, p.PayeeLe }); // recettes de la caisse
        builder.HasOne(p => p.Client).WithMany().HasForeignKey(p => p.ClientId).OnDelete(DeleteBehavior.Restrict);
    }
}
