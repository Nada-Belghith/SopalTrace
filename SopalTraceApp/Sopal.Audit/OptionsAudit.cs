using Microsoft.AspNetCore.Http;

namespace Sopal.Audit;

/// <summary>Ce que l'application dit au module. Par défaut, toutes ses tables sont suivies : une nouvelle table l'est aussitôt.</summary>
public sealed class OptionsAudit
{
    internal HashSet<Type> TypesIgnores { get; } = new() { typeof(AuditLog) };
    internal HashSet<Type> CreationsIgnorees { get; } = new();
    internal HashSet<string> ChampsMasques { get; } = new();
    internal HashSet<string> ChampsTechniques { get; } = new();
    internal Dictionary<Type, Func<object, string?>> Racines { get; } = new();
    internal List<string> CleVersParent { get; } = new();

    /// <summary>Utilisateur connecté.</summary>
    public Func<HttpContext, string?> Utilisateur { get; set; } = http => http.User.Identity?.Name;

    /// <summary>Fonction utilisée (« Documents.Archiver ») ; son libellé vient de <see cref="IAnnuaireAudit"/>.</summary>
    public Func<HttpContext, string?> Operation { get; set; } = http => http.GetEndpoint()?.DisplayName;

    /// <summary>Noms lisibles à l'écran, par table et par champ (« Table.Champ » l'emporte sur « Champ »).</summary>
    public Dictionary<string, string> NomsTables { get; } = new();
    public Dictionary<string, string> NomsChamps { get; } = new();

    /// <summary>Champs qui donnent le nom d'un enregistrement ; le premier renseigné est pris.</summary>
    public List<string> ChampsLibelle { get; } = new() { "Libelle", "Label", "Nom", "Name", "Designation", "Code" };

    /// <summary>Champs qui donnent le rang d'une ligne dans sa liste.</summary>
    public List<string> ChampsOrdre { get; } = new() { "Ordre", "DisplayOrder" };

    /// <summary>Table jamais suivie : technique, ou tracée autrement.</summary>
    public OptionsAudit Ignorer<T>() where T : class { TypesIgnores.Add(typeof(T)); return this; }

    /// <summary>Lignes créées par l'application elle-même : seules leurs modifications et suppressions sont suivies.</summary>
    public OptionsAudit IgnorerCreations<T>() where T : class { CreationsIgnorees.Add(typeof(T)); return this; }

    /// <summary>Jamais écrits dans le journal, sur aucune table (mots de passe, jetons). Les fichiers (byte[]) ne le sont jamais.</summary>
    public OptionsAudit Masquer(params string[] champs) { ChampsMasques.UnionWith(champs); return this; }

    /// <summary>Champs tenus par l'application (compteurs, auteur et date) : leur modification n'est pas un acte.</summary>
    public OptionsAudit Techniques(params string[] champs) { ChampsTechniques.UnionWith(champs); return this; }

    /// <summary>Enregistrement principal, sous lequel ses lignes sont classées, et son nom.</summary>
    public OptionsAudit Racine<T>(Func<T, string?> nom) where T : class { Racines[typeof(T)] = e => nom((T)e); return this; }

    /// <summary>Clés étrangères qui relient une ligne à son parent, de la plus proche à la plus lointaine.</summary>
    public OptionsAudit RattacherPar(params string[] cles) { CleVersParent.AddRange(cles); return this; }
}
