using System.Security.Cryptography;
using System.Text;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using Microsoft.AspNetCore.Identity;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>
/// Connexion par code à usage unique envoyé au téléphone. L'inscription est ouverte : un numéro sans compte
/// reçoit un code, et son compte client est créé à la première bonne vérification.
/// </summary>
public sealed class ServiceConnexion(AounAutoDbContext db, TimeProvider horloge, UserManager<Utilisateur> utilisateurs)
{
    /// <summary>Crée un code pour ce numéro ; renvoie null (sans rien créer) si son compte est désactivé.</summary>
    public async Task<string?> DemanderCodeAsync(string telephoneE164, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        if (await db.Users.AnyAsync(u => u.UserName == telephoneE164 && u.LockoutEnd != null && u.LockoutEnd > maintenant, ct))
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
        var utilisateur = await db.Users.SingleOrDefaultAsync(u => u.UserName == telephoneE164, ct)
            ?? await CreerCompteClientAsync(telephoneE164, ct);
        return utilisateur.LockoutEnd > horloge.GetUtcNow() ? null : utilisateur;
    }

    public Task<bool> ACompteAsync(string telephoneE164, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.UserName == telephoneE164, ct);

    /// <summary>Compte de l'équipe (admin, gérant, comptoir, postes…), par opposition à un compte client.</summary>
    public Task<bool> EstDeLEquipeAsync(string telephoneE164, CancellationToken ct) =>
        (from u in db.Users
         join ur in db.UserRoles on u.Id equals ur.UserId
         join r in db.Roles on ur.RoleId equals r.Id
         where u.UserName == telephoneE164 && r.Name != Roles.Client
         select u.Id).AnyAsync(ct);

    /// <summary>Premier passage par la connexion : compte client, et fiche client si le garage ne connaît pas encore ce numéro.</summary>
    private async Task<Utilisateur> CreerCompteClientAsync(string telephoneE164, CancellationToken ct)
    {
        var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephoneE164, ct);
        if (client is null)
        {
            client = new Client { Telephone = telephoneE164, CreeLe = horloge.GetUtcNow() };
            db.Clients.Add(client);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Créée au même moment par l'atelier ou un message WhatsApp : on la relit.
                db.ChangeTracker.Clear();
                client = await db.Clients.SingleAsync(c => c.Telephone == telephoneE164, ct);
            }
        }

        var utilisateur = new Utilisateur
        {
            UserName = telephoneE164, PhoneNumber = telephoneE164, PhoneNumberConfirmed = true, NomAffiche = client.Nom ?? "",
            LockoutEnabled = true,
        };
        var creation = await utilisateurs.CreateAsync(utilisateur);
        if (!creation.Succeeded)
            throw new InvalidOperationException(string.Join("; ", creation.Errors.Select(e => e.Description)));
        await utilisateurs.AddToRoleAsync(utilisateur, Roles.Client);
        return utilisateur;
    }

    private static string Hacher(string telephone, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{telephone}:{code}")));
}
