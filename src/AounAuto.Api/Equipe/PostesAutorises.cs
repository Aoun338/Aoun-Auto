using System.Security.Claims;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Travail;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Equipe;

/// <summary>Ce qu'un compte de l'équipe voit et peut faire dans les postes.</summary>
public sealed record DroitsPoste(TypePoste[] Postes, bool PeutAgir, bool AccesMecaniqueDuJour);

public static class PostesAutorises
{
    private static readonly TypePoste[] Tous = [TypePoste.Lavage, TypePoste.Detailing, TypePoste.Mecanique];

    /// <summary>
    /// Admin, gérant, comptoir : tous les postes. Mécanicien : la mécanique. Lavagiste : lavage et detailing,
    /// plus la mécanique le jour où le gérant l'y autorise. Apprenti : tout voir, sans rien changer.
    /// Le module « Mon poste » lui-même est ouvert ou fermé par l'admin (page « Accès des profils »).
    /// </summary>
    public static async Task<DroitsPoste> LireAsync(ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        if (moi.IsInRole(Roles.Admin) || moi.IsInRole(Roles.Gerant) || moi.IsInRole(Roles.Employe))
            return new(Tous, true, false);
        // Le remplaçant de l'admin fait avancer tous les postes pendant l'absence.
        if ((await Remplacements.EnCoursAsync(db, horloge.GetUtcNow(), ct))?.CompteId.ToString() == moi.FindFirstValue("sub"))
            return new(Tous, true, false);
        if (moi.IsInRole(Roles.Mecanicien))
            return new([TypePoste.Mecanique], true, false);
        if (moi.IsInRole(Roles.Lavagiste))
        {
            var id = Guid.Parse(moi.FindFirstValue("sub")!);
            var jour = HeureTunisie.Jour(horloge.GetUtcNow());
            var acces = await db.DemandesAccesMecanique.AnyAsync(d => d.CompteId == id && d.Jour == jour && d.Statut == StatutAcces.Acceptee, ct);
            return new(acces ? Tous : [TypePoste.Lavage, TypePoste.Detailing], true, acces);
        }
        if (moi.IsInRole(Roles.Apprenti))
            return new(Tous, false, false);
        // Un autre profil à qui l'admin a ouvert « Mon poste » (le contrôle qualité, par exemple) : tous les postes.
        return new(Tous, true, false);
    }
}
