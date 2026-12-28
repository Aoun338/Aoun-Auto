using AounAuto.Domain.Garage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class ReglagesGarageConfiguration : IEntityTypeConfiguration<ReglagesGarage>
{
    public void Configure(EntityTypeBuilder<ReglagesGarage> builder)
    {
        builder.ToTable("Reglages");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Nom).HasMaxLength(200).IsRequired();
        builder.Property(r => r.CouleurBarre).HasMaxLength(7);
        builder.Property(r => r.CouleurAction).HasMaxLength(7);
        builder.Ignore(r => r.AdresseRenseignee);
        builder.Property(r => r.Adresse).HasMaxLength(500).IsRequired();
        // Stocké en integer[] PostgreSQL (0 = dimanche).
        builder.Property(r => r.JoursFermeture)
            .HasConversion(
                jours => jours.Select(j => (int)j).ToArray(),
                valeurs => valeurs.Select(v => (DayOfWeek)v).ToArray(),
                new ValueComparer<DayOfWeek[]>(
                    (a, b) => a!.SequenceEqual(b!),
                    jours => jours.Aggregate(0, (h, j) => HashCode.Combine(h, j)),
                    jours => jours.ToArray()));
        // Un message marketing coûte quelques centièmes de dollar : 4 décimales.
        builder.Property(r => r.CoutMessageMarketingUsd).HasPrecision(10, 4);
        builder.HasData(DonneesDepart.Reglages);
    }
}
