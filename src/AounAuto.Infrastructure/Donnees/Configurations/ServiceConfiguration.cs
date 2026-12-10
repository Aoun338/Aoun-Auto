using AounAuto.Domain.Catalogue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.Property(s => s.Nom).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Categorie).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.PrestationCle).HasMaxLength(40);
        builder.Ignore(s => s.EstSurDevis);
        builder.HasData(DonneesDepart.Services);
    }
}
