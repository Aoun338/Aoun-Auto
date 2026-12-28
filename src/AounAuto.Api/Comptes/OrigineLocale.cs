using System.Net;
using System.Net.Sockets;

namespace AounAuto.Api.Comptes;

/// <summary>
/// Dit si une requête vient du PC ou du réseau local, et non d'une adresse publique (Dev Tunnels, Cloudflare, ngrok…).
/// Un tunnel arrive en local, mais il laisse l'adresse publique dans Host ou dans les en-têtes X-Forwarded-* :
/// il suffit d'une seule adresse publique, ou illisible, pour que la requête ne soit plus locale.
/// </summary>
public static class OrigineLocale
{
    public static bool Est(HttpContext http)
    {
        var entetes = http.Request.Headers;
        // UseForwardedHeaders a déjà mis la dernière adresse de X-Forwarded-For dans RemoteIpAddress ; les autres restent dans l'en-tête.
        return (http.Connection.RemoteIpAddress is not { } ip || EstLocale(ip))
            && HoteLocal(http.Request.Host)
            && Valeurs(entetes["X-Forwarded-Host"]).All(h => HoteLocal(new HostString(h)))
            && Valeurs(entetes["X-Forwarded-For"]).All(a => IPEndPoint.TryParse(a, out var adresse) && EstLocale(adresse.Address))
            && !entetes.ContainsKey("Forwarded")
            && !entetes.ContainsKey("CF-Connecting-IP");
    }

    private static IEnumerable<string> Valeurs(IEnumerable<string?> entete) =>
        entete.SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool HoteLocal(HostString hote) =>
        string.Equals(hote.Host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(hote.Host, out var ip) && EstLocale(ip));

    private static bool EstLocale(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal)
            return true;
        if (ip.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var o = ip.GetAddressBytes();
        return o[0] == 10 || (o[0] == 172 && o[1] is >= 16 and <= 31) || (o[0] == 192 && o[1] == 168);
    }
}
