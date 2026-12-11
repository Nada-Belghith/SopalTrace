using SopalTrace.Application.DTOs.Auth;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Entities;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Application.Services;

internal static class SessionsUtilisateur
{
    public const int DureeSessionJours = 7;

    /// <summary>
    /// Ouvre une session : jeton d'accès (JWT) et jeton de rafraîchissement. Commun à tous les modes de connexion
    /// (mot de passe, Windows) : une fois ouverte, une session se renouvelle et se révoque de la même façon.
    /// Appelé seulement pour un compte ACTIVE, qui a toujours un rôle (contrainte CK_UtilisateursApp_RoleRequired).
    /// </summary>
    public static async Task<(AuthResponseDto Response, string RefreshToken)> OuvrirAsync(
        UtilisateursApp user, ISecurityService securityService, IUserRepository repository)
    {
        var role = user.RoleApp ?? throw new AccountDisabledException();
        string token = securityService.GenerateJwtToken(user.Id.ToString(), user.Matricule, role, user.SecurityStamp);
        string refreshToken = securityService.GenerateRefreshToken();
        await repository.AddRefreshTokenAsync(user.Id, refreshToken, DateTime.Now.AddDays(DureeSessionJours));
        return (new AuthResponseDto(token, user.NomComplet, role, user.Matricule, user.CompteWindows), refreshToken);
    }

    /// <summary>
    /// Ferme toutes les sessions du compte : nouveau tampon de sécurité (les jetons d'accès déjà émis sont refusés),
    /// révocation des jetons de rafraîchissement et oubli de l'état mis en cache.
    /// </summary>
    public static async Task FermerAsync(UtilisateursApp user, IUserRepository repository, IUserSessionValidator validator)
    {
        user.SecurityStamp = Guid.NewGuid();
        await repository.UpdateUserAsync(user);
        await repository.RevokeAllTokensForUserAsync(user.Id);
        validator.Invalidate(user.Id);
    }
}
