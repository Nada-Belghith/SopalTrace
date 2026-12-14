using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Sopal.Performance;

/// <summary>
/// Mesure chaque requête : durée totale, code de réponse, route. Premier middleware de l'application, pour compter aussi
/// les erreurs transformées en réponse 500 par les middlewares suivants.
/// </summary>
internal sealed class SuiviRequetes(RequestDelegate suivant, CollecteurPerformance collecteur, OptionsPerformance options)
{
    /// <summary>Requête qu'aucune route ne reconnaît (404) : regroupée, l'adresse tapée n'est pas gardée.</summary>
    public const string SansRoute = "(aucune route)";

    public async Task InvokeAsync(HttpContext http)
    {
        if (HttpMethods.IsOptions(http.Request.Method) || options.CheminsIgnores.Any(c => http.Request.Path.StartsWithSegments(c)))
        {
            await suivant(http);
            return;
        }

        var debut = Stopwatch.GetTimestamp();
        collecteur.Debut();
        var statut = StatusCodes.Status500InternalServerError;
        try
        {
            await suivant(http);
            statut = http.Response.StatusCode;
        }
        finally
        {
            // Annulée par le navigateur (page fermée) : ni réussite ni erreur du serveur.
            if (http.RequestAborted.IsCancellationRequested && !http.Response.HasStarted) statut = 499;
            var route = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? SansRoute;
            // Sonde arrivée par un préfixe (/win/api/health sous IIS) : reconnue par sa route.
            if (options.CheminsIgnores.Any(c => string.Equals(c.Trim('/'), route.Trim('/'), StringComparison.OrdinalIgnoreCase)))
                collecteur.Abandon();
            else
                collecteur.Fin(http.Request.Method, route, statut, (long)Stopwatch.GetElapsedTime(debut).TotalMilliseconds,
                    options.Utilisateur?.Invoke(http));
        }
    }
}
