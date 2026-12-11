using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using SopalTrace.Api.Autorisation;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Api.Tests.Autorisation;

/// <summary>Droits par rôle : scripts SQL, protection de chaque route, effet immédiat d'une modification.</summary>
public class DroitsTests
{
    private const string Kerberos = @"SOPAL\jean.dupont|Kerberos";

    // ───────────── Scripts SQL et code ─────────────

    [Fact]
    public void Scripts_ContiennentExactementLesDroitsDuCode()
    {
        Assert.Equal(Droits.Tous, DroitsDesScripts.Installation.Droits.Select(d => d.Code));
        // Codes seulement : une migration plus récente peut changer un libellé.
        Assert.Equal(DroitsDesScripts.Installation.Modules.Select(m => m.Code), 
            DroitsDesScripts.ParAction.Modules.Concat(DroitsDesScripts.Ajouts.SelectMany(a => a.Modules)).Select(m => m.Code));
        Assert.Equal(DroitsDesScripts.Installation.Droits.Select(d => (d.Module, d.Code)).Order(),
            DroitsDesScripts.ParAction.Droits.Concat(DroitsDesScripts.Ajouts.SelectMany(a => a.Droits)).Select(d => (d.Module, d.Code)).Order());
    }

    /// <summary>Une base migrée et une base neuve donnent les mêmes droits de départ.</summary>
    [Fact]
    public void Migrations_DonnentLesMemesDroitsQuUneBaseNeuve()
    {
        var correspondances = DroitsDesScripts.ParAction.Correspondances.ToLookup(c => c.Ancien, c => c.Nouveau);
        Assert.All(DroitsDesScripts.ParRole.Droits, d => Assert.True(correspondances.Contains(d.Code), d.Code));

        var migres = DroitsDesScripts.ParRole.Coches.Where(c => c.Role != RolesApp.Admin)
            .SelectMany(c => correspondances[c.Droit].Select(n => (c.Role, n)))
            .Concat(DroitsDesScripts.ParAction.Droits.Select(d => (RolesApp.Admin, d.Code)))
            .Concat(DroitsDesScripts.Ajouts.SelectMany(a => a.Coches));

        Assert.Equal(DroitsDesScripts.Installation.Coches.Order(), migres.Order());
    }

    [Fact]
    public void ConsultationDe_EstLeDroitDeVoirCeQuOnModifie()
    {
        Assert.Equal(Droits.PlansFabrication.Consulter, Droits.ConsultationDe(Droits.PlansFabrication.Supprimer));
        Assert.Equal(Droits.Documents.Consulter, Droits.ConsultationDe(Droits.VerifMachine.Modifier));
        Assert.Null(Droits.ConsultationDe(Droits.PlansFabrication.Consulter));
        Assert.Null(Droits.ConsultationDe(Droits.Execution.Operer));
    }

    // ───────────── Routes ─────────────

    /// <summary>
    /// acces-par-route.txt : accès attendus avec les droits de départ. Une différence est un accès gagné ou perdu : la
    /// vérifier avant de corriger le fichier. Nouvelle route : ajouter sa ligne.
    /// </summary>
    [Fact]
    public async Task DroitsDeDepart_DonnentLesAccesAttendus()
    {
        using var api = new ApiDeTest();
        var attendu = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Autorisation", "acces-par-route.txt"));

        var obtenu = await AccesParRoute.LireAsync(api);

        Assert.Equal(Array.Empty<string>(), obtenu.Except(attendu));
        Assert.Equal(Array.Empty<string>(), attendu.Except(obtenu));
    }

    /// <summary>Aucune route oubliée : ni sans protection, ni protégée par un rôle écrit dans le code.</summary>
    [Fact]
    public void Routes_ToutesProtegees_SansRoleDansLeCode()
    {
        using var api = new ApiDeTest();
        foreach (var route in AccesParRoute.Routes(api))
        {
            var protections = route.Metadata.GetOrderedMetadata<IAuthorizeData>();
            Assert.True(protections.Count > 0 || route.Metadata.GetMetadata<IAllowAnonymous>() != null
                || route.RoutePattern.RawText!.StartsWith("api/Auth/"), $"Route sans protection : {AccesParRoute.Nom(route)}");
            Assert.All(protections, p => Assert.Null(p.Roles));
        }
    }

    // ───────────── Écran « Profils et droits » ─────────────

    private static async Task<JsonElement> Json(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement;
    }

    private static Task<HttpResponseMessage> Enregistrer(ApiDeTest api, string role, IEnumerable<string> droits, IEnumerable<string>? affiches = null) =>
        api.Windows($"/api/droits/roles/{role}", Kerberos, HttpMethod.Put, new { rights = droits, displayedRights = affiches });

    private static List<string> DroitsDe(ApiDeTest api, string role) =>
        api.Base(bd => bd.RoleDroits.Where(d => d.Role.Code == role).Select(d => d.Droit.Code).ToList());

