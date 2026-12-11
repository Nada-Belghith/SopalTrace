using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Application.Services;

public class ProtectionAcces : IProtectionAcces
{
    private readonly IUserAdministrationRepository _comptes;
    private readonly IDroitsParRole _droits;
    private readonly ICurrentUserService _currentUser;

    public ProtectionAcces(IUserAdministrationRepository comptes, IDroitsParRole droits, ICurrentUserService currentUser)
    {
        _comptes = comptes;
        _droits = droits;
        _currentUser = currentUser;
    }

    public async Task<List<string>> HorsDePorteeAsync(IEnumerable<string> droits)
    {
        var miens = await DroitsDeAsync(_currentUser.Role);
        return droits.Where(d => Droits.GestionDesAcces.Contains(d) && !miens.Contains(d)).ToList();
    }

    public async Task VerifierPorteeAsync(string codeRole, string nomRole)
    {
        if ((await HorsDePorteeAsync(await DroitsDeAsync(codeRole))).Count > 0)
            throw new RegleMetierException($"Le profil « {nomRole} » a plus de droits que le vôtre sur les utilisateurs ou les profils : vous ne pouvez pas agir dessus.");
    }

    public async Task<bool> GereeParUnAutreRoleAsync(string codeRole) =>
        (await _comptes.GetRolesDesGestionnairesAsync()).Any(r => r != codeRole);

    public async Task GarderUnGestionnaireAsync(UtilisateursApp compte, string? nouveauRole, string action)
    {
        var gestionnaires = await _comptes.GetRolesDesGestionnairesAsync();
        var dernier = compte.AccountStatus == AccountStates.Active && gestionnaires.Count <= 1 && gestionnaires.Contains(compte.RoleApp ?? "");
        if (dernier && !Droits.GestionDesAcces.All((await DroitsDeAsync(nouveauRole)).Contains))
            throw new RegleMetierException($"Impossible de {action} : c'est le dernier utilisateur qui gère tous les accès.");
    }

    private async Task<IReadOnlySet<string>> DroitsDeAsync(string? codeRole) =>
        string.IsNullOrEmpty(codeRole) ? new HashSet<string>() : await _droits.LireAsync(codeRole);
}
