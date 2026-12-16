using AounAuto.Domain.EspaceClient;
using AounAuto.Domain.Messagerie;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class AppareilClientConfiguration : IEntityTypeConfiguration<AppareilClient>
{
    public void Configure(EntityTypeBuilder<AppareilClient> builder)
    {
        builder.ToTable("AppareilsClients");
        builder.Property(a => a.Identifiant).HasMaxLength(AppareilClient.IdentifiantMax);
        builder.Property(a => a.Plateforme).HasMaxLength(20);
        builder.Property(a => a.Navigateur).HasMaxLength(30);
        builder.Property(a => a.Modele).HasMaxLength(60);
        builder.Property(a => a.UserAgent).HasMaxLength(AppareilClient.UserAgentMax);
        builder.HasIndex(a => new { a.ClientId, a.Identifiant }).IsUnique();
        builder.HasOne<Client>().WithMany().HasForeignKey(a => a.ClientId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AbonnementPushConfiguration : IEntityTypeConfiguration<AbonnementPush>
{
    public void Configure(EntityTypeBuilder<AbonnementPush> builder)
    {
        builder.ToTable("AbonnementsPush");
        builder.Property(a => a.Endpoint).HasMaxLength(AbonnementPush.EndpointMax);
        builder.Property(a => a.P256dh).HasMaxLength(200);
        builder.Property(a => a.Auth).HasMaxLength(100);
        builder.Property(a => a.IdentifiantAppareil).HasMaxLength(AppareilClient.IdentifiantMax);
        builder.HasIndex(a => a.Endpoint).IsUnique();
        builder.HasIndex(a => a.ClientId);
        builder.HasOne<Client>().WithMany().HasForeignKey(a => a.ClientId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CarteWalletConfiguration : IEntityTypeConfiguration<CarteWallet>
{
    public void Configure(EntityTypeBuilder<CarteWallet> builder)
    {
        builder.ToTable("CartesWallet");
        builder.HasKey(c => new { c.ClientId, c.Fournisseur });
        builder.Property(c => c.Fournisseur).HasMaxLength(20);
        builder.Property(c => c.ObjetId).HasMaxLength(200);
        builder.HasOne<Client>().WithMany().HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CleServeurConfiguration : IEntityTypeConfiguration<CleServeur>
{
    public void Configure(EntityTypeBuilder<CleServeur> builder)
    {
        builder.ToTable("ClesServeur");
        builder.HasKey(c => c.Nom);
        builder.Property(c => c.Nom).HasMaxLength(50);
        builder.Property(c => c.Valeur).HasMaxLength(2000);
    }
}
