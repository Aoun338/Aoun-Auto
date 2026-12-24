using System.Text.Json.Serialization;
using AounAuto.Api;
using AounAuto.Api.Achats;
using AounAuto.Api.Admin;
using AounAuto.Api.Caisse;
using AounAuto.Api.Catalogue;
using AounAuto.Api.Comptes;
using AounAuto.Api.Equipe;
using AounAuto.Api.EspaceClient;
using AounAuto.Api.Garage;
using AounAuto.Api.Gerant;
using AounAuto.Api.Personnel;
using AounAuto.Api.Planning;
using AounAuto.Api.Relances;
using AounAuto.Api.Travail;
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
builder.Services.AddSingleton<LimiteurNouveauxNumeros>();
builder.Services.AddScoped<EnvoiPromo>();
builder.Services.AddScoped<AnniversairesDuJour>();

// Photos des inspections : un dossier du serveur (volume Docker « photos » en production, voir docker-compose.prod.yml).
var dossierPhotos = builder.Configuration["Photos:Dossier"] is { Length: > 0 } d ? d : Path.Combine(builder.Environment.ContentRootPath, "donnees", "photos");
builder.Services.AddSingleton<AounAuto.Infrastructure.Atelier.IStockagePhotos>(new AounAuto.Infrastructure.Atelier.StockagePhotosDisque(dossierPhotos));
// Factures et justificatifs d'achat : un sous-dossier du même volume, copié par la même sauvegarde quotidienne.
var dossierFactures = builder.Configuration["Factures:Dossier"] is { Length: > 0 } df ? df : Path.Combine(dossierPhotos, "factures");
builder.Services.AddSingleton<AounAuto.Infrastructure.Atelier.IStockageFactures>(new AounAuto.Infrastructure.Atelier.StockageFacturesDisque(dossierFactures));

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
builder.Services.AddScoped<IAuthorizationHandler, AccesModuleHandler>();
builder.Services.AddScoped<AounAuto.Api.Achats.VerificationDroits>();
builder.Services.AddScoped<AounAuto.Api.Achats.AlerteRemboursement>();
builder.Services.AddScoped<AounAuto.Api.Achats.ServiceConsommation>();
var autorisations = builder.Services.AddAuthorizationBuilder()
    // Argent et règles (prix, catalogue, offres, comptes, réglages, corrections de caisse, accès des profils) : l'admin seulement.
    .AddPolicy("Admin", policy => policy.RequireRole(Roles.Admin))
    // Espace client : seulement ses propres données, retrouvées par le numéro du jeton.
    .AddPolicy("Client", policy => policy.RequireRole(Roles.Client).AddRequirements(new CompteActifRequirement()));
// Journée du garage : un module par politique ; l'admin règle quels profils y ont accès (page « Accès des profils »).
foreach (var module in Modules.Tous)
    autorisations.AddPolicy(AccesModuleHandler.Politique(module.Cle),
        policy => policy.RequireAuthenticatedUser().AddRequirements(new CompteActifRequirement(), new AccesModuleRequirement(module.Cle)));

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

// Fichiers de l'appli PWA du gérant (projet AounAuto.Web), y compris _framework et les noms à empreinte
// (ex. js/inspection3d.4jt5j4f4rp.js) vers lesquels l'importmap de index.html renvoie les modules JS.
// MapStaticAssets remplace UseBlazorFrameworkFiles + UseStaticFiles : mélangés, les fichiers _framework répondaient 500.
app.MapStaticAssets();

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
app.MapMatin();
app.MapPlanning();
app.MapRelances();
app.MapWebhookWhatsApp();
app.MapEspaceClient();
app.MapAppareilsClient();
app.MapReservation();
app.MapAvantages();
app.MapOffres();
app.MapTableauDeBord();
app.MapPersonnel();
app.MapPoste();
app.MapQualite();
app.MapTravail();
app.MapAutonomie();
app.MapDroits();
app.MapAchats();
app.MapStock();
app.MapRemboursements();
app.MapConsommation();
app.MapTableauAchats();

// Une route /api inconnue reste un 404 ; toute autre adresse ouvre l'appli (routage côté navigateur).
app.Map("/api/{**reste}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

if (hangfireActif)
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<RelanceRendezVous>(
        "relance-rendez-vous", r => r.ExecuterAsync(CancellationToken.None), Cron.Minutely());
if (hangfireActif)
    // 7 h UTC = 8 h à Tunis (UTC+1 toute l'année).
    app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<AnniversairesDuJour>(
        "anniversaires", a => a.ExecuterAsync(CancellationToken.None), Cron.Daily(7));
if (hangfireActif)
{
    var taches = app.Services.GetRequiredService<IRecurringJobManager>();
    taches.AddOrUpdate<RepartitionDuPlanning>("planning-atelier", p => p.ExecuterAsync(CancellationToken.None), Cron.Minutely());
    // 8 h UTC = 9 h à Tunis : le garage est ouvert et peut répondre au client.
    taches.AddOrUpdate<PapiersDuJour>("papiers-voiture", r => r.ExecuterAsync(CancellationToken.None), Cron.Daily(8));
    taches.AddOrUpdate<RelancesDuJour>("relances-entretien", r => r.ExecuterAsync(CancellationToken.None), Cron.Daily(8));
}

app.Run();

// Exposé pour les tests d'intégration (WebApplicationFactory<Program>).
public partial class Program;
