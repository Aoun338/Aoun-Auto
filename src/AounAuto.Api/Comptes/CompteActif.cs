using AounAuto.Infrastructure.Donnees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Comptes;

/// <summary>
/// Le compte doit encore exister et ne pas être désactivé : un comptoir désactivé est refusé tout de suite,
/// même si son jeton (valable plusieurs jours) n'a pas expiré.
/// </summary>
public sealed class CompteActifRequirement : IAuthorizationRequirement;

public sealed class CompteActifHandler(AounAutoDbContext db, TimeProvider horloge) : AuthorizationHandler<CompteActifRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CompteActifRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirst("sub")?.Value, out var id))
            return;
        var maintenant = horloge.GetUtcNow();
        if (await db.Users.AnyAsync(u => u.Id == id && (u.LockoutEnd == null || u.LockoutEnd <= maintenant)))
            context.Succeed(requirement);
    }
}
