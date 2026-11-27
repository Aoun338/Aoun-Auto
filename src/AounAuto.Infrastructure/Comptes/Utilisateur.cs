using Microsoft.AspNetCore.Identity;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>Compte de connexion (gérant, employé ou client). Le nom d'utilisateur est le numéro E.164.</summary>
public class Utilisateur : IdentityUser<Guid>
{
    public string NomAffiche { get; set; } = "";
}
