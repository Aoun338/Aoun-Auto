using System.Diagnostics.CodeAnalysis;

namespace AounAuto.Domain.Comptes;

/// <summary>Numéros de mobile tunisiens, stockés au format E.164 : +216 suivi de 8 chiffres.</summary>
public static class NumeroTelephone
{
    public static bool TryNormaliser(string? saisie, [NotNullWhen(true)] out string? e164)
    {
        e164 = null;
        if (string.IsNullOrWhiteSpace(saisie))
            return false;

        var nettoye = new string(saisie.Where(c => c is not (' ' or '.' or '-')).ToArray());
        if (nettoye.StartsWith('+'))
            nettoye = nettoye[1..];
        else if (nettoye.StartsWith("00"))
            nettoye = nettoye[2..];

        if (nettoye.Length == 11 && nettoye.StartsWith("216"))
            nettoye = nettoye[3..];

        if (nettoye.Length != 8 || !nettoye.All(char.IsAsciiDigit))
            return false;

        e164 = "+216" + nettoye;
        return true;
    }
}
