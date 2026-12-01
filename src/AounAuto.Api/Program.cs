using System.Text.Json.Serialization;
using AounAuto.Api.Catalogue;
using AounAuto.Api.Comptes;
using AounAuto.Api.Garage;
using AounAuto.Api.Gerant;
using AounAuto.Api.WhatsApp;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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

// Mode simulation : le code de connexion est renvoyé à l'écran au lieu d'être envoyé (défaut en développement).
var simulation = builder.Configuration.GetValue<bool?>("Connexion:Simulation") ?? builder.Environment.IsDevelopment();
builder.Services.AddSingleton<LimiteurDemandesCode>();

// Tâches programmées (relance des rendez-vous), gardées dans PostgreSQL : elles survivent à un redémarrage.
var hangfireActif = builder.Configuration.GetValue("Hangfire:Actif", true);
if (hangfireActif)
{
    builder.Services.AddHangfire(h => h.UseSimpleAssemblyNameTypeSerializer().UseRecommendedSerializerSettings()
        .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connexion)));
    builder.Services.AddHangfireServer(o => o.WorkerCount = 2);
}

var cleJwt = EmetteurJeton.Cle(builder.Configuration);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            IssuerSigningKey = cleJwt,
            NameClaimType = "name",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Gerant", policy => policy.RequireRole(Roles.Gerant));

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
await InitialisationComptes.InitialiserAsync(app.Services, app.Configuration);

// Fichiers de l'appli PWA du gérant (projet AounAuto.Web).
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

// Point de santé : utilisé par Docker et par la surveillance du serveur.
app.MapGet("/sante", () => new { statut = "ok" });
app.MapAuth(simulation);
app.MapCatalogue();
app.MapGarage();
app.MapGerant();
app.MapConversations();
app.MapAtelier();
app.MapRendezVous();
app.MapWebhookWhatsApp();

// Une route /api inconnue reste un 404 ; toute autre adresse ouvre l'appli (routage côté navigateur).
app.Map("/api/{**reste}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

if (hangfireActif)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<ServiceRendezVous>(
        "relance-rendez-vous", s => s.RelancerAsync(CancellationToken.None), Cron.Minutely());

app.Run();

// Exposé pour les tests d'intégration (WebApplicationFactory<Program>).
public partial class Program;
