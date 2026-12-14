using System.Security.Claims;
using AounAuto.Infrastructure.Comptes;
using Microsoft.AspNetCore.Authorization;

namespace AounAuto.Api.Comptes;

/// <summary>Le profil de la personne connectée a accès à ce module (réglé par l'admin, page « Accès des profils »).</summary>
public sealed record AccesModuleRequirement(string Module) : IAuthorizationRequirement;

public sealed class AccesModuleHandler(ServiceDroits droits) : AuthorizationHandler<AccesModuleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AccesModuleRequirement requirement)
    {
        var roles = context.User.FindAll("role").Select(c => c.Value);
        if ((await droits.ModulesAsync(roles, CancellationToken.None)).Contains(requirement.Module))
            context.Succeed(requirement);
    }

    /// <summary>Nom de la politique d'API d'un module.</summary>
    public static string Politique(string module) => "Module:" + module;
}
