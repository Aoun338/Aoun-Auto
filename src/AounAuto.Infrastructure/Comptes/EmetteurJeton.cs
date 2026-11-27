using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>Émet les jetons JWT de l'application (clé dans Jwt:Cle, jamais dans le dépôt).</summary>
public sealed class EmetteurJeton(IConfiguration configuration, TimeProvider horloge)
{
    public static SymmetricSecurityKey Cle(IConfiguration configuration)
    {
        var cle = configuration["Jwt:Cle"];
        if (string.IsNullOrEmpty(cle) || Encoding.UTF8.GetByteCount(cle) < 32)
            throw new InvalidOperationException(
                "Jwt:Cle manquante ou trop courte (32 caractères minimum). En développement : dotnet user-secrets set \"Jwt:Cle\" \"...\" -p src/AounAuto.Api");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cle));
    }

    public string Emettre(Utilisateur utilisateur, IList<string> roles)
    {
        var claims = new List<Claim>
        {
            new("sub", utilisateur.Id.ToString()),
            new("name", utilisateur.NomAffiche),
            new("phone_number", utilisateur.PhoneNumber ?? utilisateur.UserName ?? ""),
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var maintenant = horloge.GetUtcNow().UtcDateTime;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            IssuedAt = maintenant,
            NotBefore = maintenant,
            Expires = maintenant.AddDays(configuration.GetValue("Jwt:DureeJours", 7)),
            SigningCredentials = new SigningCredentials(Cle(configuration), SecurityAlgorithms.HmacSha256),
        });
    }
}
