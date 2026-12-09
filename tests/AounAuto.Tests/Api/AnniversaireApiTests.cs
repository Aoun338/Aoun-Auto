using System.Net.Http.Json;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Infrastructure.Offres;
using AounAuto.Infrastructure.WhatsApp;
using AounAuto.Tests.Agent;
using AounAuto.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using static AounAuto.Tests.Api.AvantagesAtelierApiTests;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class AnniversaireApiTests(BaseDeTestFixture baseDeTest)
{
    private static Offre Anniversaire() => new()
    {
        Nom = "Lavage d'anniversaire test", Etat = EtatOffre.Active, Declencheur = TypeDeclencheur.Anniversaire,
        Cadeau = TypeCadeau.PassageOffert, PosteCadeau = AounAuto.Domain.Garage.TypePoste.Lavage,
    };

    private readonly EnvoiFactice _envoi = new();

    /// <summary>Horloge à 09:00 heure de Tunis le jour donné.</summary>
    private (ApiFactory, FakeTimeProvider) Factory(DateOnly jour)
    {
        var horloge = new FakeTimeProvider(new DateTimeOffset(jour.ToDateTime(new TimeOnly(8, 0)), TimeSpan.Zero));
        return (new ApiFactory(baseDeTest, horloge) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) }, horloge);
    }

    private async Task<Client> ClientNeLe(DateOnly naissance, bool accepte)
    {
        var client = new Client
        {
            Telephone = ApiFactory.NumeroAuHasard(), Nom = "Rim", CreeLe = DateTimeOffset.UtcNow, DateNaissance = naissance, AccepteOffres = accepte,
        };
        await using var db = baseDeTest.CreerContexte();
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return client;
    }

    private static async Task Executer(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ServiceAnniversaires>().ExecuterAsync(CancellationToken.None);
    }

    private async Task<List<Bon>> Bons(Guid clientId)
    {
        await using var db = baseDeTest.CreerContexte();
        return await db.Bons.Where(b => b.ClientId == clientId).ToListAsync();
    }

    [Fact]
    public async Task Premier_du_mois_cree_les_bons()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Anniversaire());
        var (factory, _) = Factory(new DateOnly(2027, 3, 1));
        using var _f = factory;
        var client = await ClientNeLe(new DateOnly(1990, 3, 20), accepte: false);

        await Executer(factory);

        var bon = Assert.Single(await Bons(client.Id));
        Assert.Equal(2027, bon.AnneeAnniversaire);
        Assert.Equal(new DateTimeOffset(2027, 3, 31, 23, 0, 0, TimeSpan.Zero), bon.ExpireLe); // 1er avril minuit à Tunis
    }

    [Fact]
    public async Task Jour_anniversaire_message_si_accepte()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Anniversaire());
        var (factory, _) = Factory(new DateOnly(2027, 4, 12));
        using var _f = factory;
        var client = await ClientNeLe(new DateOnly(1985, 4, 12), accepte: true);

        await Executer(factory);

        var (telephone, modele, parametres) = Assert.Single(_envoi.Modeles, m => m.Telephone == client.Telephone);
        Assert.Equal("anniversaire", modele);
        Assert.Equal("Rim", parametres[0]);
        Assert.Single(await Bons(client.Id));
    }

    [Fact]
    public async Task Pas_de_message_sans_accord()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Anniversaire());
        var (factory, _) = Factory(new DateOnly(2027, 5, 8));
        using var _f = factory;
        var client = await ClientNeLe(new DateOnly(1985, 5, 8), accepte: false);

        await Executer(factory);

        Assert.DoesNotContain(_envoi.Modeles, m => m.Telephone == client.Telephone);
        Assert.Single(await Bons(client.Id)); // le bon est quand même dans l'appli
    }

    [Fact]
    public async Task Pas_deux_fois_la_meme_annee()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Anniversaire());
        var (factory, _) = Factory(new DateOnly(2027, 6, 3));
        using var _f = factory;
        var client = await ClientNeLe(new DateOnly(1985, 6, 3), accepte: true);

        await Executer(factory);
        await Executer(factory);

        Assert.Single(_envoi.Modeles, m => m.Telephone == client.Telephone);
        Assert.Single(await Bons(client.Id));
    }

    [Fact]
    public async Task Offre_en_brouillon_rien()
    {
        var brouillon = Anniversaire();
        brouillon.Etat = EtatOffre.Brouillon;
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, brouillon);
        var (factory, _) = Factory(new DateOnly(2027, 7, 9));
        using var _f = factory;
        var client = await ClientNeLe(new DateOnly(1985, 7, 9), accepte: true);

        await Executer(factory);

        Assert.Empty(await Bons(client.Id));
        Assert.DoesNotContain(_envoi.Modeles, m => m.Telephone == client.Telephone);
    }

    [Fact]
    public async Task Saisie_pendant_le_mois_cree_le_bon()
    {
        await using var offres = await OffresIsolees.CreerAsync(baseDeTest, Anniversaire());
        // Horloge réelle : le jeton est vérifié avec l'heure du système.
        using var factory = new ApiFactory(baseDeTest) { Remplacements = s => s.AddSingleton<IEnvoiWhatsApp>(_envoi) };
        var telephone = ApiFactory.NumeroAuHasard();
        var client = await factory.ClientConnecteAsync(telephone);
        var mois = AounAuto.Domain.RendezVous.HeureTunisie.Jour(DateTimeOffset.UtcNow).Month;

        (await client.PutAsJsonAsync("/api/client/profil", new { dateNaissance = $"1999-{mois:00}-02", accepteOffres = false }))
            .EnsureSuccessStatusCode();

        await using var db = baseDeTest.CreerContexte();
        var id = await db.Clients.Where(c => c.Telephone == telephone).Select(c => c.Id).SingleAsync();
        Assert.Single(await Bons(id));
    }
}
