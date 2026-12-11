using System.Security.Claims;
using System.Security.Principal;
using Microsoft.AspNetCore.Authentication;
using SopalTrace.Application.Interfaces;

namespace SopalTrace.Api.Authentification;

/// <summary>
/// À chaque requête en mode Windows : remplace l'identité Windows par l'identité SopalTrace (identifiant, matricule, rôle).
/// <para>
/// REMPLACE, et non complète : une identité Windows répond « oui » à IsInRole pour chacun de ses groupes AD. Un groupe
/// nommé « ADMIN » donnerait sinon les droits d'administrateur.
/// </para>
/// Accès refusé : identité sans aucune revendication de l'application, donc 403 partout (voir la politique par défaut).
/// </summary>
public sealed class TransformationIdentiteWindows : IClaimsTransformation
{
    public const string TypeAuthentification = "SopalTraceWindows";
    public const string RevendicationMatricule = "matricule";

    private static readonly string[] TypesWindows = { "Negotiate", "Kerberos", "NTLM" };
    private static readonly object CleResultat = new();

    private readonly IAuthWindowsService _service;
    private readonly IHttpContextAccessor _contexte;

    public TransformationIdentiteWindows(IAuthWindowsService service, IHttpContextAccessor contexte)
    {
        _service = service;
        _contexte = contexte;
    }

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // Identité JWT, ou déjà transformée (ASP.NET peut appeler la transformation plusieurs fois par requête).
        if (principal.Identity is not { IsAuthenticated: true } identite || !EstWindows(identite))
            return principal;

        var contexte = _contexte.HttpContext;
        var protocole = ProtocoleWindows.Determiner(identite.AuthenticationType, contexte?.Request.Headers.Authorization);
        var resultat = await _service.VerifierAsync(identite.Name, protocole);
        if (contexte != null) contexte.Items[CleResultat] = resultat;

        var revendications = new List<Claim>();
        if (resultat.Profil is { } profil)
        {
            // Mêmes revendications que le JWT du formulaire : le reste de l'application ne voit aucune différence.
            revendications.Add(new Claim(ClaimTypes.NameIdentifier, profil.Id.ToString()));
            revendications.Add(new Claim(RevendicationMatricule, profil.Matricule));
            revendications.Add(new Claim(ClaimTypes.Role, profil.Role));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(revendications, TypeAuthentification));
    }

    /// <summary>Résultat de la vérification Windows de cette requête ; null en mode formulaire ou sans ticket.</summary>
    public static ResultatAccesWindows? Resultat(HttpContext contexte) => contexte.Items[CleResultat] as ResultatAccesWindows;

    private static bool EstWindows(IIdentity identite) =>
        identite is WindowsIdentity || TypesWindows.Contains(identite.AuthenticationType, StringComparer.OrdinalIgnoreCase);
}
