using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SopalTrace.Api.Authentification;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Api.Tests;

/// <summary>Session Windows à chaque requête (sans JWT) à côté du JWT du formulaire.</summary>
public class AuthentificationDeuxModesTests
{
    private const string Profil = "/api/auth/windows";
    private const string Connecte = "/api/test/connecte";
    private const string Admin = "/api/test/admin";
    private const string Kerberos = @"SOPAL\jean.dupont|Kerberos";

    private static async Task<string?> CodeRefus(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
        Assert.Empty(reponse.Headers.WwwAuthenticate);
        return JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
    }

    private static void EnTeteBearer(HttpRequestMessage requete, string jeton) =>
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

    // ───────────── Mode Windows ─────────────

    [Theory]
    [InlineData(@"SOPAL\Jean.Dupont|Kerberos")]
    [InlineData("jean.dupont@SOPAL.BIZ|Kerberos")]
    public async Task Windows_Autorise_ChaqueRequetePorteLeRoleSopalTrace(string identite)
    {
        using var api = new ApiDeTest();
        var user = api.Compte("26119", @"SOPAL\jean.dupont");

        // Prouve que la transformation s'exécute dans le vrai pipeline, sans appeler d'abord le test d'entrée.
        var reponse = await api.Windows(Connecte, identite);

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal($"{user.Id}|26119|{RolesApp.Operateur}", await reponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Windows_TestDEntree_RenvoieLeProfil_SansJetonNiCookie()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");

        var reponse = await api.Windows(Profil, Kerberos);

        var corps = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("26119", corps.GetProperty("matricule").GetString());
        Assert.Equal(RolesApp.Operateur, corps.GetProperty("roleApp").GetString());
        Assert.Equal(@"SOPAL\jean.dupont", corps.GetProperty("compteWindows").GetString());
        Assert.False(corps.TryGetProperty("token", out _));
        Assert.False(reponse.Headers.Contains("Set-Cookie"));
        Assert.Equal(0, api.Base(bd => bd.RefreshTokens.Count()));
    }

    [Theory]
    [InlineData(Profil)]
    [InlineData(Connecte)]
    public async Task Windows_SansTicket_DemandeNegotiate(string url)
    {
        using var api = new ApiDeTest();

        var reponse = await api.Windows(url, null);

        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        Assert.Equal("Negotiate", reponse.Headers.WwwAuthenticate.ToString());
    }

    [Theory]
    [InlineData(Profil)]
    [InlineData(Connecte)]      // [Authorize] sans rôle : être reconnu par Windows ne suffit pas
    [InlineData(Admin)]
    public async Task Windows_SansAcces_EstRefusePartout(string url)
    {
        using var api = new ApiDeTest();

        Assert.Equal(CodesConnexionWindows.CompteNonAssocie, await CodeRefus(await api.Windows(url, Kerberos)));
    }

    [Fact]
    public async Task Windows_EmployeInactif_EstRefuse()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont", actif: false);

        Assert.Equal(CodesConnexionWindows.CompteDesactive, await CodeRefus(await api.Windows(Connecte, Kerberos)));
    }

    [Theory]
    [InlineData(@"AUTRE\jean.dupont|Kerberos", CodesConnexionWindows.DomaineNonAutorise)]
    [InlineData(@"SOPAL\jean.dupont|NTLM", CodesConnexionWindows.ProtocoleRefuse)]
    [InlineData(@"SOPAL\jean.dupont|Negotiate", CodesConnexionWindows.ProtocoleRefuse)]     // IIS sans preuve de Kerberos
    [InlineData("expire", CodesConnexionWindows.EchecKerberos)]
    public async Task Windows_TicketRefuse(string identite, string code)
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");

