using AounAuto.Infrastructure;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// La chaîne de connexion vient des user-secrets en développement, d'une variable d'environnement en production.
var connexion = builder.Configuration.GetConnectionString("AounAuto")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:AounAuto manquante. En développement : dotnet user-secrets set \"ConnectionStrings:AounAuto\" \"...\" -p src/AounAuto.Api");
builder.Services.AddInfrastructure(connexion);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Crée ou met à jour la base au démarrage, pour qu'une base vide fonctionne tout de suite.
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AounAutoDbContext>().Database.MigrateAsync();
}

// Point de santé : utilisé par Docker et par la surveillance du serveur.
app.MapGet("/sante", () => new { statut = "ok" });

app.Run();

// Exposé pour les tests d'intégration (WebApplicationFactory<Program>).
public partial class Program;
