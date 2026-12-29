using AounAuto.Infrastructure.Agent;

namespace AounAuto.Tests.Agent;

/// <summary>Ce que le modèle a le droit d'écrire lui-même : ni chiffre, ni prix, ni horaire, ni engagement.</summary>
public class FiltreTexteLibreTests
{
    private static readonly string[] Noms =
        ["Lavage simple extérieur", "Lavage complet (intérieur + extérieur)", "Polissage 1 étape (brillance)", "Supplément SUV / 4x4"];

    [Theory]
    // Prix et durées qui passaient l'ancien filtre (trouvés à la relecture).
    [InlineData("Lavage simple extérieur\n15 DT")]
    [InlineData("Le lavage simple coûte 15 DT")]
    [InlineData("Le *lavage simple* extérieur : 15")]
    [InlineData("غسيل السيارة البسيط: 15 دينار")]
    [InlineData("غسيل السيارة: ١٥")]
    [InlineData("Polissage complet : 1 500 DT")]
    [InlineData("entre 15 et 20 DT")]
    [InlineData("Le lavage est à quinze dinars")]
    [InlineData("Le lavage coûte vingt")]
    [InlineData("15€")]
    [InlineData("Il dure 2 heures")]
    [InlineData("Le lavage est gratuit aujourd'hui")]
    [InlineData("Nous avons une promotion sur le polissage")]
    [InlineData("Oui, nous sommes ouverts le dimanche")]
    // Confirmations inventées (trouvées à la relecture).
    [InlineData("Rendez-vous confirmé pour demain !")]
    [InlineData("RDV confirmé ✅")]
    [InlineData("J'ai réservé votre créneau")]
    [InlineData("Je vous confirme votre rendez-vous")]
    [InlineData("Votre rendez-vous est enregistré")]
    [InlineData("Votre RDV est bien pris")]
    [InlineData("C'est noté, nous vous attendons demain")]
    [InlineData("On vous attend !")]
    [InlineData("C'est bon, à demain !")]
    [InlineData("rdv tconfirma")]
    // Derja en lettres latines : seuls les mots courants de la liste passent, jamais un prix, une heure ou une durée.
    [InlineData("el lavage b 20dt")]
    [InlineData("b9adech ? 3andek b 20")]
    [InlineData("ejja m3a 9h")]
    [InlineData("ta5ou 5min barka")]
    [InlineData("met7ell men 8 lel 18")]
    [InlineData("موعدك محجوز")]
    [InlineData("تمّ تأكيد الموعد")]
    public void Texte_bloque(string texte) => Assert.NotNull(FiltreTexteLibre.PremierProbleme(texte, Noms));

    [Theory]
    [InlineData("Bonjour ! Comment puis-je vous aider ?")]
    [InlineData("Quel lavage souhaitez-vous : Lavage simple extérieur ou Lavage complet (intérieur + extérieur) ?")]
    [InlineData("Voulez-vous un lavage complet ou un Polissage 1 étape ?")]
    [InlineData("Quel jour vous convient pour le rendez-vous ?")]
    [InlineData("Avec plaisir, bonne journée !")]
    [InlineData("Je n'ai pas cette information, voulez-vous que je transmette au gérant ?")]
    [InlineData("Marhbe bik ! Chnowa t7eb ta3mel lel karhba ?")]
    [InlineData("3aslema, kifech najmou n3awnouk ?")]
    [InlineData("مرحبا، كيف يمكنني مساعدتك؟")]
    public void Texte_accepte(string texte) => Assert.Null(FiltreTexteLibre.PremierProbleme(texte, Noms));
}
