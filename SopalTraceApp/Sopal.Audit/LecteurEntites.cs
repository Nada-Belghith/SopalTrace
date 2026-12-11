using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Sopal.Audit;

/// <summary>Enregistrement désigné par sa table et sa clé.</summary>
internal readonly record struct Cle(string Table, string Id);

/// <summary>Lecture du modèle Entity Framework selon les options : champs à écrire, clé, nom et parent d'un enregistrement.</summary>
internal static class LecteurEntites
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string EnJson(object valeur) => JsonSerializer.Serialize(valeur, Json);

    /// <summary>Champs qui disent quelque chose à un lecteur : ni secret, ni fichier, ni valeur tenue par la base ou l'application.</summary>
    public static IEnumerable<IProperty> ChampsUtiles(this OptionsAudit options, IEntityType type) =>
        type.GetProperties().Where(p => p.PropertyInfo != null && p.ClrType != typeof(byte[]) && !p.IsPrimaryKey()
            && !(p.ValueGenerated != ValueGenerated.Never && (p.IsConcurrencyToken || p.GetBeforeSaveBehavior() == PropertySaveBehavior.Ignore))
            && !options.ChampsMasques.Contains(p.Name) && !options.ChampsTechniques.Contains(p.Name));

    public static string Table(this IEntityType type) => type.GetTableName() ?? type.ClrType.Name;

    public static string Texte(object? valeur) => Convert.ToString(valeur, CultureInfo.InvariantCulture) ?? "";

    public static Cle CleDe(this IEntityType type, Func<IProperty, object?> valeur) =>
        new(type.Table(), string.Join("|", type.FindPrimaryKey()?.Properties.Select(p => Texte(valeur(p))) ?? []));

    public static Cle CleDe(this EntityEntry entree) => entree.Metadata.CleDe(entree.Valeur);

    /// <summary>Valeur en vigueur ; pour une ligne supprimée, la dernière qu'elle avait en base.</summary>
    public static object? Valeur(this EntityEntry entree, IProperty champ)
    {
        var propriete = entree.Property(champ.Name);
        return entree.State == EntityState.Deleted ? propriete.OriginalValue : propriete.CurrentValue;
    }

    public static string? Nom(this OptionsAudit options, IEntityType type, object entite, Func<IProperty, object?> valeur)
    {
        if (options.Racines.TryGetValue(type.ClrType, out var nom)) return nom(entite);
        var libelle = Premier(options.ChampsLibelle);
        var ordre = Premier(options.ChampsOrdre);
        return ordre == null ? libelle : libelle == null ? $"n° {ordre}" : $"n° {ordre} – {libelle}";

        string? Premier(IEnumerable<string> champs) => champs.Select(type.FindProperty).OfType<IProperty>()
            .Select(p => Texte(valeur(p))).FirstOrDefault(t => t.Length > 0);
    }

    /// <summary>Parents possibles, du plus proche au plus lointain. Un enregistrement principal n'en a pas.</summary>
    public static IEnumerable<(Cle Cle, IEntityType Type)> Parents(this OptionsAudit options, IEntityType type, Func<IProperty, object?> valeur)
    {
        if (options.Racines.ContainsKey(type.ClrType)) yield break;
        foreach (var champ in options.CleVersParent.Select(type.FindProperty).OfType<IProperty>())
        {
            var lien = champ.GetContainingForeignKeys().FirstOrDefault(f => f.Properties.Count == 1 && f.PrincipalKey.IsPrimaryKey());
            if (lien == null || valeur(champ) is not { } id) continue;
            yield return (new Cle(lien.PrincipalEntityType.Table(), Texte(id)), lien.PrincipalEntityType);
        }
    }

    public static string Creation(IEnumerable<(string Champ, object? Valeur)> champs, IReadOnlyDictionary<string, int>? contenu = null)
    {
        var valeurs = champs.Where(c => c.Valeur is not (null or "")).ToDictionary(c => c.Champ, c => c.Valeur);
        if (contenu?.Count > 0) valeurs[ChampContenu] = contenu;
        return EnJson(valeurs);
    }

    /// <summary>Création d'un enregistrement et de ses lignes : leur nombre par table, au lieu d'une ligne de journal chacune.</summary>
    public const string ChampContenu = "_contenu";

    public static string Modification(IEnumerable<(string Champ, object? Avant, object? Apres)> champs) =>
        EnJson(champs.ToDictionary(c => c.Champ, c => new { avant = c.Avant, apres = c.Apres }));
}
