using System.Net;
using System.Text.Json;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Tests.Autorisation;

/// <summary>Écran « Profils et droits » : créer un rôle, l'attribuer, le renommer, le supprimer.</summary>
public sealed class RolesTests : IDisposable
{
    private const string Admin = @"SOPAL\jean.dupont|Kerberos";
    private const string Employe = @"SOPAL\op|Kerberos";
    private const string Routes = "/api/droits/roles";

    private readonly ApiDeTest _api = new();
    private readonly Guid _employe;

    public RolesTests()
    {
        _api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        _employe = _api.Compte("2", @"SOPAL\op", RolesApp.Operateur).Id;
    }

    public void Dispose() => _api.Dispose();

    private Task<HttpResponseMessage> Creer(string? nom, params string[] droits) =>
        _api.Windows(Routes, Admin, HttpMethod.Post, new { label = nom, rights = droits });

    private async Task<string> CreerRole(string nom, params string[] droits)
    {
        var reponse = await Creer(nom, droits);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString()!;
    }

    /// <summary>Directement en base : fermer les sessions est une mise à jour groupée, que la base en mémoire n'exécute pas.</summary>
    private void Attribuer(string role)
    {
        _api.Modifier(_employe, role);
        _api.Horloge.Avancer(TimeSpan.FromSeconds(31));
    }

    private Task<HttpResponseMessage> Supprimer(string role) => _api.Windows($"{Routes}/{role}", Admin, HttpMethod.Delete);

    [Fact]
    public async Task RoleCree_PuisAttribue_DonneSesDroitsEtSeulementEux()
    {
        var code = await CreerRole("  Chef  d'équipe ", Droits.Magasin.Preparation);
        Assert.Equal("CHEF_D_EQUIPE", code);

        Attribuer(code);

        Assert.Equal(HttpStatusCode.OK, (await _api.Windows("/api/magasinier/demandes", Employe)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.Windows("/api/Operateur/postes", Employe)).StatusCode);
        var miens = JsonDocument.Parse(await (await _api.Windows("/api/droits/miens", Employe)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Chef d'équipe", miens.GetProperty("nomRole").GetString());
        Assert.Equal((code, "INSERT", "1"), _api.Base(bd => bd.AuditLogs.Where(a => a.TableName == "AppRole").ToList()).Select(a => (a.EntityId, a.Action, a.UserId)).Single());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  x ")]
    [InlineData("--- ---")]
    [InlineData("رئيس الفريق")]
    [InlineData("operateur")]     // même nom que « OPERATEUR », aux majuscules près
    public async Task Creation_NomInvalideOuDejaPris_Refusee(string? nom) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Creer(nom)).StatusCode);

    [Fact]
    public async Task Creation_DroitInconnu_Refusee() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Creer("Chef d'équipe", "DROIT.INCONNU")).StatusCode);

    [Fact]
    public async Task Renommer_GardeLeCodeEtLesDroits()
    {
        var code = await CreerRole("Chef d'équipe", Droits.Execution.Operer);

        var reponse = await _api.Windows($"{Routes}/{code}", Admin, HttpMethod.Put, new { label = "Chef d'atelier", rights = new[] { Droits.Execution.Operer } });

        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        Assert.Equal("Chef d'atelier", _api.Base(bd => bd.AppRoles.Single(r => r.Code == code).Label));
        Assert.Single(_api.Base(bd => bd.RoleDroits.Where(d => d.Role.Code == code).ToList()));
    }

    [Fact]
    public async Task Suppression_RefuseeTantQueLeRoleEstAttribue_PuisLeNomEstLibre()
    {
        var code = await CreerRole("Chef d'équipe", Droits.Execution.Operer);
        Attribuer(code);
        Assert.Equal(HttpStatusCode.BadRequest, (await Supprimer(code)).StatusCode);

        Attribuer(RolesApp.Operateur);
        Assert.Equal(HttpStatusCode.NoContent, (await Supprimer(code)).StatusCode);

        Assert.DoesNotContain(code, await (await _api.Windows("/api/admin/roles", Admin)).Content.ReadAsStringAsync());
        Assert.Equal($"{code}_2", await CreerRole("Chef d'équipe"));
    }

    // ───────────── Gestion des accès ─────────────

    private static readonly string[] SansGestion = Droits.Tous.Except(Droits.GestionDesAcces).ToArray();

    private Task<HttpResponseMessage> Modifier(string identite, string role, IEnumerable<string> droits) =>
        _api.Windows($"{Routes}/{role}", identite, HttpMethod.Put, new { rights = droits });

    /// <summary>Le profil administrateur n'a rien de particulier : il perd ses droits dès qu'un autre utilisateur gère les accès.</summary>
    [Fact]
    public async Task Administrateur_SeLimite_DesQuUnAutreProfilGereLesAcces()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Modifier(Admin, RolesApp.Admin, SansGestion)).StatusCode);

        var super = await CreerRole("Superadmin", Droits.Tous.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await Modifier(Admin, RolesApp.Admin, SansGestion)).StatusCode);   // encore attribué à personne

        Attribuer(super);
        Assert.Equal(HttpStatusCode.OK, (await Modifier(Employe, RolesApp.Admin, SansGestion)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.Windows(Routes, Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Modifier(Employe, super, SansGestion)).StatusCode);           // devenu le dernier
    }

    /// <summary>Un administrateur limité ne passe pas par le superadmin, ni par un nouveau profil, pour récupérer ce qu'il n'a pas.</summary>
    [Fact]
    public async Task AdministrateurLimite_NeToucheNiAuSuperadminNiAuxDroitsQuIlNAPas()
    {
        var super = await CreerRole("Superadmin", Droits.Tous.ToArray());
        Attribuer(super);
        string[] limite = { Droits.Utilisateurs.Consulter, Droits.Utilisateurs.Creer, Droits.Utilisateurs.Modifier, Droits.Utilisateurs.Supprimer,
            Droits.RolesEtDroits.Consulter, Droits.RolesEtDroits.Creer, Droits.RolesEtDroits.Modifier };
        Assert.Equal(HttpStatusCode.OK, (await Modifier(Employe, RolesApp.Admin, limite)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await Modifier(Admin, super, SansGestion)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Modifier(Admin, RolesApp.Admin, Droits.Tous)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Creer("Autre", Droits.RolesEtDroits.Supprimer)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.Windows("/api/admin/users/2/role", Admin, HttpMethod.Put, new { role = RolesApp.Operateur })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _api.Windows("/api/admin/users/2/disabled", Admin, HttpMethod.Put, new { isDisabled = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Modifier(Admin, RolesApp.Operateur, new[] { Droits.Magasin.Preparation })).StatusCode);
    }

    [Fact]
    public async Task Suppression_RoleDOrigine_Refusee() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Supprimer(RolesApp.Magasinier)).StatusCode);
}
