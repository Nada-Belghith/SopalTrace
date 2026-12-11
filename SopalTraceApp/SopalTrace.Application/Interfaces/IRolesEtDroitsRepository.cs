using SopalTrace.Application.DTOs.Administration;

namespace SopalTrace.Application.Interfaces;

/// <summary>Lecture et enregistrement des droits cochés pour chaque rôle (tables Module, Droit et RoleDroit).</summary>
public interface IRolesEtDroitsRepository
{
    Task<List<ModuleDto>> GetModulesAsync();

    /// <summary>Rôles actifs avec leurs droits (LockedRights, BuiltIn et Protected restent à remplir) ; un seul si codeRole est donné.</summary>
    Task<List<RoleRightsDto>> GetRolesAsync(string? codeRole = null);

    Task<string?> GetNomAsync(string codeRole);

    /// <summary>Codes déjà pris, rôles supprimés compris : un code ne resservira pas.</summary>
    Task<List<string>> GetCodesAsync();

    /// <summary>Comptes (désactivés compris) et pré-attributions qui utilisent le rôle.</summary>
    Task<int> CompterAttributionsAsync(string codeRole);

    // Écritures : une ligne dans AuditLog, dans la même transaction.
    Task CreerAsync(string codeRole, string nom, IReadOnlyCollection<string> droits, string matricule);
    Task EnregistrerAsync(string codeRole, string nom, IReadOnlyCollection<string> ajoutes, IReadOnlyCollection<string> retires, string matricule);
    Task SupprimerAsync(string codeRole, string matricule);
}
