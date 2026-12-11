using SopalTrace.Application.DTOs.Administration;

namespace SopalTrace.Application.Interfaces;

/// <summary>Écran « Profils et droits » : l'administrateur crée les rôles et coche leurs droits.</summary>
public interface IRolesEtDroitsService
{
    Task<RolesEtDroitsDto> GetAsync();
    Task<RoleRightsDto> CreerAsync(CreateRoleRequest request);
    Task<RoleRightsDto> EnregistrerAsync(string codeRole, SaveRoleRightsRequest request);

    /// <summary>Refusé pour un rôle d'origine ou encore attribué. Le rôle n'est pas effacé : il n'est plus proposé.</summary>
    Task SupprimerAsync(string codeRole);

    /// <summary>Nom du rôle à afficher ; null s'il n'existe pas.</summary>
    Task<string?> NomAsync(string? codeRole);
}
