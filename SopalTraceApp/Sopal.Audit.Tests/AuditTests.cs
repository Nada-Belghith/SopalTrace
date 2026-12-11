using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Sopal.Audit.Tests;

public class Plan
{
    public Guid Id { get; set; }
    public string Nom { get; set; } = "";
    public string Statut { get; set; } = "ACTIF";
    public string? Secret { get; set; }
    public string? ModifiePar { get; set; }
    public List<Section> Sections { get; set; } = new();
}

public class Section
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public int Ordre { get; set; }
    public string? Libelle { get; set; }
    public List<Ligne> Lignes { get; set; } = new();
}

public class Ligne
{
    public Guid Id { get; set; }
    public Guid SectionId { get; set; }
    public int Ordre { get; set; }
    public string? Libelle { get; set; }
    public int? MoyenId { get; set; }
    public Moyen? Moyen { get; set; }
}

public class Moyen
{
    public int Id { get; set; }
    public string Libelle { get; set; } = "";
}

public class Compteur { public Guid Id { get; set; } public int Valeur { get; set; } }

public class Bd(DbContextOptions options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modele)
    {
        modele.AddAudit();
        modele.Entity<Plan>().ToTable("Plans");
        modele.Entity<Section>().ToTable("Sections");
        modele.Entity<Ligne>().ToTable("Lignes");
        modele.Entity<Moyen>().ToTable("Moyens");
        modele.Entity<Compteur>().ToTable("Compteurs");
    }
}

internal sealed class Contexte : IContexteAudit, IAnnuaireAudit
{
    public Guid OperationId { get; } = Guid.NewGuid();
    public string? Operation => "PLANS.MODIFIER";
    public string? Utilisateur => "55555";
    public string? AdresseIp => "10.0.0.1";
    public Task<IReadOnlyDictionary<string, string>> UtilisateursAsync(IReadOnlyCollection<string> ids) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string> { ["55555"] = "Jean Dupont" });
    public Task<IReadOnlyList<string>> ChercherUtilisateursAsync(string texte) =>
        Task.FromResult<IReadOnlyList<string>>("Jean Dupont".Contains(texte) ? ["55555"] : []);
    public Task<IReadOnlyDictionary<string, string>> FonctionsAsync() =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string> { ["PLANS.MODIFIER"] = "Plans : Modifier" });
}

/// <summary>Le module seul, sur une petite base qui n'a rien à voir avec SopalTrace.</summary>
public class AuditTests
{
    private readonly string _base = Guid.NewGuid().ToString();
    private readonly OptionsAudit _options = new OptionsAudit().Ignorer<Compteur>().Masquer("Secret").Techniques("ModifiePar")
        .Racine<Plan>(p => p.Nom).RattacherPar("SectionId", "PlanId");

    /// <summary>Une requête : son contexte et son opération.</summary>
    private Bd Ouvrir() => new(new DbContextOptionsBuilder<Bd>().UseInMemoryDatabase(_base).AddInterceptors(new IntercepteurAudit(_options, new Contexte())).Options);

    private List<AuditLog> Journal()
    {
        using var bd = Ouvrir();
        return bd.Set<AuditLog>().OrderBy(a => a.Id).ToList();
    }

    private static JsonElement Json(AuditLog ligne) => JsonDocument.Parse(ligne.Changes).RootElement;

    private static Ligne L(int ordre, string libelle) => new() { Ordre = ordre, Libelle = libelle };

    /// <summary>Plan d'une section, avec ces lignes.</summary>
    private Guid Creer(params Ligne[] lignes)
    {
        using var bd = Ouvrir();
        var plan = new Plan { Nom = "PAS71", Secret = "x", Sections = { new Section { Ordre = 1, Libelle = "Dimensions", Lignes = lignes.ToList() } } };
        bd.Add(plan);
        bd.SaveChanges();
        return plan.Id;
    }

