namespace SopalTrace.Application.DTOs.Auth;

/// <summary>
/// Session ouverte (quel que soit le mode de connexion). Le matricule est renvoyé car la connexion Windows ne le saisit pas.
/// CompteWindows : compte du domaine associé (« SOPAL\prenom.nom »), null s'il n'en a pas.
/// </summary>
public record AuthResponseDto(string Token, string NomComplet, string RoleApp, string Matricule, string? CompteWindows = null);
