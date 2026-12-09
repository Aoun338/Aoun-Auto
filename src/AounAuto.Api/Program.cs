using System.Text.Json.Serialization;
using AounAuto.Api;
using AounAuto.Api.Caisse;
using AounAuto.Api.Catalogue;
using AounAuto.Api.Comptes;
using AounAuto.Api.Garage;
using AounAuto.Api.Gerant;
using AounAuto.Api.WhatsApp;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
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

// Photos des inspections : un dossier du serveur (volume Docker « photos » en production, voir docker-compose.prod.yml).
var dossierPhotos = builder.Configuration["Photos:Dossier"] is { Length: > 0 } d ? d : Path.Combine(builder.Environment.ContentRootPath, "donnees", "photos");
builder.Services.AddSingleton<AounAuto.Infrastructure.Atelier.IStockagePhotos>(new AounAuto.Infrastructure.Atelier.StockagePhotosDisque(dossierPhotos));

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
builder.Services.AddScoped<IAuthorizationHandler, CompteActifHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Gerant", policy => policy.RequireRole(Roles.Gerant))
    // Atelier et caisse : l'admin (rôle gérant) et le comptoir (rôle employé), tant que le compte est actif.
    .AddPolicy("Atelier", policy => policy.RequireRole(Roles.Gerant, Roles.Employe).AddRequirements(new CompteActifRequirement()));

var app = builder.Build();

// Crée ou met à jour la base au démarrage. Activé par défaut en développement ; en production,
// Base__MigrerAuDemarrage=true (une seule instance de l'API : pas de migrations lancées en parallèle).
if (app.Configuration.GetValue("Base:MigrerAuDemarrage", app.Environment.IsDevelopment()))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AounAutoDbContext>().Database.MigrateAsync();
}

// Derrière Caddy : l'adresse du client et le HTTPS d'origine viennent des en-têtes X-Forwarded-*.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    KnownIPNetworks = { System.Net.IPNetwork.Parse("172.16.0.0/12") }, // réseaux Docker
});

if (app.Environment.IsDevelopment())
{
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
app.MapTarifs();
app.MapGarage();
app.MapGerant();
app.MapConversations();
app.MapAtelier();
app.MapInspection();
app.MapComptes();
app.MapCaisse();
app.MapCorrections();
app.MapRendezVous();
app.MapWebhookWhatsApp();

// Une route /api inconnue reste un 404 ; toute autre adresse ouvre l'appli (routage côté navigateur).
app.Map("/api/{**reste}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

if (hangfireActif)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<RelanceRendezVous>(
        "relance-rendez-vous", r => r.ExecuterAsync(CancellationToken.None), Cron.Minutely());

app.Run();

// Exposé pour les tests d'intégration (WebApplicationFactory<Program>).
public partial class Program;