        Assert.Equal(code, await CodeRefus(await api.Windows(Profil, identite)));
    }

    [Fact]
    public async Task Windows_NtlmAccepteSeulementSiAutorise()
    {
        using var api = new ApiDeTest { AutoriserNtlm = true };
        api.Compte("26119", @"SOPAL\jean.dupont");

        Assert.Equal(HttpStatusCode.OK, (await api.Windows(Connecte, @"SOPAL\jean.dupont|NTLM")).StatusCode);
    }

    [Fact]
    public async Task Windows_GroupeAdNommeAdmin_NeDonneAucunDroit()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");      // opérateur, mais membre d'un groupe Windows « ADMIN »

        var reponse = await api.Windows(Admin, Kerberos);

        Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
        Assert.Empty(await reponse.Content.ReadAsStringAsync());    // simple manque de droits : pas de code de refus Windows
    }

    [Fact]
    public async Task Windows_RoleChangeEnBase_AppliqueEnTrenteSecondes()
    {
        using var api = new ApiDeTest();
        var user = api.Compte("26119", @"SOPAL\jean.dupont", RolesApp.Admin);
        Assert.Equal(HttpStatusCode.OK, (await api.Windows(Admin, Kerberos)).StatusCode);

        api.Modifier(user.Id, role: RolesApp.Operateur);
        api.Horloge.Avancer(TimeSpan.FromSeconds(31));

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Windows(Admin, Kerberos)).StatusCode);
    }

    [Fact]
    public async Task Windows_CompteDesactiveParLAdministrateur_AppliqueAussitot()
    {
        using var api = new ApiDeTest();
        var user = api.Compte("26119", @"SOPAL\jean.dupont");
        Assert.Equal(HttpStatusCode.OK, (await api.Windows(Connecte, Kerberos)).StatusCode);

        api.Modifier(user.Id, statut: AccountStates.Disabled);
        using (var portee = api.Services.CreateScope())
            portee.ServiceProvider.GetRequiredService<IUserSessionValidator>().Invalidate(user.Id);

        Assert.Equal(CodesConnexionWindows.CompteDesactive, await CodeRefus(await api.Windows(Connecte, Kerberos)));
    }

    [Fact]
    public async Task Windows_Journal_UneLigneParSession_EtNonParRequete()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.Windows(Connecte, Kerberos)));
        // Activité continue pendant plus de 30 minutes : toujours la même session.
        for (var i = 0; i < 4; i++)
        {
            api.Horloge.Avancer(TimeSpan.FromMinutes(20));
            await api.Windows(Connecte, Kerberos);
        }
        Assert.Equal(new[] { "CONNEXION_WINDOWS 26119" }, api.Journal());

        api.Horloge.Avancer(TimeSpan.FromMinutes(31));
        await api.Windows(Connecte, Kerberos);
        Assert.Equal(2, api.Journal().Count);
    }

    [Fact]
    public async Task Windows_PrefixeIis_MemesRoutes()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");

        Assert.Equal(HttpStatusCode.OK, (await api.Windows("/win" + Connecte, Kerberos)).StatusCode);
    }

    [Fact]
    public async Task Windows_Desactive_404_EtEnTeteIgnore()
    {
        using var api = new ApiDeTest { WindowsActif = false };

        Assert.Equal(HttpStatusCode.NotFound, (await api.Windows(Profil, Kerberos)).StatusCode);
        var reponse = await api.Windows(Connecte, Kerberos);
        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        Assert.Equal("Bearer", reponse.Headers.WwwAuthenticate.ToString());
    }

    // ───────────── Mode formulaire ─────────────

    private static string Jeton(ApiDeTest api, UtilisateursApp user, bool expire = false)
    {
        if (!expire)
        {
            using var portee = api.Services.CreateScope();
            return portee.ServiceProvider.GetRequiredService<ISecurityService>()
                .GenerateJwtToken(user.Id.ToString(), user.Employe.Matricule, user.Role!.Code, user.SecurityStamp);
        }
        var cle = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiDeTest.CleJwt));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("SopalTraceApi", "SopalTraceVueJs",
            new[] { new Claim("sub", user.Id.ToString()) }, expires: DateTime.UtcNow.AddMinutes(-5),
            signingCredentials: new SigningCredentials(cle, SecurityAlgorithms.HmacSha256)));
    }

    [Fact]
    public async Task Formulaire_JetonValide_Inchange()
    {
        using var api = new ApiDeTest();
        var user = api.Compte("88894", null);
        var jeton = Jeton(api, user);

        var reponse = await api.Envoyer(Connecte, r => EnTeteBearer(r, jeton));

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal($"{user.Id}|88894|{RolesApp.Operateur}", await reponse.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Formulaire_401_NeProposeJamaisNegotiate(bool jetonExpire)
    {
        using var api = new ApiDeTest();
        var jeton = Jeton(api, api.Compte("88894", null), expire: true);

        var reponse = await api.Envoyer(Connecte, r => { if (jetonExpire) EnTeteBearer(r, jeton); });

        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
        Assert.StartsWith("Bearer", reponse.Headers.WwwAuthenticate.ToString());
        Assert.DoesNotContain("Negotiate", reponse.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task IdentiteWindowsSansEnTeteDeMode_EstIgnoree()
    {
        using var api = new ApiDeTest();
        api.Compte("26119", @"SOPAL\jean.dupont");

        // Requête forgée par un autre site : le navigateur joint l'identité Windows, mais pas X-Auth-Mode.
        var reponse = await api.Envoyer(Connecte, r => r.Headers.Add("X-Test-Windows", Kerberos));

        Assert.Equal(HttpStatusCode.Unauthorized, reponse.StatusCode);
    }

    // ───────────── Choix du schéma et protocole réel ─────────────

    [Theory]
    [InlineData("Bearer x", "windows", true, "Bearer")]
    [InlineData(null, "windows", true, "Negotiate")]
    [InlineData("Negotiate YII=", "windows", true, "Negotiate")]
    [InlineData("Negotiate YII=", null, true, "Bearer")]
    [InlineData(null, null, true, "Bearer")]
    [InlineData(null, "windows", false, "Bearer")]
    public void ChoixDuSchema(string? autorisation, string? mode, bool actif, string attendu)
    {
        var requete = new DefaultHttpContext().Request;
        if (autorisation != null) requete.Headers.Authorization = autorisation;
        if (mode != null) requete.Headers[AuthentificationWindows.EnTeteMode] = mode;

        Assert.Equal(attendu, AuthentificationWindows.ChoisirSchema(requete, actif));
    }

    private static readonly byte[] OidKerberos = { 0x06, 0x09, 0x2A, 0x86, 0x48, 0x86, 0xF7, 0x12, 0x01, 0x02, 0x02 };

    public static TheoryData<string, string?, string?> Protocoles => new()
    {
        { "Kerberos", null, "Kerberos" },
        { "NTLM", null, "NTLM" },
        { "Negotiate", null, null },
        { "Negotiate", "Negotiate pas-du-base64", null },
        { "Negotiate", "Negotiate " + Convert.ToBase64String(OidKerberos), "Kerberos" },
        { "Negotiate", "Negotiate " + Convert.ToBase64String("NTLMSSP\0..."u8.ToArray()), "NTLM" },
        // SPNEGO qui cite Kerberos mais transporte un message NTLM
        { "Negotiate", "Negotiate " + Convert.ToBase64String(OidKerberos.Concat("NTLMSSP\0"u8.ToArray()).ToArray()), "NTLM" }
    };

    [Theory]
    [MemberData(nameof(Protocoles))]
    public void ProtocoleReel(string annonce, string? autorisation, string? attendu) =>
        Assert.Equal(attendu, ProtocoleWindows.Determiner(annonce, autorisation));
}
