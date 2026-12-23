using System.Globalization;
using MudBlazor;

namespace AounAuto.UI.Services;

/// <summary>
/// Nombre décimal tapé avec une virgule ou un point, quel que soit le clavier du téléphone.
/// Sans lui, « 1.5 » est refusé en français et la valeur est perdue.
/// </summary>
public sealed class NombreVirguleOuPoint : IReversibleConverter<decimal?, string?>, ICultureAwareConverter
{
    private readonly DefaultConverter<decimal?> _base = new();

    public Func<CultureInfo> Culture { get => _base.Culture; set => _base.Culture = value; }

    public Func<string?> Format { get => _base.Format; set => _base.Format = value; }

    public string? Convert(decimal? valeur) => _base.Convert(valeur);

    public decimal? ConvertBack(string? texte)
    {
        var separateur = Culture().NumberFormat.NumberDecimalSeparator;
        return _base.ConvertBack(texte?.Replace(',', '.').Replace(".", separateur));
    }
}
