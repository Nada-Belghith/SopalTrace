using Microsoft.AspNetCore.Authorization;

namespace SopalTrace.Api.Autorisation;

/// <summary>
/// Réserve une route (ou tout un contrôleur) aux rôles qui ont le droit demandé ; plusieurs droits : un seul suffit.
/// <code>[Autoriser(Droits.PlansFabrication.Modifier)]</code>
/// Posé sur la classe ET sur la méthode, les deux s'appliquent : la classe porte la consultation, la méthode l'action.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AutoriserAttribute : AuthorizeAttribute, IAuthorizationRequirementData
{
    public AutoriserAttribute(string droit, params string[] autresDroits) => DroitsAcceptes = autresDroits.Prepend(droit).ToArray();

    public IReadOnlyList<string> DroitsAcceptes { get; }

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => new[] { new DroitRequis(DroitsAcceptes) };
}

/// <summary>Au moins un de ces droits.</summary>
public sealed record DroitRequis(IReadOnlyList<string> Droits) : IAuthorizationRequirement;
