using AounAuto.Domain.Atelier;
using AounAuto.Domain.Vidanges;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class VidangeConfiguration : IEntityTypeConfiguration<FicheMoteur>, IEntityTypeConfiguration<VidangePassage>, IEntityTypeConfiguration<Vehicule>
{
    public void Configure(EntityTypeBuilder<FicheMoteur> builder)
    {
        builder.ToTable("FichesMoteur");
        // Fiches de départ : migration VidangeGuidee (DonneesVidange.InsertionFiches), pas HasData, pour ne jamais écraser une fiche corrigée.
        builder.Property(f => f.Marque).HasMaxLength(60);
        builder.Property(f => f.Modele).HasMaxLength(80);
        builder.Property(f => f.Moteur).HasMaxLength(80);
        builder.Property(f => f.CodeMoteur).HasMaxLength(60);
        builder.Property(f => f.Carburant).HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.Sources).HasMaxLength(1000);
        builder.Property(f => f.VerifieePar).HasMaxLength(100);
        builder.HasIndex(f => new { f.Marque, f.Modele });
        builder.ComplexProperty(f => f.Valeurs, Valeurs);
    }

    public void Configure(EntityTypeBuilder<VidangePassage> builder)
    {
        builder.ToTable("Vidanges");
        builder.HasKey(v => v.PassageId);
        builder.HasOne<Passage>().WithOne().HasForeignKey<VidangePassage>(v => v.PassageId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<FicheMoteur>().WithMany().HasForeignKey(v => v.FicheMoteurId).OnDelete(DeleteBehavior.SetNull);
        builder.Property(v => v.Moteur).HasMaxLength(240);
        builder.Property(v => v.Carburant).HasConversion<string>().HasMaxLength(20);
        builder.Property(v => v.LitresVerses).HasPrecision(4, 2);
        builder.Property(v => v.HuileUtilisee).HasMaxLength(120);
        builder.Property(v => v.FiltresPoses).HasMaxLength(300);
        builder.Property(v => v.Par).HasMaxLength(100);
        builder.ComplexProperty(v => v.Valeurs, Valeurs);
    }

    public void Configure(EntityTypeBuilder<Vehicule> builder) =>
        builder.HasOne<FicheMoteur>().WithMany().HasForeignKey(v => v.FicheMoteurId).OnDelete(DeleteBehavior.SetNull);

    private static void Valeurs(ComplexPropertyBuilder<ValeursVidange> v)
    {
        foreach (var nom in new[] { nameof(ValeursVidange.Viscosite), nameof(ValeursVidange.FiltreHuile), nameof(ValeursVidange.FiltreAir),
                     nameof(ValeursVidange.FiltreHabitacle), nameof(ValeursVidange.FiltreCarburant) })
            v.Property(nom).HasMaxLength(ValeursVidange.CourtMaximum);
        foreach (var nom in new[] { nameof(ValeursVidange.Norme), nameof(ValeursVidange.OutilFiltre), nameof(ValeursVidange.OutilBouchon), nameof(ValeursVidange.JointBouchon) })
            v.Property(nom).HasMaxLength(120);
        v.Property(x => x.NoteLitres).HasMaxLength(ValeursVidange.TexteMaximum);
        v.Property(x => x.AutresOutils).HasMaxLength(ValeursVidange.TexteMaximum);
        v.Property(x => x.Attention).HasMaxLength(500);
        v.Property(x => x.TypeFiltre).HasConversion<string>().HasMaxLength(20);
        v.Property(x => x.Litres).HasPrecision(4, 2);
        v.Property(x => x.CoupleFiltre).HasPrecision(5, 1);
        v.Property(x => x.CoupleBouchon).HasPrecision(5, 1);
    }
}
