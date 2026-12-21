using AounAuto.Domain.RendezVous;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class DemandeRdvConfiguration : IEntityTypeConfiguration<DemandeRdv>
{
    public void Configure(EntityTypeBuilder<DemandeRdv> builder)
    {
        builder.ToTable("RendezVous");
        builder.Property(r => r.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.NotificationClient).HasMaxLength(300);
        // PostgreSQL stocke les instants en UTC.
        builder.Property(r => r.Debut).HasConversion(d => d.ToUniversalTime(), d => d);
        builder.Property(r => r.Fin).HasConversion(d => d.ToUniversalTime(), d => d);
        builder.HasIndex(r => new { r.Statut, r.Debut });
        builder.HasOne(r => r.Client).WithMany().HasForeignKey(r => r.ClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Service).WithMany().HasForeignKey(r => r.ServiceId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(r => r.Origine).HasConversion<string>().HasMaxLength(20).HasDefaultValue(OrigineRdv.WhatsApp).HasSentinel((OrigineRdv)0);
        builder.Property(r => r.StatutPrixAnnonce).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.PrixAnnonceTtc).HasPrecision(10, 3);
        builder.Property(r => r.VehiculeDescription).HasMaxLength(100);
        builder.Property(r => r.Options).HasMaxLength(300);
        builder.Property(r => r.Immatriculation).HasMaxLength(30);
        builder.Property(r => r.TelephoneContact).HasMaxLength(20);
        builder.Property(r => r.Commentaire).HasMaxLength(500);
        builder.HasOne<AounAuto.Domain.Atelier.Vehicule>().WithMany().HasForeignKey(r => r.VehiculeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<AounAuto.Domain.Catalogue.CategorieVehicule>().WithMany().HasForeignKey(r => r.CategorieVehiculeId).OnDelete(DeleteBehavior.SetNull);
    }
}
