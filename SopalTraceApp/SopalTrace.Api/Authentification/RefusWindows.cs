using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using SopalTrace.Application.Interfaces;

namespace SopalTrace.Api.Authentification;

/// <summary>Codes renvoyés au front pour choisir le message et la suite (formulaire, nouvel essai...).</summary>
public static class CodesConnexionWindows
{
    public const string Desactivee = "WINDOWS_DESACTIVE";
    public const string ProtocoleRefuse = "NTLM_REFUSE";
    public const string DomaineNonAutorise = "DOMAINE_NON_AUTORISE";
    public const string CompteNonAssocie = "COMPTE_WINDOWS_NON_ASSOCIE";
    public const string CompteDesactive = "COMPTE_DESACTIVE";
    public const string EchecKerberos = "ECHEC_KERBEROS";
}

/// <summary>Corps d'un refus (403) de la connexion Windows, le même sur toutes les routes.</summary>
public sealed record RefusWindows(string Code, string Message, string? CompteWindows = null)
{
    public static readonly RefusWindows EchecKerberos = new(CodesConnexionWindows.EchecKerberos,
        "Votre session Windows n'a pas pu être vérifiée. Connectez-vous avec votre matricule.");

    public static readonly RefusWindows Protocole = new(CodesConnexionWindows.ProtocoleRefuse,
        "Connexion Windows impossible : seul Kerberos est accepté. Connectez-vous avec votre matricule.");

    public static RefusWindows Pour(ResultatAccesWindows resultat) => resultat.Statut switch
    {
        StatutConnexionWindows.ProtocoleRefuse => Protocole,
        StatutConnexionWindows.DomaineNonAutorise => new(CodesConnexionWindows.DomaineNonAutorise,
            "Votre compte Windows n'appartient pas à un domaine autorisé. Connectez-vous avec votre matricule."),
        StatutConnexionWindows.CompteNonAssocie => new(CodesConnexionWindows.CompteNonAssocie,
            $"{resultat.CompteWindows} n'a pas d'accès à SopalTrace : aucun profil ne lui est attribué. " +
            "Demandez-le à l'administrateur, ou connectez-vous avec votre matricule si vous avez un mot de passe.", resultat.CompteWindows),
        _ => new(CodesConnexionWindows.CompteDesactive, "Votre compte est désactivé. Contactez l'administrateur.")
    };

    /// <summary>403 sans en-tête WWW-Authenticate : le navigateur ne relance pas de poignée de main et n'affiche aucune fenêtre.</summary>
    public Task EcrireAsync(HttpResponse reponse)
    {
        reponse.StatusCode = StatusCodes.Status403Forbidden;
        return reponse.WriteAsJsonAsync(this);
    }
}

/// <summary>
/// Ajoute le motif au 403 quand c'est l'accès Windows lui-même qui est refusé (compte désactivé en cours d'utilisation, par
/// exemple) ; un simple manque de droits garde la réponse habituelle.
/// </summary>
public sealed class ReponseAutorisation : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaut = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult) =>
        authorizeResult.Forbidden && TransformationIdentiteWindows.Resultat(context) is { Profil: null } refus
            ? RefusWindows.Pour(refus).EcrireAsync(context.Response)
            : _defaut.HandleAsync(next, context, policy, authorizeResult);
}
