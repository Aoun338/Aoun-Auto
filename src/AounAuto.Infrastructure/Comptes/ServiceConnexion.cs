using System.Security.Cryptography;
using System.Text;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>Connexion par code à usage unique envoyé au téléphone.</summary>
public sealed class ServiceConnexion(AounAutoDbContext db, TimeProvider horloge)
{
    /// <summary>Crée un code pour un utilisateur inscrit ; renvoie null (sans rien créer) si le numéro est inconnu.</summary>
    public async Task<string?> DemanderCodeAsync(string telephoneE164, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.UserName == telephoneE164, ct))
            return null;

        // Un seul code valable à la fois : les précédents sont invalidés.
        await db.CodesConnexion
            .Where(c => c.Telephone == telephoneE164 && !c.Utilise)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Utilise, true), ct);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.CodesConnexion.Add(new CodeConnexion
        {
            Telephone = telephoneE164,
            CodeHache = Hacher(telephoneE164, code),
            ExpireLe = horloge.GetUtcNow() + CodeConnexion.Validite,
        });
        await db.SaveChangesAsync(ct);
        return code;
    }

    /// <summary>Vérifie le code ; renvoie l'utilisateur si le code est bon, sinon null.</summary>
    public async Task<Utilisateur?> VerifierCodeAsync(string telephoneE164, string code, CancellationToken ct)
    {
        var enCours = await db.CodesConnexion
            .Where(c => c.Telephone == telephoneE164 && !c.Utilise && c.Essais < CodeConnexion.EssaisMaximum)
            .OrderByDescending(c => c.ExpireLe)
            .FirstOrDefaultAsync(ct);
        if (enCours is null || enCours.ExpireLe < horloge.GetUtcNow())
            return null;

        var attendu = Convert.FromHexString(enCours.CodeHache);
        var recu = Convert.FromHexString(Hacher(telephoneE164, code));
        if (!CryptographicOperations.FixedTimeEquals(attendu, recu))
        {
            enCours.Essais++;
            await db.SaveChangesAsync(ct);
            return null;
        }

        enCours.Utilise = true;
        await db.SaveChangesAsync(ct);
        return await db.Users.SingleAsync(u => u.UserName == telephoneE164, ct);
    }

    private static string Hacher(string telephone, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{telephone}:{code}")));
}
