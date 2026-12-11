using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Tests.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace AounAuto.Tests.Api;

[Collection("Base")]
public class MatinApiTests(BaseDeTestFixture baseDeTest)
{
    // Un mercredi (jour ouvert) passé : les jetons émis à cette date restent valables, et les données des autres tests sont d'autres jours.
    private static readonly DateOnly Jour = new(2025, 1, 8);
    private static DateTimeOffset A(int heure, int minute = 0) => HeureTunisie.Le(Jour, new TimeOnly(heure, minute)).ToUniversalTime();

    private static Client NouveauClient(string nom) =>
        new() { Telephone = $"+2169{Random.Shared.Next(1000000, 9999999)}", Nom = nom, CreeLe = DateTimeOffset.UtcNow };

    [Fact]
    public async Task Page_du_matin_rassemble_la_journee_et_les_decisions()
    {
        var horloge = new FakeTimeProvider(A(11)); // 11 h à Tunis
        Guid passageId, rdvAttenduId, rdvDejaArriveId, demandeId;
        await using (var db = baseDeTest.CreerContexte())
        {
            // Voiture reçue à 9 h, devait être finie à 10 h 30, toujours sur le poste : en retard.
            var sami = NouveauClient("Sami");
            var golf = new Vehicule { Client = sami, Immatriculation = "214 TU 5521", Modele = "Golf 8" };
            var passage = new Passage
            {
                Client = sami, Vehicule = golf, Travaux = "Lavage complet", Etape = EtapePassage.EnCours, Poste = TypePoste.Lavage,
                RecueLe = A(9), FinPrevueLe = A(10, 30),
            };
            db.Passages.Add(passage);
            // Son rendez-vous validé de 9 h : la voiture est déjà là, il ne compte pas deux fois.
            var rdvDejaArrive = new DemandeRdv
            {
                Client = sami, ServiceId = 2, Debut = A(9), Fin = A(10), Statut = StatutRdv.Valide, CreeLe = A(8), VehiculeId = golf.Id,
            };
            db.RendezVous.Add(rdvDejaArrive);

            // Rendez-vous validé de 14 h, voiture pas encore arrivée.
            var ines = NouveauClient("Ines");
            var rdvAttendu = new DemandeRdv
            {
                Client = ines, ServiceId = 2, Debut = A(14), Fin = A(15), Statut = StatutRdv.Valide, CreeLe = A(8),
                VehiculeDescription = "Kia Picanto",
            };
            db.RendezVous.Add(rdvAttendu);

            // Demande d'aujourd'hui 16 h sans réponse : décision la plus urgente.
            var mehdi = NouveauClient("Mehdi");
            var demande = new DemandeRdv
            {
                Client = mehdi, ServiceId = 2, Debut = A(16), Fin = A(17), CreeLe = A(10, 50), VehiculeDescription = "Peugeot 208",
            };
            db.RendezVous.Add(demande);
            await db.SaveChangesAsync();
            (passageId, rdvAttenduId, rdvDejaArriveId, demandeId) = (passage.Id, rdvAttendu.Id, rdvDejaArrive.Id, demande.Id);
        }

        using var factory = new ApiFactory(baseDeTest, horloge);
        var client = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var matin = await client.GetFromJsonAsync<JsonElement>("/api/gerant/matin");

        Assert.Equal("Mercredi 8 janvier", matin.GetProperty("date").GetString());

        var voitures = matin.GetProperty("voitures").EnumerateArray().ToList();
        var enRetard = voitures.Single(v => v.GetProperty("passageId").ValueKind != JsonValueKind.Null && v.GetProperty("passageId").GetGuid() == passageId);
        Assert.Equal("Sur le poste", enRetard.GetProperty("etape").GetString());
        Assert.True(enRetard.GetProperty("enRetard").GetBoolean());
        Assert.Equal("09:00", enRetard.GetProperty("heure").GetString());

        var rdvIds = voitures.Where(v => v.GetProperty("rdvId").ValueKind != JsonValueKind.Null).Select(v => v.GetProperty("rdvId").GetGuid()).ToList();
        Assert.Contains(rdvAttenduId, rdvIds);
        Assert.DoesNotContain(rdvDejaArriveId, rdvIds);
        var attendue = voitures.Single(v => v.GetProperty("rdvId").ValueKind != JsonValueKind.Null && v.GetProperty("rdvId").GetGuid() == rdvAttenduId);
        Assert.Equal("Attendue", attendue.GetProperty("etape").GetString());
        Assert.Equal("Kia Picanto", attendue.GetProperty("voiture").GetString());

        Assert.Contains(matin.GetProperty("demandes").EnumerateArray(), d => d.GetProperty("id").GetGuid() == demandeId);

        var decisions = matin.GetProperty("decisions").EnumerateArray().ToList();
        Assert.InRange(decisions.Count, 1, 2);
        Assert.Equal("RdvAujourdhui", decisions[0].GetProperty("sorte").GetString());
        Assert.Equal(demandeId, decisions[0].GetProperty("rdvId").GetGuid());
        Assert.StartsWith("Mehdi · Peugeot 208 attend votre réponse", decisions[0].GetProperty("texte").GetString());
        Assert.Equal("VoitureEnRetard", decisions[1].GetProperty("sorte").GetString());
    }

    [Fact]
    public async Task Comptoir_n_a_pas_acces()
    {
        using var factory = new ApiFactory(baseDeTest);
        var admin = await factory.ClientConnecteAsync(ApiFactory.TelephoneGerant);
        var telephone = ApiFactory.NumeroAuHasard();
        await ApiFactory.CreerComptoirAsync(admin, telephone);
        var comptoir = await factory.ClientConnecteAsync(telephone);

        Assert.Equal(HttpStatusCode.Forbidden, (await comptoir.GetAsync("/api/gerant/matin")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/gerant/matin")).StatusCode);
    }
}
