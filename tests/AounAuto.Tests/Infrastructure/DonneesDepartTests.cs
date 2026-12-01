using System.Globalization;
using AounAuto.Domain.Catalogue;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Tests.Infrastructure;

[Collection("Base")]
public class DonneesDepartTests(BaseDeTestFixture baseDeTest)
{
    [Fact]
    public async Task Onze_services_et_huit_options()
    {
        await using var db = baseDeTest.CreerContexte();

        Assert.Equal(11, await db.Services.CountAsync(s => s.Id <= 11));
        Assert.Equal(8, await db.Options.CountAsync(o => o.Id <= 8));
    }

    [Fact]
    public async Task Prix_garde_trois_decimales()
    {
        int id;
        await using (var db = baseDeTest.CreerContexte())
        {
            var option = OptionService.Creer("Test trois décimales", 0.500m, null, 99);
            db.Options.Add(option);
            await db.SaveChangesAsync();
            id = option.Id;
        }

        await using var relecture = baseDeTest.CreerContexte();
        var relue = await relecture.Options.SingleAsync(o => o.Id == id);

        Assert.Equal(0.500m, relue.PrixFixe);
        Assert.Equal("0.500", relue.PrixFixe!.Value.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Autres_travaux_est_sur_devis()
    {
        await using var db = baseDeTest.CreerContexte();

        var autres = await db.Services.SingleAsync(s => s.Id == 11);

        Assert.Equal("Autres travaux", autres.Nom);
        Assert.Null(autres.PrixTtc);
    }

    [Fact]
    public async Task Accents_conserves()
    {
        await using var db = baseDeTest.CreerContexte();

        var option = await db.Options.SingleAsync(o => o.Id == 1);

        Assert.Equal("Désodorisation", option.Nom);
    }

    [Fact]
    public async Task Reglages_par_defaut()
    {
        await using var db = baseDeTest.CreerContexte();

        var reglages = await db.Reglages.SingleAsync();

        Assert.Equal(new TimeOnly(8, 0), reglages.Ouverture);
        Assert.Equal(new TimeOnly(18, 0), reglages.Fermeture);
        Assert.Contains(DayOfWeek.Sunday, reglages.JoursFermeture);
        Assert.Equal(1, reglages.PostesLavage);
        Assert.Equal(1, reglages.PostesDetailing);
        Assert.Equal(1, reglages.PostesMecanique);
    }
}
