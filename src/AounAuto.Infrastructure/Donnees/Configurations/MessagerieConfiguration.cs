using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AounAuto.Infrastructure.Donnees.Configurations;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.Property(c => c.Telephone).HasMaxLength(20);
        builder.HasIndex(c => c.Telephone).IsUnique();
        builder.Property(c => c.Nom).HasMaxLength(200);
        // Une séquence PostgreSQL : les clients déjà en base reçoivent aussi un numéro à la migration.
        builder.Property(c => c.NumeroMembre).HasDefaultValueSql("nextval('\"NumerosMembre\"')").ValueGeneratedOnAdd();
        builder.HasIndex(c => c.NumeroMembre).IsUnique();
    }
}

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.HasIndex(c => c.ClientId).IsUnique();
        builder.Property(c => c.Statut).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.RaisonATraiter).HasMaxLength(500);
    }
}

internal sealed class MessageWhatsAppConfiguration : IEntityTypeConfiguration<MessageWhatsApp>
{
    public void Configure(EntityTypeBuilder<MessageWhatsApp> builder)
    {
        builder.ToTable("Messages");
        builder.Property(m => m.Sens).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Auteur).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.IdMeta).HasMaxLength(200);
        builder.Property(m => m.EchecLivraison).HasMaxLength(MessageWhatsApp.LongueurEchecMax);
        builder.HasIndex(m => m.IdMeta).IsUnique();
        builder.HasIndex(m => new { m.ConversationId, m.Le });
        builder.HasOne<Conversation>().WithMany().HasForeignKey(m => m.ConversationId);
    }
}

internal sealed class JournalAgentConfiguration : IEntityTypeConfiguration<JournalAgent>
{
    public void Configure(EntityTypeBuilder<JournalAgent> builder)
    {
        builder.ToTable("AgentLogs");
        builder.Property(j => j.Outil).HasMaxLength(100);
        builder.HasIndex(j => j.ConversationId);
    }
}

internal sealed class FonctionActivableConfiguration : IEntityTypeConfiguration<FonctionActivable>
{
    public void Configure(EntityTypeBuilder<FonctionActivable> builder)
    {
        builder.ToTable("FeatureFlags");
        builder.HasKey(f => f.Cle);
        builder.Property(f => f.Cle).HasMaxLength(100);
        builder.HasData(
            new FonctionActivable { Cle = FonctionActivable.AgentWhatsApp, Active = true },
            // 28/12/2026 : le garage garde le lavage, le detailing et la vidange. L'admin rallume la mécanique sur « Modules du garage ».
            new FonctionActivable { Cle = ModulesGarage.PrefixeCle + ModulesGarage.Mecanique, Active = false });
    }
}
