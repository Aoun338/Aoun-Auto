using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace AounAuto.Tests.Infrastructure;

/// <summary>
/// Démarre un PostgreSQL jetable (Docker) et applique les migrations.
/// Partagé par toutes les classes de tests de la collection « Base ».
/// </summary>
public sealed class BaseDeTestFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _conteneur = new PostgreSqlBuilder("postgres:17")
        .Build();

    public string ConnectionString => _conteneur.GetConnectionString();

    public DbContextOptions<AounAutoDbContext> Options =>
        new DbContextOptionsBuilder<AounAutoDbContext>().UseNpgsql(ConnectionString).Options;

    public AounAutoDbContext CreerContexte() => new(Options);

    public async Task InitializeAsync()
    {
        await _conteneur.StartAsync();
        await using var db = CreerContexte();
        await db.Database.MigrateAsync();
        // Les tests d'un seul sujet vont droit à « prête ». Les règles de l'atelier (actives chez le garage) ont leurs propres tests.
        await db.Reglages.ExecuteUpdateAsync(r => r.SetProperty(x => x.EtapesObligatoires, false).SetProperty(x => x.ControleQualiteObligatoire, false));
    }

    public Task DisposeAsync() => _conteneur.DisposeAsync().AsTask();
}

[CollectionDefinition("Base")]
public sealed class CollectionBase : ICollectionFixture<BaseDeTestFixture>;
