using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace AounAuto.UI.Services;

/// <summary>
/// Garde le jeton de connexion dans le navigateur (localStorage, clé « aoun.jeton »)
/// et en déduit l'utilisateur connecté et ses rôles.
/// </summary>
public sealed class EtatConnexion(IJSRuntime js) : AuthenticationStateProvider
{
    private const string Cle = "aoun.jeton";
    private static readonly AuthenticationState Anonyme = new(new ClaimsPrincipal(new ClaimsIdentity()));

    public async Task<string?> JetonAsync()
    {
        var jeton = await js.InvokeAsync<string?>("localStorage.getItem", Cle);
        return jeton is not null && LireClaims(jeton) is not null ? jeton : null;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var jeton = await js.InvokeAsync<string?>("localStorage.getItem", Cle);
        var claims = jeton is null ? null : LireClaims(jeton);
        return claims is null
            ? Anonyme
            : new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt", "name", "role")));
    }

    public async Task ConnecterAsync(string jeton)
    {
        await js.InvokeVoidAsync("localStorage.setItem", Cle, jeton);
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public async Task DeconnecterAsync()
    {
        await js.InvokeVoidAsync("localStorage.removeItem", Cle);
        NotifyAuthenticationStateChanged(Task.FromResult(Anonyme));
    }

    /// <summary>Lit les claims du jeton (sans vérifier la signature : l'API le fait) ; null si expiré ou illisible.</summary>
    private static List<Claim>? LireClaims(string jeton)
    {
        var parties = jeton.Split('.');
        if (parties.Length != 3)
            return null;
        try
        {
            var base64 = parties[1].Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            using var json = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(base64)));

            var claims = new List<Claim>();
            foreach (var propriete in json.RootElement.EnumerateObject())
            {
                if (propriete.Value.ValueKind == JsonValueKind.Array)
                    claims.AddRange(propriete.Value.EnumerateArray().Select(v => new Claim(propriete.Name, v.ToString())));
                else
                    claims.Add(new Claim(propriete.Name, propriete.Value.ToString()));
            }

            var exp = claims.FirstOrDefault(c => c.Type == "exp")?.Value;
            if (exp is null || DateTimeOffset.FromUnixTimeSeconds(long.Parse(exp)) <= DateTimeOffset.UtcNow)
                return null;
            return claims;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
