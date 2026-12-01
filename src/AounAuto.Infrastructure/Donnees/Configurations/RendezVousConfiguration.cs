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
    }
}
