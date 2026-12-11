using Microsoft.AspNetCore.Mvc.Controllers;

namespace SopalTrace.Api.Autorisation;

/// <summary>Fonction écrite dans le journal : le droit que la route demande (« PLANS_FABRICATION.ARCHIVER »).</summary>
public static class FonctionsAudit
{
    /// <summary>Route sans droit précis (connexion, plusieurs droits possibles) : « Contrôleur.Action ».</summary>
    public static string? Lire(HttpContext http)
    {
        var route = http.GetEndpoint();
        var lecture = HttpMethods.IsGet(http.Request.Method);
        if (route?.Metadata.GetMetadata<AutoriserAttribute>() is { DroitsAcceptes: [var droit] } && (lecture || !droit.EndsWith(".CONSULTER")))
            return droit;
        return route?.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action ? $"{action.ControllerName}.{action.ActionName}" : null;
    }
}
