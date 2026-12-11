using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Authentification;
using SopalTrace.Application.Settings;

namespace SopalTrace.Api.Controllers;

/// <summary>
/// Test d'entrée du mode Windows : dit au front qui est l'utilisateur, sans ouvrir de session (ni JWT ni cookie). Les
/// autres routes refont la même vérification à chaque requête (<see cref="TransformationIdentiteWindows"/>).
/// <list type="bullet">
/// <item>1er appel sans ticket : 401 + « WWW-Authenticate: Negotiate ». Un poste du domaine (site déclaré en zone
/// intranet) rejoue aussitôt la requête avec son ticket, sans rien demander à l'utilisateur.</item>
/// <item>Accès accordé : 200 avec le profil.</item>
/// <item>Tout refus : 403 + code, SANS en-tête WWW-Authenticate ; le front propose le formulaire.</item>
/// <item>Connexion Windows désactivée : 404.</item>
/// </list>
/// </summary>
[ApiController]
[Route("api/auth/windows")]
public class AuthWindowsController : ControllerBase
{
    private readonly AuthWindowsSettings _settings;

    public AuthWindowsController(AuthWindowsSettings settings) => _settings = settings;

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Profil()
    {
        if (!_settings.Active)
            return NotFound(new { code = CodesConnexionWindows.Desactivee, message = "La connexion Windows n'est pas activée." });

        if (TransformationIdentiteWindows.Resultat(HttpContext) is { } resultat)
            return resultat.Profil is { } profil
                ? Ok(new { nomComplet = profil.NomComplet, roleApp = profil.Role, matricule = profil.Matricule, compteWindows = profil.CompteWindows })
                : Refus(RefusWindows.Pour(resultat));

        // Ticket présenté mais refusé : pas de nouveau défi, pour ne pas boucler. Aucun ticket : on le demande au navigateur
        // (seulement avec l'en-tête X-Auth-Mode: windows ; sinon le défi est celui du JWT).
        var ticket = await HttpContext.AuthenticateAsync();
        return ticket.Failure != null && AuthentificationWindows.EstModeWindows(HttpContext)
            ? Refus(RefusWindows.EchecKerberos)
            : Challenge();
    }

    private ObjectResult Refus(RefusWindows refus) => StatusCode(StatusCodes.Status403Forbidden, refus);
}
