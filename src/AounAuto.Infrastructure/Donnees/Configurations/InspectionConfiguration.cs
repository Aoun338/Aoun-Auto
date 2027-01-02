using AounAuto.Domain.Atelier;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class InspectionConfiguration : IEntityTypeConfiguration<Inspection>
{
    public void Configure(EntityTypeBuilder<Inspection> builder)
    {
        builder.ToTable("Inspections");
        builder.HasIndex(i => i.PassageId).IsUnique();
        builder.HasOne(i => i.Passage).WithOne().HasForeignKey<Inspection>(i => i.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(i => i.Carburant).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.ObjetsLaisses).HasMaxLength(500);
        builder.Property(i => i.Remarque).HasMaxLength(1000);
        builder.Property(i => i.FaitePar).HasMaxLength(100);
        builder.OwnsMany(i => i.Degats, d =>
        {
            d.ToTable("DegatsInspection");
            d.WithOwner().HasForeignKey("InspectionId");
            d.Property<int>("Id");
            d.HasKey("Id");
            d.Property(x => x.Zone).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            d.Property(x => x.Note).HasMaxLength(200);
        });
        // Comme les réponses du contrôle qualité : une colonne jsonb suffit.
        builder.OwnsMany(i => i.Points, r =>
        {
            r.ToJson();
            r.Property(x => x.Resultat).HasConversion<string>();
        });
        builder.HasMany(i => i.Photos).WithOne().HasForeignKey(p => p.InspectionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PhotoInspectionConfiguration : IEntityTypeConfiguration<PhotoInspection>
{
    public void Configure(EntityTypeBuilder<PhotoInspection> builder)
    {
        builder.ToTable("PhotosInspection");
        builder.Property(p => p.Fichier).HasMaxLength(60);
        builder.Property(p => p.TypeContenu).HasMaxLength(30);
    }
}
