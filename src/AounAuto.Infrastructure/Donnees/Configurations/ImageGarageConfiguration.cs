using AounAuto.Domain.Garage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class ImageGarageConfiguration : IEntityTypeConfiguration<ImageGarage>
{
    public void Configure(EntityTypeBuilder<ImageGarage> builder)
    {
        builder.ToTable("ImagesGarage");
        builder.HasKey(i => i.Cle);
        builder.Property(i => i.Cle).HasMaxLength(50);
        builder.Property(i => i.Fichier).HasMaxLength(200).IsRequired();
        builder.Property(i => i.TypeContenu).HasMaxLength(50).IsRequired();
    }
}
