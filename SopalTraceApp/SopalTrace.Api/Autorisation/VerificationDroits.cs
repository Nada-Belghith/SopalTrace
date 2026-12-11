using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SopalTrace.Application.Interfaces;

namespace SopalTrace.Api.Autorisation;

/// <summary>Seul endroit où les droits sont vérifiés, quel que soit le mode de connexion (Windows ou formulaire).</summary>
public sealed class VerificationDroits : AuthorizationHandler<DroitRequis>
{
    private readonly IDroitsParRole _droits;

    public VerificationDroits(IDroitsParRole droits) => _droits = droits;

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, DroitRequis exigence)
    {
        var droits = await _droits.DeAsync(context.User);
        if (exigence.Droits.Any(droits.Contains)) context.Succeed(exigence);
    }
}

public static class DroitsExtensions
{
    private static readonly IReadOnlySet<string> Aucun = new HashSet<string>();

    public static IServiceCollection AjouterDroits(this IServiceCollection services) =>
        services.AddScoped<IAuthorizationHandler, VerificationDroits>();

    public static async Task<IReadOnlySet<string>> DeAsync(this IDroitsParRole droits, ClaimsPrincipal utilisateur) =>
        utilisateur.FindFirstValue(ClaimTypes.Role) is { Length: > 0 } role ? await droits.LireAsync(role) : Aucun;

    /// <summary>Pour un contrôle à l'intérieur d'une action ; sinon utiliser <see cref="AutoriserAttribute"/>.</summary>
    public static async Task<bool> PossedeAsync(this IDroitsParRole droits, ClaimsPrincipal utilisateur, string droit) =>
        (await droits.DeAsync(utilisateur)).Contains(droit);

    /// <summary>Au moins un de ces droits.</summary>
    public static async Task<bool> PossedeAsync(this IDroitsParRole droits, ClaimsPrincipal utilisateur, IEnumerable<string> acceptes) =>
        (await droits.DeAsync(utilisateur)).Overlaps(acceptes);
}