    [Fact]
    public async Task Modification_SAppliqueAussitot_EtEstTracee()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        api.Compte("2", @"SOPAL\op", RolesApp.Operateur);
        const string operateur = @"SOPAL\op|Kerberos";
        const string demandes = "/api/magasinier/demandes";
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Windows(demandes, operateur)).StatusCode);

        var reponse = await Json(await Enregistrer(api, RolesApp.Operateur, new[] { Droits.Magasin.Preparation }, new[] { Droits.Execution.Operer }));

        Assert.Equal(Droits.Magasin.Preparation, Assert.Single(reponse.GetProperty("rights").EnumerateArray()).GetString());
        Assert.Equal(HttpStatusCode.OK, (await api.Windows(demandes, operateur)).StatusCode);       // droit ajouté
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Windows("/api/Operateur/postes", operateur)).StatusCode);   // droit retiré
        var trace = Assert.Single(api.Base(bd => bd.AuditLogs.Where(a => a.TableName == "RoleDroit").ToList()));
        Assert.Equal((RolesApp.Operateur, "1"), (trace.EntityId, trace.UserId));
        Assert.Contains(Droits.Magasin.Preparation, trace.Changes);
        Assert.Contains(Droits.Execution.Operer, trace.Changes);
    }

    [Fact]
    public async Task MesDroits_SontCeuxDuRole()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Magasinier);

        var corps = await Json(await api.Windows("/api/droits/miens", Kerberos));

        Assert.Equal(RolesApp.Magasinier, corps.GetProperty("role").GetString());
        Assert.Equal(RolesApp.Magasinier, corps.GetProperty("nomRole").GetString());
        Assert.Equal(new[] { Droits.Magasin.Expedition, Droits.Magasin.Preparation }, corps.GetProperty("droits").EnumerateArray().Select(d => d.GetString()));
    }

    [Fact]
    public async Task Administrateur_NePeutPasPerdreLaGestionDesDroits()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        var avant = DroitsDe(api, RolesApp.Admin);

        var reponse = await Enregistrer(api, RolesApp.Admin, avant.Where(d => d != Droits.RolesEtDroits.Modifier));

        Assert.Equal(HttpStatusCode.BadRequest, reponse.StatusCode);
        Assert.Equal(avant.Count, DroitsDe(api, RolesApp.Admin).Count);
    }

    [Fact]
    public async Task Modification_Refusee_SiUnAutreAdministrateurAModifieEntreTemps()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);

        // À l'écran, l'opérateur n'avait aucun droit ; en base il en a un.
        var reponse = await Enregistrer(api, RolesApp.Operateur, Array.Empty<string>(), affiches: Array.Empty<string>());

        Assert.Equal(HttpStatusCode.Conflict, reponse.StatusCode);
        Assert.Single(DroitsDe(api, RolesApp.Operateur));
    }

    [Theory]
    [InlineData("ROLE_INCONNU", Droits.Execution.Operer, HttpStatusCode.NotFound)]
    [InlineData(RolesApp.Operateur, "DROIT.INCONNU", HttpStatusCode.BadRequest)]
    public async Task Modification_RoleOuDroitInconnu_Refusee(string role, string droit, HttpStatusCode attendu)
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);

        Assert.Equal(attendu, (await Enregistrer(api, role, new[] { droit })).StatusCode);
    }

    // ───────────── Contrôles faits à l'intérieur des actions ─────────────

    /// <summary>Droits de départ : le responsable DI ne change que les statuts de la fabrication ; le superviseur, tous.</summary>
    [Theory]
    [InlineData(RolesApp.ResponsableDI, "FAB", false)]
    [InlineData(RolesApp.ResponsableDI, "ASS", true)]
    [InlineData(RolesApp.SuperviseurQualite, "FAB", false)]
    [InlineData(RolesApp.SuperviseurQualite, "ASS", false)]
    [InlineData(RolesApp.Admin, "ASS", false)]
    [InlineData(RolesApp.ResponsableQualite, "FAB", true)]
    public async Task Statut_SelonLaCategorie(string role, string categorie, bool refuse)
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", role);

        // Statut volontairement invalide : 400 prouve que le contrôle du droit est passé.
        var reponse = await api.Windows($"/api/hub/plans/{categorie}/{Guid.NewGuid()}/statut?statut=X", Kerberos, HttpMethod.Put);

        Assert.Equal(refuse ? HttpStatusCode.Forbidden : HttpStatusCode.BadRequest, reponse.StatusCode);
    }

    /// <summary>Rôle opérateur avec seulement ces droits ; un document de ce type et de ce statut est en base.</summary>
    private static (ApiDeTest Api, Guid Document) AvecDroits(string type, string statut, params string[] droits)
    {
        var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Operateur);
        var id = Guid.NewGuid();
        api.Base(bd =>
        {
            var role = bd.AppRoles.Single(r => r.Code == RolesApp.Operateur);
            bd.RoleDroits.RemoveRange(bd.RoleDroits.Where(d => d.RoleId == role.Id));
            bd.RoleDroits.AddRange(bd.Droits.Where(d => droits.Contains(d.Code)).Select(d => new RoleDroit { RoleId = role.Id, DroitId = d.Id }));
            bd.DocumentEntetes.Add(new DocumentEntete { Id = id, TypeDocumentCode = type, Statut = statut, Nom = "x", Portee = "GENERIQUE", CreePar = "1" });
            return bd.SaveChanges();
        });
        return (api, id);
    }

    /// <summary>
    /// Chaque action a son droit. Le type lu en base l'emporte sur celui de l'adresse : le droit d'archiver un plan
    /// d'assemblage ne doit pas archiver un plan de fabrication.
    /// </summary>
    [Theory]
    [InlineData(TypesDocument.PlanFabrication, "ACTIF", "ARCHIVE", Droits.PlansFabrication.Archiver, true)]
    [InlineData(TypesDocument.PlanFabrication, "ACTIF", "ARCHIVE", Droits.PlansFabrication.Modifier, false)]
    [InlineData(TypesDocument.PlanFabrication, "ACTIF", "ARCHIVE", Droits.PlansControle.Archiver, false)]
    [InlineData(TypesDocument.PlanFabrication, "BROUILLON", "ACTIF", Droits.PlansFabrication.Creer, true)]
    [InlineData(TypesDocument.PlanFabrication, "ARCHIVE", "ACTIF", Droits.PlansFabrication.Creer, false)]
    [InlineData(TypesDocument.VerifMachine, "ACTIF", "ARCHIVE", Droits.VerifMachine.Archiver, true)]
    [InlineData(TypesDocument.VerifMachine, "ACTIF", "ARCHIVE", Droits.Echantillonnage.Archiver, false)]
    public async Task Statut_SelonLeDocument(string type, string statut, string nouveau, string droit, bool accepte)
    {
        var (api, id) = AvecDroits(type, statut, droit, Droits.Documents.Consulter);
        using (api)
        {
            var reponse = await api.Windows($"/api/hub/plans/ASS/{id}/statut?statut={nouveau}", Kerberos, HttpMethod.Put);
            Assert.Equal(accepte ? HttpStatusCode.OK : HttpStatusCode.Forbidden, reponse.StatusCode);
        }
    }

    [Theory]
    [InlineData(Droits.PlansFabrication.Supprimer, true)]
    [InlineData(Droits.PlansFabrication.Archiver, false)]
    public async Task Suppression_ASonPropreDroit(string droit, bool accepte)
    {
        var (api, id) = AvecDroits(TypesDocument.PlanFabrication, "BROUILLON", droit, Droits.Documents.Consulter);
        using (api)
        {
            var reponse = await api.Windows($"/api/hub/plans/FAB/{id}", Kerberos, HttpMethod.Delete);
            Assert.Equal(accepte ? HttpStatusCode.OK : HttpStatusCode.Forbidden, reponse.StatusCode);
        }
    }

    /// <summary>« Créer » termine un brouillon mais ne touche pas à un plan actif.</summary>
    [Theory]
    [InlineData("BROUILLON", Droits.PlansFabrication.Creer, false)]
    [InlineData("ACTIF", Droits.PlansFabrication.Creer, true)]
    [InlineData("ACTIF", Droits.PlansFabrication.Modifier, false)]
    public async Task EnregistrerUnPlan_BrouillonOuActif(string statut, string droit, bool refuse)
    {
        var (api, id) = AvecDroits(TypesDocument.PlanFabrication, statut, droit, Droits.PlansFabrication.Consulter);
        using (api)
        {
            var reponse = await api.Windows($"/api/PlanFabrication/{id}", Kerberos, HttpMethod.Put, new { nom = "x", sections = Array.Empty<object>() });
            Assert.Equal(refuse, reponse.StatusCode == HttpStatusCode.Forbidden);
        }
    }

    /// <summary>L'écran enregistre une nouvelle version par la route de création : « modifier » ne crée pas le premier modèle.</summary>
    [Fact]
    public async Task PremierModeleDeFabrication_DemandeLeDroitDeCreer()
    {
        var (api, _) = AvecDroits(TypesDocument.VerifMachine, "ACTIF", Droits.ModelesFabrication.Modifier, Droits.ModelesFabrication.Consulter);
        using (api)
        {
            var reponse = await api.Windows("/api/ModeleFabrication", Kerberos, HttpMethod.Post,
                new { code = "X", libelle = "x", typeRobinetCode = "T", natureComposantCode = "N", operationCode = "O", familleProduitCode = "F" });
            Assert.Equal(HttpStatusCode.Forbidden, reponse.StatusCode);
        }
    }
}
