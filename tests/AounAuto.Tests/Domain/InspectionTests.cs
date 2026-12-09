using AounAuto.Domain.Atelier;

namespace AounAuto.Tests.Domain;

public class InspectionTests
{
    [Theory]
    [InlineData(EtapePassage.Recue, true)]
    [InlineData(EtapePassage.EnCours, true)]
    [InlineData(EtapePassage.Prete, false)]
    [InlineData(EtapePassage.Payee, false)]
    public void Modifiable_tant_que_la_voiture_n_est_pas_prete(EtapePassage etape, bool attendu) =>
        Assert.Equal(attendu, Inspection.Modifiable(etape));
}