    /// <summary>Efface toutes les sections et toutes les lignes, puis les recrée, comme le font certains écrans.</summary>
    private List<AuditLog> Recreer(Guid id, string libelleSection, params Ligne[] lignes)
    {
        using (var bd = Ouvrir())
        {
            var plan = bd.Set<Plan>().Include(p => p.Sections).ThenInclude(s => s.Lignes).Single(p => p.Id == id);
            bd.RemoveRange(plan.Sections.SelectMany(s => s.Lignes));
            bd.RemoveRange(plan.Sections);
            bd.Add(new Section { PlanId = id, Ordre = 1, Libelle = libelleSection, Lignes = lignes.ToList() });
            bd.SaveChanges();
        }
        return Journal().Skip(1).ToList();
    }

    [Fact]
    public void Creation_UneSeuleLigne_AvecLeNombreDeSesLignes()
    {
        Creer(L(1, "Diamètre"), L(2, "Longueur"));

        var ligne = Assert.Single(Journal());
        Assert.Equal(("Plans", "INSERT", "PAS71", "55555", "10.0.0.1"), (ligne.TableName, ligne.Action, ligne.RootLabel, ligne.UserId, ligne.IpAddress));
        Assert.Equal(1, Json(ligne).GetProperty("_contenu").GetProperty("Sections").GetInt32());
        Assert.Equal(2, Json(ligne).GetProperty("_contenu").GetProperty("Lignes").GetInt32());
        Assert.False(Json(ligne).TryGetProperty("Secret", out _));
    }

    [Fact]
    public void Creation_LignesEnregistreesJusteApres_EnFontPartie()
    {
        using (var bd = Ouvrir())
        {
            var plan = new Plan { Nom = "PAS71" };
            bd.Add(plan);
            bd.SaveChanges();
            bd.Add(new Section { PlanId = plan.Id, Ordre = 1 });
            bd.SaveChanges();
        }
        Assert.Single(Journal());
    }

    [Fact]
    public void Modification_SeulementLeChampChange()
    {
        var id = Creer(L(1, "Diamètre"));
        using (var bd = Ouvrir())
        {
            var plan = bd.Set<Plan>().Single(p => p.Id == id);
            (plan.Statut, plan.ModifiePar) = ("ARCHIVE", "55555");
            bd.SaveChanges();
        }

        var ligne = Journal()[1];
        var champ = Assert.Single(Json(ligne).EnumerateObject());
        Assert.Equal(("Statut", "ACTIF", "ARCHIVE"), (champ.Name, champ.Value.GetProperty("avant").GetString(), champ.Value.GetProperty("apres").GetString()));
    }

    [Fact]
    public void SeulUnChampTechniqueOuUneTableIgnoree_RienNEstEcrit()
    {
        var id = Creer();
        using (var bd = Ouvrir())
        {
            bd.Set<Plan>().Single(p => p.Id == id).ModifiePar = "55555";
            bd.Add(new Compteur { Valeur = 1 });
            bd.SaveChanges();
        }
        Assert.Single(Journal());
    }

