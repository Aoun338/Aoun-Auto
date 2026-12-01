using AounAuto.Infrastructure.Agent;

namespace AounAuto.Tests.Agent;

public class LectureDebutTests
{
    private static readonly DateOnly Aujourdhui = new(2026, 12, 30);

    [Theory]
    [InlineData("2026-12-31T09:00", "2026-12-31 09:00")]
    [InlineData("2026-12-31 09:00", "2026-12-31 09:00")]
    [InlineData("2026-12-31T09:00:00", "2026-12-31 09:00")]
    // Vu en vrai avec Ollama : le modèle recopie le texte affiché au client.
    [InlineData("jeudi 31/12 a 09:00", "2026-12-31 09:00")]
    [InlineData("jeudi 31/12 à 09:00", "2026-12-31 09:00")]
    [InlineData("jeudi 31/12 09:00", "2026-12-31 09:00")]
    [InlineData("jeudi 31/12 2026 09:00", "2026-12-31 09:00")]
    [InlineData("31/12/2026 à 09:00", "2026-12-31 09:00")]
    [InlineData("31/12/2024 à 09:00", "2024-12-31 09:00")] // année explicite gardée : le créneau passé sera refusé
    [InlineData("samedi 02/01 à 08:30", "2027-01-02 08:30")] // sans année : la prochaine date
    public void Formats_lus(string texte, string attendu) =>
        Assert.Equal(attendu, OutilsAgent.LireDebut(texte, Aujourdhui)?.ToString("yyyy-MM-dd HH:mm"));

    [Theory]
    [InlineData("demain à 9 h")]
    [InlineData("jeudi 31/02 à 09:00")]
    [InlineData("31/12")]
    [InlineData("jeudi 31/12 à 09:00 ou vendredi 01/01 à 10:00")]
    [InlineData(null)]
    public void Formats_refuses(string? texte) => Assert.Null(OutilsAgent.LireDebut(texte, Aujourdhui));
}
