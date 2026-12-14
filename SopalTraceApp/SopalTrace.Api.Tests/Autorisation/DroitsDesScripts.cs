using System.Text.RegularExpressions;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Api.Tests.Autorisation;

/// <summary>Modules, droits et droits de départ de chaque rôle, lus dans un script SQL.</summary>
internal sealed partial class DroitsDesScripts
{
    public static DroitsDesScripts Installation { get; } = new("02.sql");
    /// <summary>Première migration (anciens codes), puis celle qui détaille les droits par action, puis les ajouts.</summary>
    public static DroitsDesScripts ParRole { get; } = new("parRole.sql");
    public static DroitsDesScripts ParAction { get; } = new("parAction.sql");
    public static DroitsDesScripts[] Ajouts { get; } = { new("gestionRoles.sql"), new("journaux.sql"), new("performance.sql") };

    public List<(string Code, string Libelle)> Modules { get; }
    public List<(string Module, string Code, string Libelle)> Droits { get; }
    /// <summary>Droits de départ ; dans « par action », correspondance (ancien droit, nouveau droit).</summary>
    public List<(string Role, string Droit)> Coches { get; }
    public List<(string Ancien, string Nouveau)> Correspondances { get; }

    private DroitsDesScripts(string fichier)
    {
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Droits", fichier));
        Modules = LigneModule().Matches(Bloc(sql, "Module")).Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();
        Droits = LigneDroit().Matches(Bloc(sql, "Droit")).Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value)).ToList();
        Coches = LigneCoche().Matches(Bloc(sql, "RoleDroit")).Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();
        Correspondances = LigneCorrespondance().Matches(Bloc(sql, "RoleDroit")).Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();
        // « L'administrateur a tous les droits » : CROSS JOIN, sans liste.
        if (sql.Contains("WHERE r.Code = 'ADMIN';")) Coches.AddRange(Droits.Select(d => (Domain.Constants.RolesApp.Admin, d.Code)));
    }

    public void Inserer(SopalTraceDbContext bd)
    {
        var modules = Modules.ToDictionary(m => m.Code, m => new Module { Code = m.Code, Libelle = m.Libelle });
        var droits = Droits.ToDictionary(d => d.Code, d => new Droit { Code = d.Code, Libelle = d.Libelle, Module = modules[d.Module] });
        var roles = Domain.Constants.RolesApp.TousLesRolesAutorises.ToDictionary(r => r, r => new AppRole { Code = r, Label = r, Active = true });
        bd.AddRange(droits.Values);
        bd.AddRange(roles.Values);
        bd.AddRange(Coches.Select(c => new RoleDroit { Role = roles[c.Role], Droit = droits[c.Droit] }));
        bd.SaveChanges();
    }

    private static string Bloc(string sql, string table)
    {
        var debut = sql.IndexOf($"INSERT INTO dbo.{table} (", StringComparison.Ordinal);
        if (debut < 0) return "";
        return sql[debut..sql.IndexOf(';', debut)];
    }

    [GeneratedRegex(@"\('([A-Z_]+)', N'((?:[^']|'')+)'\)")]
    private static partial Regex LigneModule();

    [GeneratedRegex(@"\(\s*\d+, '([A-Z_]+)', '([A-Z_.]+)', N'((?:[^']|'')+)'\)")]
    private static partial Regex LigneDroit();

    [GeneratedRegex(@"\('([A-Z_]+)', '([A-Z_.]+)'\)")]
    private static partial Regex LigneCoche();

    [GeneratedRegex(@"\('([A-Z_]+\.[A-Z_]+)', '([A-Z_.]+)'\)")]
    private static partial Regex LigneCorrespondance();
}
