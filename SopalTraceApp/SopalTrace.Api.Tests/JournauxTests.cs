using System.Net;
using System.Text.Json;
using Sopal.Audit;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Api.Tests;

/// <summary>Écran « Journaux » : le module Sopal.Audit branché sur la vraie API.</summary>
public class JournauxTests
{
    private const string Admin = @"SOPAL\jean.dupont|Kerberos";
    private const string Operateur = @"SOPAL\op|Kerberos";

    private static async Task<JsonElement> Json(HttpResponseMessage reponse)
    {
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task UneAction_SeLitAvecSonAuteurSaFonctionEtSesChamps()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        api.Base(bd => { bd.Add(new Employe { Matricule = "2", Nom = "Employé 2", CompteWindows = @"SOPAL\op", Actif = true }); return bd.SaveChanges(); });
        Assert.Equal(HttpStatusCode.OK, (await api.Windows("/api/admin/users/2/account", Admin, HttpMethod.Post, new { role = RolesApp.Magasinier })).StatusCode);

        var page = await Json(await api.Windows("/api/journaux/modifications?objet=UtilisateursApp&action=INSERT&utilisateur=1", Admin));
        var operation = Assert.Single(page.GetProperty("lignes").EnumerateArray());
        Assert.Equal(("Employé 1", "Utilisateur", "Employé 2 (2)"),
            (operation.GetProperty("utilisateur").GetString(), operation.GetProperty("objet").GetString(), operation.GetProperty("nom").GetString()));
        Assert.StartsWith("Utilisateurs : Créer", operation.GetProperty("fonction").GetString());

        var detail = await Json(await api.Windows($"/api/journaux/modifications/{operation.GetProperty("id")}", Admin));
        var profil = detail.GetProperty("lignes")[0].GetProperty("champs").EnumerateArray().Single(c => c.GetProperty("champ").GetString() == "Profil");
        Assert.Equal(RolesApp.Magasinier, profil.GetProperty("apres").GetString());
    }

    [Fact]
    public async Task AccesRefuseEtTelechargement_SontTraces()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        api.Compte("2", @"SOPAL\op", RolesApp.Operateur);

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Windows("/api/journaux/modifications", Operateur)).StatusCode);
        foreach (var journal in new[] { "modifications", "connexions" })
        {
            var classeur = await api.Windows($"/api/journaux/{journal}/export", Admin);
            Assert.Equal("PK", System.Text.Encoding.ASCII.GetString(await classeur.Content.ReadAsByteArrayAsync(), 0, 2));
        }

        var lignes = api.Base(bd => bd.AuditLogs.Where(a => a.Action == ActionsAudit.Refus || a.Action == ActionsAudit.Export).OrderBy(a => a.Id).ToList());
        Assert.Equal(new[] { ("REFUS", "2"), ("EXPORT", "1"), ("EXPORT", "1") }, lignes.Select(l => (l.Action, l.UserId!)));
        Assert.StartsWith("Modifications_", lignes[1].EntityLabel);
    }

    [Fact]
    public async Task Connexions_ParPeriode()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        await api.Windows("/api/droits/miens", Admin);

        var jour = DateTime.Today.ToString("yyyy-MM-dd");
        Assert.NotEqual(0, (await Json(await api.Windows($"/api/journaux/connexions?from={jour}&to={jour}", Admin))).GetProperty("total").GetInt32());
        Assert.Equal(0, (await Json(await api.Windows("/api/journaux/connexions?to=2020-01-01", Admin))).GetProperty("total").GetInt32());
    }
}