    [Fact]
    public void LignesRecreees_Identiques_RienNEstEcrit()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"));
        Assert.Empty(Recreer(id, "Dimensions", L(1, "Diamètre"), L(2, "Longueur")));
    }

    [Fact]
    public void LignesRecreees_SeuleLaLigneModifieeEstEcrite_SousSonPlan()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"), L(3, "Filetage"));

        var ligne = Assert.Single(Recreer(id, "Dimensions", L(1, "Diamètre"), L(2, "Longueur utile"), L(3, "Filetage")));

        Assert.Equal(("Lignes", "UPDATE", "n° 2 – Longueur utile", "Plans", id.ToString(), "PAS71"),
            (ligne.TableName, ligne.Action, ligne.EntityLabel, ligne.RootTable, ligne.RootId, ligne.RootLabel));
        Assert.Equal("Longueur", Json(ligne).GetProperty("Libelle").GetProperty("avant").GetString());
    }

    [Fact]
    public void LignesRecreees_SousUneSectionRenommee()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"));
        Assert.Equal("Sections", Assert.Single(Recreer(id, "Cotes", L(1, "Diamètre"), L(2, "Longueur"))).TableName);
    }

    /// <summary>Les lignes suivantes changent de rang : ce n'est pas une modification de chacune.</summary>
    [Fact]
    public void LignesRecreees_LigneInsereeOuRetiree_SansLesDecalages()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"));
        var ajout = Assert.Single(Recreer(id, "Dimensions", L(1, "Aspect"), L(2, "Diamètre"), L(3, "Longueur")));
        Assert.Equal(("INSERT", "n° 1 – Aspect"), (ajout.Action, ajout.EntityLabel));

        var retrait = Recreer(id, "Dimensions", L(1, "Aspect"), L(2, "Longueur")).Last();
        Assert.Equal(("DELETE", "Diamètre"), (retrait.Action, Json(retrait).GetProperty("Libelle").GetString()));
    }

    [Fact]
    public void LignesRecreees_OrdreChange_EstEcrit()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"));
        var lignes = Recreer(id, "Dimensions", L(1, "Longueur"), L(2, "Diamètre"));
        Assert.Equal(2, lignes.Count);
        Assert.All(lignes, l => Assert.Equal("Ordre", Assert.Single(Json(l).EnumerateObject()).Name));
    }

    [Fact]
    public void Suppression_GardeLesValeursPerdues_EnUneOperation()
    {
        var id = Creer(L(1, "Diamètre"));
        using (var bd = Ouvrir())
        {
            bd.Remove(bd.Set<Plan>().Include(p => p.Sections).ThenInclude(s => s.Lignes).Single(p => p.Id == id));
            bd.SaveChanges();
        }
        var lignes = Journal().Skip(1).ToList();
        Assert.Equal(new[] { "Plans", "Sections", "Lignes" }, lignes.Select(l => l.TableName));
        Assert.Single(lignes.Select(l => l.OperationId).Distinct());
        Assert.Equal("Diamètre", Json(lignes[2]).GetProperty("Libelle").GetString());
    }

    /// <summary>Clé donnée par la base : elle n'est connue qu'après l'enregistrement.</summary>
    [Fact]
    public void CleNumerique_EstLaVraieCle()
    {
        int id;
        using (var bd = Ouvrir())
        {
            var moyen = new Moyen { Libelle = "Calibre" };
            bd.Add(moyen);
            bd.SaveChanges();
            id = moyen.Id;
        }
        var ligne = Assert.Single(Journal());
        Assert.Equal((id.ToString(), id.ToString()), (ligne.EntityId, ligne.RootId));
    }

    /// <summary>Nouvelle référence créée en même temps qu'une ligne : la ligne reste une modification du plan.</summary>
    [Fact]
    public void LigneAjoutee_AvecUneNouvelleReference()
    {
        var id = Creer(L(1, "Diamètre"));
        using (var bd = Ouvrir())
        {
            var section = bd.Set<Section>().Single(s => s.PlanId == id);
            bd.Add(new Ligne { SectionId = section.Id, Ordre = 2, Libelle = "Filetage", Moyen = new Moyen { Libelle = "Bague" } });
            bd.SaveChanges();
        }
        Assert.Equal(new[] { "Lignes", "Moyens" }, Journal().Skip(1).Select(l => l.TableName).Order());
    }

    /// <summary>Refuse le premier enregistrement, après le passage de l'audit.</summary>
    private sealed class PremierEssaiRefuse : SaveChangesInterceptor
    {
        private bool _passe;
        public override InterceptionResult<int> SavingChanges(DbContextEventData evenement, InterceptionResult<int> resultat) =>
            _passe ? resultat : throw new DbUpdateConcurrencyException((_passe = true).ToString());
    }

    [Fact]
    public void EnregistrementRefusePuisReussi_UneSeuleTrace()
    {
        using var bd = new Bd(new DbContextOptionsBuilder<Bd>().UseInMemoryDatabase(_base)
            .AddInterceptors(new IntercepteurAudit(_options, new Contexte()), new PremierEssaiRefuse()).Options);
        bd.Add(new Plan { Nom = "PAS71" });
        Assert.Throws<DbUpdateConcurrencyException>(() => bd.SaveChanges());
        bd.SaveChanges();
        Assert.Single(Journal());
    }

    // ───────────── Lecture ─────────────

    private async Task<T> Lire<T>(Func<IConsultationAudit, Task<T>> action)
    {
        _options.NomsTables["Plans"] = "Plan";
        _options.NomsTables["Lignes"] = "Ligne";
        _options.NomsChamps["MoyenId"] = "Moyen de contrôle";
        await using var bd = Ouvrir();
        return await action(new ConsultationAudit<Bd>(bd, _options, new Contexte()));
    }

    [Fact]
    public async Task Recherche_UneLigneParOperation_EtFiltres()
    {
        var id = Creer(L(1, "Diamètre"), L(2, "Longueur"));
        Recreer(id, "Dimensions", L(1, "Diamètre ext."), L(2, "Longueur utile"));

        var tout = await Lire(a => a.RechercherAsync(new RechercheAudit()));
        Assert.Equal(2, tout.Total);
        var (modification, creation) = (tout.Lignes[0], tout.Lignes[1]);
        Assert.Equal(("UPDATE", "Plan", "PAS71", "Jean Dupont", "Plans : Modifier", 2),
            (modification.Action, modification.Objet, modification.Nom, modification.Utilisateur, modification.Fonction, modification.NombreLignes));
        Assert.Equal("INSERT", creation.Action);

        Task<int> Total(RechercheAudit r) => Lire(async a => (await a.RechercherAsync(r)).Total);
        Assert.Equal(1, await Total(new() { Action = "INSERT" }));
        Assert.Equal(1, await Total(new() { Action = "UPDATE" }));
        Assert.Equal(0, await Total(new() { Action = "DELETE" }));
        Assert.Equal(2, await Total(new() { Texte = "PAS7", Objet = "Plans", Utilisateur = "Dupont", Du = DateTime.Today, Au = DateTime.Today }));
        Assert.Equal(1, await Total(new() { Texte = "utile" }));
        Assert.Equal(0, await Total(new() { Au = DateTime.Today.AddDays(-1) }));
        Assert.Equal(new ChoixAudit("Plans", "Plan"), Assert.Single(await Lire(a => a.ObjetsAsync())));
    }

    [Fact]
    public async Task Detail_MontreLeNomDesReferences_PasLeursIdentifiants()
    {
        var id = Creer(L(1, "Diamètre"));
        using (var bd = Ouvrir())
        {
            bd.Add(new Moyen { Libelle = "Calibre" });
            bd.SaveChanges();
        }
        using (var bd = Ouvrir())
        {
            var ligne = bd.Set<Ligne>().Single();
            ligne.MoyenId = bd.Set<Moyen>().Single().Id;
            bd.SaveChanges();
        }

        var derniere = (await Lire(a => a.RechercherAsync(new RechercheAudit()))).Lignes[0];
        var detail = (await Lire(a => a.DetailAsync(derniere.Id)))!;
        var modifiee = Assert.Single(detail.Lignes);
        Assert.Equal(("Ligne", "n° 1 – Diamètre"), (modifiee.Objet, modifiee.Nom));
        Assert.Equal(new ChampAudit("Moyen de contrôle", null, "Calibre"), Assert.Single(modifiee.Champs));
        Assert.Null(await Lire(a => a.DetailAsync(999)));
        Assert.Equal(3, (await Lire(a => a.ExporterAsync(new RechercheAudit(), 100))).Count);
    }
}
