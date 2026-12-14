using System.Security.Claims;
using System.Security.Principal;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SopalTrace.Api.Autorisation;
using SopalTrace.Api.Tests.Autorisation;
using SopalTrace.Application.Tests.Services;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;
using SopalTrace.Infrastructure.Data.Interceptors;
using Sopal.Audit;

namespace SopalTrace.Api.Tests;

/// <summary>
/// Vraie API (Program.cs, pipeline complet, vrais services) sur une base en mémoire, en environnement Production. Seule la
/// poignée de main Windows est simulée : l'en-tête X-Test-Windows (« SOPAL\x|Kerberos ») remplace le ticket du navigateur.
/// </summary>
public sealed class ApiDeTest : WebApplicationFactory<Program>
{
    public const string CleJwt = "cle-de-test-de-plus-de-trente-deux-caracteres";

    private readonly string _base = Guid.NewGuid().ToString();
    public HorlogeCache Horloge { get; } = new();
    public bool WindowsActif { get; init; } = true;
    public bool AutoriserNtlm { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:SopalTraceConnection", "Server=inutilisee;Database=x");
        builder.UseSetting("Jwt:Secret", CleJwt);
        builder.UseSetting("Auth:Windows:Active", WindowsActif.ToString());
        builder.UseSetting("Auth:Windows:AutoriserNtlm", AutoriserNtlm.ToString());
        builder.UseSetting("Auth:Windows:Domaines:0", "SOPAL");
        builder.UseSetting("Auth:Windows:Domaines:1", "SOPAL.BIZ");
        builder.UseSetting("Auth:RequetesParMinute", "1000");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IHostedService>();
            services.RemoveAll<DbContextOptions<SopalTraceDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SopalTraceDbContext>>();
            services.AddDbContext<SopalTraceDbContext>((sp, o) => RowVersionEnMemoire.Activer((DbContextOptionsBuilder<SopalTraceDbContext>)o)
                .UseInMemoryDatabase(_base).AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>()).AddAudit(sp));
            // Pas de vrai SQL Server : l'écran Performance ne lance aucun contrôle de santé.
            services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Clear());
            services.Configure<MemoryCacheOptions>(o => o.Clock = Horloge);
            services.AddControllers().AddApplicationPart(typeof(RoutesDeTestController).Assembly);
            if (WindowsActif)
                services.PostConfigure<AuthenticationOptions>(o => o.SchemeMap["Negotiate"].HandlerType = typeof(FauxNegotiate));
        });
    }

    /// <summary>Profils et droits du script d'installation.</summary>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var hote = base.CreateHost(builder);
        using var portee = hote.Services.CreateScope();
        DroitsDesScripts.Installation.Inserer(portee.ServiceProvider.GetRequiredService<SopalTraceDbContext>());
        return hote;
    }

    public T Base<T>(Func<SopalTraceDbContext, T> action)
    {
        using var portee = Services.CreateScope();
        return action(portee.ServiceProvider.GetRequiredService<SopalTraceDbContext>());
    }

    public UtilisateursApp Compte(string matricule, string? compteWindows, string role = RolesApp.Operateur,
        string statut = AccountStates.Active, bool actif = true) => Base(bd =>
    {
        var user = new UtilisateursApp
        {
            Id = Guid.NewGuid(), MotDePasseHash = "hash", AccountStatus = statut, SecurityStamp = Guid.NewGuid(), Role = Role(bd, role),
            Employe = new Employe { Matricule = matricule, Nom = "Employé " + matricule, CompteWindows = compteWindows, Actif = actif }
        };
        bd.Add(user);
        bd.SaveChanges();
        return user;
    });

    public void Modifier(Guid id, string? role = null, string? statut = null) => Base(bd =>
    {
        var user = bd.UtilisateursApps.Single(u => u.Id == id);
        if (role != null) user.Role = Role(bd, role);
        if (statut != null) user.AccountStatus = statut;
        return bd.SaveChanges();
    });

    private static AppRole Role(SopalTraceDbContext bd, string code) =>
        bd.AppRoles.FirstOrDefault(r => r.Code == code) ?? new AppRole { Code = code, Label = code, Active = true };

    public List<string> Journal() => Base(bd => bd.JournalConnexions.Select(j => j.Action + " " + j.Matricule).ToList());

    /// <summary>Requête comme l'envoie le front en mode Windows ; identite : « SOPAL\x|Kerberos », ou null (aucun ticket).</summary>
    public Task<HttpResponseMessage> Windows(string url, string? identite, HttpMethod? methode = null, object? corps = null) =>
        Envoyer(url, r =>
        {
            r.Headers.Add("X-Auth-Mode", "windows");
            if (identite != null) r.Headers.Add("X-Test-Windows", identite);
            if (corps != null) r.Content = System.Net.Http.Json.JsonContent.Create(corps);
        }, methode);

    public Task<HttpResponseMessage> Envoyer(string url, Action<HttpRequestMessage>? preparer = null, HttpMethod? methode = null)
    {
        var requete = new HttpRequestMessage(methode ?? HttpMethod.Get, url);
        preparer?.Invoke(requete);
        return CreateClient().SendAsync(requete);
    }
}

/// <summary>Horloge du cache, avancée à la main pour vérifier les délais (30 s, 30 min).</summary>
public sealed class HorlogeCache : Microsoft.Extensions.Internal.ISystemClock
{
    public DateTimeOffset UtcNow { get; private set; } = DateTimeOffset.UtcNow;
    public void Avancer(TimeSpan duree) => UtcNow += duree;
}

/// <summary>Remplace la poignée de main ; l'identité porte aussi un groupe AD nommé comme un rôle de l'application.</summary>
public sealed class FauxNegotiate(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Windows", out var valeur)) return Task.FromResult(AuthenticateResult.NoResult());
        if (valeur == "expire") return Task.FromResult(AuthenticateResult.Fail("Ticket expiré"));
        var morceaux = valeur.ToString().Split('|');
        var identite = new ClaimsIdentity(new GenericIdentity(morceaux[0], morceaux[1]));
        identite.AddClaim(new Claim(identite.RoleClaimType, RolesApp.Admin));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identite), Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Negotiate";
        return Task.CompletedTask;
    }
}

/// <summary>Routes ajoutées à l'API pour les tests : les deux formes de protection utilisées par les vrais contrôleurs.</summary>
[ApiController]
[Route("api/test")]
public class RoutesDeTestController : ControllerBase
{
    [HttpGet("connecte"), Authorize]
    public IActionResult Connecte() => Ok(string.Join("|", User.FindFirstValue(ClaimTypes.NameIdentifier), User.FindFirstValue("matricule"), User.FindFirstValue(ClaimTypes.Role)));

    [HttpGet("admin"), Autoriser(Droits.Utilisateurs.Consulter)]
    public IActionResult Admin() => Ok();
}
