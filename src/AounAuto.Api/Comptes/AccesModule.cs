using System.Security.Claims;
using AounAuto.Infrastructure.Comptes;
using Microsoft.AspNetCore.Authorization;

namespace AounAuto.Api.Comptes;

/// <summary>Le profil de la personne connectée a accès à ce module (réglé par l'admin, page « Accès des profils »).</summary>
public sealed record AccesModuleRequirement(params string[] Modules) : IAuthorizationRequirement;

public sealed class AccesModuleHandler(ServiceDroits droits) : AuthorizationHandler<AccesModuleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AccesModuleRequirement requirement)
    {
        if ((await droits.ModulesAsync(context.User, CancellationToken.None)).Overlaps(requirement.Modules))
            context.Succeed(requirement);
    }

    /// <summary>Nom de la politique d'API d'un module.</summary>
    public static string Politique(string module) => "Module:" + module;

    /// <summary>Réception et technicien : les fiches de vidange.</summary>
    public const string AtelierOuPostes = "Atelier ou postes";

    /// <summary>Contrôle d'une voiture : le contrôleur, ou un technicien pour la vidange d'un collègue (vérifié voiture par voiture).</summary>
    public const string QualiteOuPostes = "Qualité ou postes";
}
