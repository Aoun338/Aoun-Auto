using System.Text.Json.Serialization;
using AounAuto.Api.Catalogue;
using AounAuto.Api.Garage;
using AounAuto.Infrastructure;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// La chaîne de connexion vient des user-secrets en développement, d'une variable d'environnement en production.
var connexion = builder.Configuration.GetConnectionString("AounAuto")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:AounAuto manquante. En développement : dotnet user-secrets set \"ConnectionStrings:AounAuto\" \"...\" -p src/AounAuto.Api");
builder.Services.AddInfrastructure(connexion);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Crée ou met à jour la base au démarrage, pour qu'une base vide fonctionne tout de suite.
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AounAutoDbContext>().Database.MigrateAsync();

    // Documentation de l'API : /openapi/v1.json et la page /scalar.
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Point de santé : utilisé par Docker et par la surveillance du serveur.
app.MapGet("/sante", () => new { statut = "ok" });
app.MapCatalogue();
app.MapGarage();

app.Run();

// Exposé pour les tests d'intégration (WebApplicationFactory<Program>).
public partial class Program;
