using MudBlazor;

namespace AounAuto.UI.MiseEnPage;

/// <summary>Couleurs reprises du prototype v0.1.</summary>
public static class Theme
{
    public static readonly MudTheme Aoun = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#0a6a86",
            AppbarBackground = "#0a6a86",
            Background = "#eef2f4",
            Surface = "#ffffff",
            TextPrimary = "#13202a",
            TextSecondary = "#566874",
            Success = "#1b7a4c",
            Warning = "#a8550a",
            LinesDefault = "#d3dce2",
        },
    };
}
