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
        // La mécanique est éteinte au départ (décision du 28/12/2026) ; les tests couvrent toute l'appli. ModulesGarageApiTests teste les modules éteints.
        await db.FonctionsActivables.Where(f => f.Cle == "module:mecanique").ExecuteDeleteAsync();
    }

    public Task DisposeAsync() => _conteneur.DisposeAsync().AsTask();
}

[CollectionDefinition("Base")]
public sealed class CollectionBase : ICollectionFixture<BaseDeTestFixture>;
