using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Authorization;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Services;
using SopalTrace.Application.Settings;

namespace SopalTrace.Api.Authentification;

/// <summary>
/// Module « connexion Windows », à côté du JWT du formulaire, qu'il ne modifie pas.
/// <para>
/// Deux modes, choisis à chaque requête : « Authorization: Bearer » → JWT ; « X-Auth-Mode: windows » → session Windows
/// (Negotiate / Kerberos), sans JWT ni cookie. Sans l'un ni l'autre → JWT : un 401 ne propose donc jamais « Negotiate » à
/// un poste hors domaine, qui afficherait une fenêtre d'identification.
/// </para>
/// <para>
/// L'en-tête X-Auth-Mode protège aussi des requêtes forgées : le navigateur joint l'identité Windows tout seul, mais un
/// autre site ne peut pas ajouter cet en-tête (requête préalable CORS refusée).
/// </para>
/// <para>
/// Hébergement : sous Kestrel (Linux / Docker), Kerberos est vérifié par l'API avec le keytab du compte de service
/// (variable KRB5_KTNAME) ; sous IIS, le gestionnaire Negotiate délègue à l'authentification Windows d'IIS.
/// </para>
/// </summary>
public static class AuthentificationWindows
{
    public const string Schema = NegotiateDefaults.AuthenticationScheme;
    /// <summary>Schéma par défaut : aiguille vers le JWT ou vers Windows.</summary>
    public const string SchemaAuto = "Auto";
    public const string EnTeteMode = "X-Auth-Mode";
    public const string ModeWindows = "windows";

    /// <summary>
    /// Préfixe réservé au mode Windows sous IIS, qui ajoute « Negotiate » à TOUS les 401 des chemins où son
    /// authentification Windows est active : elle ne doit pas l'être sur /api. Sans effet ailleurs.
    /// </summary>
    public const string PrefixeIis = "/win";

    public static AuthenticationBuilder AjouterAuthentificationWindows(this AuthenticationBuilder builder, IConfiguration configuration)
    {
        var settings = configuration.GetSection(AuthWindowsSettings.Section).Get<AuthWindowsSettings>() ?? new AuthWindowsSettings();
        builder.Services.AddSingleton(settings);
        builder.Services.AddScoped<IAuthWindowsService, AuthWindowsService>();

        // [Authorize] sans rôle : être reconnu par Windows ne suffit pas, il faut un accès SopalTrace.
        builder.Services.AddAuthorizationBuilder().SetDefaultPolicy(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(TransformationIdentiteWindows.RevendicationMatricule)
            .Build());

        builder.AddPolicyScheme(SchemaAuto, null, options =>
            options.ForwardDefaultSelector = contexte => ChoisirSchema(contexte.Request, settings.Active));

        if (!settings.Active)
            return builder;

        if (settings.Domaines.All(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Connexion Windows active : renseigner Auth:Windows:Domaines (ex. SOPAL et SOPAL.LOCAL).");

        builder.Services.AddScoped<IClaimsTransformation, TransformationIdentiteWindows>();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ReponseAutorisation>();

        // Ni rôles LDAP ni persistance : l'identité Windows sert uniquement à retrouver le compte SopalTrace. Garder Kerberos
        // sur la connexion TCP serait dangereux derrière un proxy, qui la partage entre plusieurs utilisateurs.
        return builder.AddNegotiate(options =>
        {
            options.PersistKerberosCredentials = false;
            options.Events = new NegotiateEvents
            {
                // Ticket illisible ou refusé (SPN, keytab, horloge) : réponse 403 explicite, sans nouveau défi
                // (un défi relancerait la poignée de main, voire une fenêtre d'identification du navigateur).
                OnAuthenticationFailed = async context =>
                {
                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger(typeof(AuthentificationWindows))
                        .LogWarning(context.Exception, "Échec de la vérification Kerberos");
                    await RefusWindows.EchecKerberos.EcrireAsync(context.Response);
                    context.HandleResponse();
                }
            };
        });
    }

    /// <summary>Requête traitée par la session Windows (et non par le JWT).</summary>
    public static bool EstModeWindows(HttpContext contexte) =>
        ChoisirSchema(contexte.Request, contexte.RequestServices.GetRequiredService<AuthWindowsSettings>().Active) == Schema;

    internal static string ChoisirSchema(HttpRequest requete, bool windowsActif)
    {
        if (requete.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return JwtBearerDefaults.AuthenticationScheme;

        return windowsActif && string.Equals(requete.Headers[EnTeteMode], ModeWindows, StringComparison.OrdinalIgnoreCase)
            ? Schema
            : JwtBearerDefaults.AuthenticationScheme;
    }

    /// <summary>
    /// À placer avant UseAuthentication : coupe une poignée de main NTLM dès son premier message, avant que le
    /// gestionnaire Negotiate n'y réponde. AuthWindowsService revérifie ensuite le protocole réellement utilisé.
    /// </summary>
    public static IApplicationBuilder UtiliserRefusNtlm(this IApplicationBuilder app)
    {
        var settings = app.ApplicationServices.GetRequiredService<AuthWindowsSettings>();
        if (!settings.Active || settings.AutoriserNtlm)
            return app;

        return app.Use((context, next) =>
            ProtocoleWindows.EstNtlm(context.Request.Headers.Authorization)
                ? RefusWindows.Protocole.EcrireAsync(context.Response)
                : next());
    }
}
