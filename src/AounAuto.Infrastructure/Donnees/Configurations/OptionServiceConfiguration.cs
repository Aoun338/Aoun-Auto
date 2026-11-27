using AounAuto.Domain.Catalogue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class OptionServiceConfiguration : IEntityTypeConfiguration<OptionService>
{
    public void Configure(EntityTypeBuilder<OptionService> builder)
    {
        builder.ToTable("Options");
        builder.Property(o => o.Nom).HasMaxLength(200).IsRequired();
        builder.Ignore(o => o.EstSurDevis);
        builder.HasData(DonneesDepart.Options);
    }
}
