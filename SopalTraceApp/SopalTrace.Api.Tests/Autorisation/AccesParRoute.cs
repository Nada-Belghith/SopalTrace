using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Tests.Autorisation;

/// <summary>
/// Accès réel de chaque rôle à chaque route : mêmes métadonnées et même évaluation que le middleware d'autorisation.
/// </summary>
internal static class AccesParRoute
{
    public const string Anonyme = "(sans connexion)";

    /// <summary>Une ligne par route : « GET api/hub/plans : ADMIN, RESPONSABLE_DI ».</summary>
    public static async Task<List<string>> LireAsync(ApiDeTest api)
    {
        using var portee = api.Services.CreateScope();
        var lignes = new List<string>();
        foreach (var route in Routes(api))
        {
            var roles = new List<string>();
            if (await EstAutoriseAsync(portee.ServiceProvider, route, new ClaimsPrincipal(new ClaimsIdentity()))) roles.Add(Anonyme);
            else
                foreach (var role in RolesApp.TousLesRolesAutorises)
                    if (await EstAutoriseAsync(portee.ServiceProvider, route, Utilisateur(role))) roles.Add(role);
            lignes.Add($"{Nom(route)} : {string.Join(", ", roles)}");
        }
        return lignes.Order(StringComparer.Ordinal).ToList();
    }

    public static IEnumerable<RouteEndpoint> Routes(ApiDeTest api) =>
        api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(r => r.RoutePattern.RawText!.StartsWith("api/", StringComparison.OrdinalIgnoreCase) && !r.RoutePattern.RawText.StartsWith("api/test"));

    public static string Nom(RouteEndpoint route) =>
        $"{route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0]} {route.RoutePattern.RawText}";

    private static ClaimsPrincipal Utilisateur(string role) => new(new ClaimsIdentity(
        new[] { new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim("matricule", "1"), new Claim(ClaimTypes.Role, role) }, "Test"));

    private static async Task<bool> EstAutoriseAsync(IServiceProvider services, RouteEndpoint route, ClaimsPrincipal utilisateur)
    {
        if (route.Metadata.GetMetadata<IAllowAnonymous>() != null) return true;

        var politique = await AuthorizationPolicy.CombineAsync(services.GetRequiredService<IAuthorizationPolicyProvider>(),
            route.Metadata.GetOrderedMetadata<IAuthorizeData>());
        var exigences = route.Metadata.GetOrderedMetadata<IAuthorizationRequirementData>().SelectMany(d => d.GetRequirements()).ToList();
        if (politique == null && exigences.Count == 0) return true;

        var toutes = exigences.Concat(politique?.Requirements ?? Array.Empty<IAuthorizationRequirement>());
        return (await services.GetRequiredService<IAuthorizationService>().AuthorizeAsync(utilisateur, null, toutes)).Succeeded;
    }
}
