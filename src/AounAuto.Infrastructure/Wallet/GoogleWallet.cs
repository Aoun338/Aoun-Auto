using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using AounAuto.Domain.EspaceClient;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AounAuto.Infrastructure.Wallet;

/// <summary>
/// Réglages Google Wallet (section « GoogleWallet »). Tout est gratuit chez Google : un compte émetteur
/// (Google Pay &amp; Wallet Console) et un compte de service Google Cloud dont on télécharge la clé JSON.
/// Sans IdEmetteur ni clé, le bouton « Ajouter à Google Wallet » n'apparaît pas.
/// </summary>
public sealed class OptionsGoogleWallet
{
    public string? IdEmetteur { get; set; }

    /// <summary>Chemin du fichier JSON de la clé du compte de service (ou son contenu dans CompteServiceJson).</summary>
    public string? FichierCompteService { get; set; }
    public string? CompteServiceJson { get; set; }

    /// <summary>Adresse publique de l'appli client (https://…), pour le logo de la carte et l'origine du bouton.</summary>
    public string? Origine { get; set; }

    public string CheminLogo { get; set; } = "/api/garage/icone";
}

public sealed record CompteServiceGoogle(string Email, string ClePriveePem);

/// <summary>Carte fidélité au format Google Wallet (classe commune + une carte par client).</summary>
public sealed class GoogleWallet(IOptions<OptionsGoogleWallet> options, HttpClient http, IMemoryCache cache, TimeProvider horloge,
    ILogger<GoogleWallet> journal)
{
    public const string AdresseEnregistrement = "https://pay.google.com/gp/v/save/";
    private const string Api = "https://walletobjects.googleapis.com/walletobjects/v1";
    private const string CouleurFond = "#141518";

    private readonly OptionsGoogleWallet _options = options.Value;
    private CompteServiceGoogle? _compte;

    public bool Configure => !string.IsNullOrWhiteSpace(_options.IdEmetteur) && Compte() is not null
        && Uri.TryCreate(_options.Origine, UriKind.Absolute, out var o) && o.Scheme == Uri.UriSchemeHttps;

    public string IdClasse => $"{_options.IdEmetteur}.carte-fidelite";
    public string IdObjet(Guid clientId) => $"{_options.IdEmetteur}.client-{clientId:N}";

    /// <summary>Lien « Ajouter à Google Wallet » : un jeton signé qui contient la classe et la carte du client.</summary>
    public string LienEnregistrement(Client client, string nomGarage, CarteDto? carte)
    {
        var compte = Compte() ?? throw new InvalidOperationException("Google Wallet n'est pas configuré.");
        var charge = new JsonObject
        {
            ["iss"] = compte.Email,
            ["aud"] = "google",
            ["typ"] = "savetowallet",
            ["iat"] = horloge.GetUtcNow().ToUnixTimeSeconds(),
            ["origins"] = new JsonArray(_options.Origine!.TrimEnd('/')),
            ["payload"] = new JsonObject
            {
                ["loyaltyClasses"] = new JsonArray(Classe(nomGarage)),
                ["loyaltyObjects"] = new JsonArray(Objet(client, nomGarage, carte)),
            },
        };
        return AdresseEnregistrement + SignerRs256(charge, compte);
    }

    /// <summary>Met à jour les tampons d'une carte déjà ajoutée (après un paiement ou une annulation).</summary>
    public async Task<bool> MettreAJourAsync(Client client, string nomGarage, CarteDto? carte, CancellationToken ct)
    {
        var jeton = await JetonAccesAsync(ct);
        using var requete = new HttpRequestMessage(HttpMethod.Patch, $"{Api}/loyaltyObject/{Uri.EscapeDataString(IdObjet(client.Id))}")
        {
            Content = JsonContent.Create(Objet(client, nomGarage, carte)),
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        using var reponse = await http.SendAsync(requete, ct);
        if (reponse.IsSuccessStatusCode)
            return true;
        journal.LogWarning("Carte Google Wallet non mise à jour ({Statut}) : {Corps}", (int)reponse.StatusCode,
            await reponse.Content.ReadAsStringAsync(ct));
        return false;
    }

    public static string NumeroAffiche(int numeroMembre, string nomGarage) => $"{IdentiteGarage.Initiales(nomGarage)} {numeroMembre:000 000}";

    internal JsonObject Classe(string nomGarage) => new()
    {
        ["id"] = IdClasse,
        ["issuerName"] = nomGarage,
        ["programName"] = "Carte fidélité",
        ["programLogo"] = new JsonObject
        {
            ["sourceUri"] = new JsonObject { ["uri"] = _options.Origine!.TrimEnd('/') + _options.CheminLogo },
            ["contentDescription"] = new JsonObject
            {
                ["defaultValue"] = new JsonObject { ["language"] = "fr", ["value"] = nomGarage },
            },
        },
        ["hexBackgroundColor"] = CouleurFond,
        ["reviewStatus"] = "UNDER_REVIEW",
    };

    internal JsonObject Objet(Client client, string nomGarage, CarteDto? carte)
    {
        var numero = NumeroAffiche(client.NumeroMembre, nomGarage);
        var objet = new JsonObject
        {
            ["id"] = IdObjet(client.Id),
            ["classId"] = IdClasse,
            ["state"] = "ACTIVE",
            ["accountId"] = numero,
            ["accountName"] = string.IsNullOrWhiteSpace(client.Nom) ? "Client" : client.Nom,
            ["hexBackgroundColor"] = CouleurFond,
            ["barcode"] = new JsonObject
            {
                ["type"] = "QR_CODE",
                ["value"] = $"AA-{client.NumeroMembre}",
                ["alternateText"] = numero,
            },
        };
        if (carte is { Sur: > 0 })
        {
            objet["loyaltyPoints"] = new JsonObject
            {
                ["label"] = "Lavages",
                ["balance"] = new JsonObject { ["string"] = $"{carte.Tampons} / {carte.Sur}" },
            };
            objet["textModulesData"] = new JsonArray(new JsonObject
            {
                ["id"] = "cadeau",
                ["header"] = carte.Nom,
                ["body"] = carte.Tampons >= carte.Sur
                    ? "Votre prochain lavage est offert."
                    : $"Encore {carte.Sur - carte.Tampons} lavage(s) payé(s) et le {carte.Sur + 1}e est offert.",
            });
        }
        return objet;
    }

    private CompteServiceGoogle? Compte()
    {
        if (_compte is not null)
            return _compte;
        var json = _options.CompteServiceJson;
        if (string.IsNullOrWhiteSpace(json) && !string.IsNullOrWhiteSpace(_options.FichierCompteService) && File.Exists(_options.FichierCompteService))
            json = File.ReadAllText(_options.FichierCompteService);
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var email = document.RootElement.GetProperty("client_email").GetString();
            var cle = document.RootElement.GetProperty("private_key").GetString();
            return _compte = string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(cle) ? null : new CompteServiceGoogle(email, cle);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            journal.LogError("Clé du compte de service Google illisible : {Erreur}", e.Message);
            return null;
        }
    }

    private async Task<string> JetonAccesAsync(CancellationToken ct)
    {
        if (cache.TryGetValue("google-wallet-jeton", out string? enCache) && enCache is not null)
            return enCache;
        var compte = Compte() ?? throw new InvalidOperationException("Google Wallet n'est pas configuré.");
        var maintenant = horloge.GetUtcNow();
        var assertion = SignerRs256(new JsonObject
        {
            ["iss"] = compte.Email,
            ["scope"] = "https://www.googleapis.com/auth/wallet_object.issuer",
            ["aud"] = "https://oauth2.googleapis.com/token",
            ["iat"] = maintenant.ToUnixTimeSeconds(),
            ["exp"] = maintenant.AddMinutes(60).ToUnixTimeSeconds(),
        }, compte);
        using var reponse = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = assertion,
        }), ct);
        reponse.EnsureSuccessStatusCode();
        using var corps = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(ct));
        var jeton = corps.RootElement.GetProperty("access_token").GetString()!;
        cache.Set("google-wallet-jeton", jeton, TimeSpan.FromMinutes(50));
        return jeton;
    }

    private static string SignerRs256(JsonObject charge, CompteServiceGoogle compte)
    {
        static string B64(byte[] o) => Convert.ToBase64String(o).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var entete = B64(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
        var corps = B64(Encoding.UTF8.GetBytes(charge.ToJsonString()));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(compte.ClePriveePem);
        var signature = rsa.SignData(Encoding.ASCII.GetBytes($"{entete}.{corps}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{entete}.{corps}.{B64(signature)}";
    }
}

/// <summary>File des clients dont la carte Wallet doit être remise à jour (tampons changés).</summary>
public sealed class FileMisesAJourWallet
{
    private readonly Channel<Guid> _file = Channel.CreateUnbounded<Guid>();
    public void Signaler(Guid clientId) => _file.Writer.TryWrite(clientId);
    public ChannelReader<Guid> Lecteur => _file.Reader;
}

/// <summary>Met à jour en arrière-plan les cartes Wallet des clients signalés (un échec n'arrête rien).</summary>
public sealed class MiseAJourWallet(FileMisesAJourWallet file, IServiceScopeFactory scopes, ILogger<MiseAJourWallet> journal) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var clientId in file.Lecteur.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await MettreAJourAsync(scope.ServiceProvider, clientId, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                journal.LogWarning("Carte Wallet du client {Client} non mise à jour : {Erreur}", clientId, e.Message);
            }
        }
    }

    public static async Task MettreAJourAsync(IServiceProvider services, Guid clientId, CancellationToken ct)
    {
        var wallet = services.GetRequiredService<GoogleWallet>();
        var db = services.GetRequiredService<AounAutoDbContext>();
        if (!wallet.Configure || !await db.CartesWallet.AnyAsync(c => c.ClientId == clientId && c.Fournisseur == CarteWallet.Google, ct))
            return;
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Id == clientId, ct);
        var carte = (await services.GetRequiredService<ServiceOffres>().CartesAsync(clientId, ct)).FirstOrDefault();
        var nomGarage = await db.Reglages.Select(r => r.Nom).SingleAsync(ct);
        if (await wallet.MettreAJourAsync(client, nomGarage, carte, ct))
            await db.CartesWallet.Where(c => c.ClientId == clientId && c.Fournisseur == CarteWallet.Google)
                .ExecuteUpdateAsync(c => c.SetProperty(x => x.MiseAJourLe, services.GetRequiredService<TimeProvider>().GetUtcNow()), ct);
    }
}
