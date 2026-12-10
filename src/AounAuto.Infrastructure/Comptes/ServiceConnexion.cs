using System.Security.Cryptography;
using System.Text;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>Connexion par code à usage unique envoyé au téléphone.</summary>
public sealed class ServiceConnexion(AounAutoDbContext db, TimeProvider horloge)
{
    /// <summary>Crée un code pour un utilisateur inscrit et actif ; renvoie null (sans rien créer) si le numéro est inconnu ou désactivé.</summary>
    public async Task<string?> DemanderCodeAsync(string telephoneE164, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        if (!await db.Users.AnyAsync(u => u.UserName == telephoneE164 && (u.LockoutEnd == null || u.LockoutEnd <= maintenant), ct))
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
        var enCours = await db.CodesConnexion.AsNoTracking()
            .Where(c => c.Telephone == telephoneE164 && !c.Utilise && c.Essais < CodeConnexion.EssaisMaximum)
            .OrderByDescending(c => c.ExpireLe)
            .FirstOrDefaultAsync(ct);
        if (enCours is null || enCours.ExpireLe < horloge.GetUtcNow())
            return null;

        // Chaque essai est réservé en une seule requête SQL : des essais envoyés en parallèle
        // ne peuvent pas dépasser la limite (pas de lecture puis écriture séparées).
        var essaiReserve = await db.CodesConnexion
            .Where(c => c.Id == enCours.Id && !c.Utilise && c.Essais < CodeConnexion.EssaisMaximum)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Essais, x => x.Essais + 1), ct);
        if (essaiReserve == 0)
            return null;

        var attendu = Convert.FromHexString(enCours.CodeHache);
        var recu = Convert.FromHexString(Hacher(telephoneE164, code));
        if (!CryptographicOperations.FixedTimeEquals(attendu, recu))
            return null;

        // Le code ne sert qu'une fois, même si deux bonnes réponses arrivent en même temps.
        var marque = await db.CodesConnexion
            .Where(c => c.Id == enCours.Id && !c.Utilise)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.Utilise, true), ct);
        if (marque == 0)
            return null;
        // Un code demandé avant la désactivation du compte ne connecte plus.
        var utilisateur = await db.Users.SingleAsync(u => u.UserName == telephoneE164, ct);
        return utilisateur.LockoutEnd > horloge.GetUtcNow() ? null : utilisateur;
    }

    private static string Hacher(string telephone, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{telephone}:{code}")));
}
