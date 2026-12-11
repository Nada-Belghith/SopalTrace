using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Interfaces;

/// <summary>
/// Protège la gestion des accès (Droits.GestionDesAcces) sans dépendre d'un rôle particulier :
/// il reste toujours un utilisateur actif qui a tous ces droits ; et on n'agit que sur un rôle qui n'en a pas plus que soi.
/// </summary>
public interface IProtectionAcces
{
    /// <summary>Ceux de ces droits que l'utilisateur connecté ne peut ni donner ni retirer, faute de les avoir.</summary>
    Task<List<string>> HorsDePorteeAsync(IEnumerable<string> droits);

    /// <summary>Refuse d'agir sur un rôle, ou sur le compte qui le porte, s'il a un droit hors de portée.</summary>
    Task VerifierPorteeAsync(string codeRole, string nomRole);

    /// <summary>Vrai si un utilisateur d'un autre rôle gère les accès : celui-ci peut alors perdre ces droits.</summary>
    Task<bool> GereeParUnAutreRoleAsync(string codeRole);

    /// <summary>Refuse l'action si ce compte est le dernier à gérer les accès ; nouveauRole : celui qu'il aurait ensuite, ou null.</summary>
    Task GarderUnGestionnaireAsync(UtilisateursApp compte, string? nouveauRole, string action);
}
