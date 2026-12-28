using AounAuto.UI.Services;
using MudBlazor;

namespace AounAuto.UI.MiseEnPage;

/// <summary>
/// Identité « detailing premium » (refonte du 09/12/2026, guidée par UI UX Pro Max 2.15.0) :
/// ardoise nuit + rouge d'action, DM Sans, coins arrondis. Les mêmes valeurs existent en variables CSS (app.css).
/// </summary>
public static class Theme
{
    private static readonly string[] Police = ["DM Sans", "system-ui", "-apple-system", "Segoe UI", "sans-serif"];

    /// <summary>Thème aux couleurs du garage ; sans réglage, les couleurs de départ.</summary>
    public static MudTheme Pour(CouleursGarage? c) => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = c?.BarreClaire ?? "#1E293B",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#334155",
            Tertiary = c?.Action ?? "#DC2626",
            TertiaryContrastText = c?.ActionTexte ?? "#FFFFFF",
            Error = "#B91C1C",
            Success = "#15803D",
            Warning = "#B45309",
            Info = "#1D4ED8",
            AppbarBackground = c?.Barre ?? "#0F172A",
            AppbarText = "#F8FAFC",
            Background = "#F8FAFC",
            Surface = "#FFFFFF",
            TextPrimary = "#0F172A",
            TextSecondary = "#475569",
            ActionDefault = "#475569",
            LinesDefault = "#E2E8F0",
            LinesInputs = "#CBD5E1",
            Divider = "#E2E8F0",
            TableLines = "#E2E8F0",
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "14px" },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Police, FontSize = "1rem", LineHeight = "1.5" },
            H4 = new H4Typography { FontFamily = Police, FontWeight = "700", FontSize = "1.75rem", LineHeight = "1.2", LetterSpacing = "-0.02em" },
            H5 = new H5Typography { FontFamily = Police, FontWeight = "700", FontSize = "1.5rem", LineHeight = "1.25", LetterSpacing = "-0.015em" },
            H6 = new H6Typography { FontFamily = Police, FontWeight = "600", FontSize = "1.125rem", LineHeight = "1.35" },
            Subtitle1 = new Subtitle1Typography { FontFamily = Police, FontWeight = "600", FontSize = "1rem" },
            Subtitle2 = new Subtitle2Typography { FontFamily = Police, FontWeight = "600", FontSize = "0.875rem" },
            Body1 = new Body1Typography { FontFamily = Police, FontSize = "1rem", LineHeight = "1.5" },
            Body2 = new Body2Typography { FontFamily = Police, FontSize = "0.9375rem", LineHeight = "1.5" },
            Button = new ButtonTypography { FontFamily = Police, FontWeight = "600", TextTransform = "none", LetterSpacing = "0" },
            Caption = new CaptionTypography { FontFamily = Police, FontSize = "0.8125rem" },
            Overline = new OverlineTypography { FontFamily = Police, FontWeight = "600", LetterSpacing = "0.08em" },
        },
    };
}
