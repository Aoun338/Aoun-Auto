namespace AounAuto.Domain.Commun;

/// <summary>Comparaison de textes sans accents ni majuscules.</summary>
public static class TexteSimple
{
    /// <summary>
    /// Minuscules sans accents français. Table fixe : fonctionne aussi sur les images Docker sans cultures.
    /// Chaque caractère en donne un seul : les positions restent celles du texte d'origine.
    /// </summary>
    public static string Simplifier(string texte) => new(texte.ToLowerInvariant().Select(c => c switch
    {
        'à' or 'â' or 'ä' => 'a',
        'é' or 'è' or 'ê' or 'ë' => 'e',
        'î' or 'ï' => 'i',
        'ô' or 'ö' => 'o',
        'ù' or 'û' or 'ü' => 'u',
        'ç' => 'c',
        '’' => '\'',
        _ => c,
    }).ToArray());
}
