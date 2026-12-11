using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Sopal.Audit;

public sealed class RechercheAudit
{
    public DateTime? Du { get; set; }
    /// <summary>Jour compris.</summary>
    public DateTime? Au { get; set; }
    /// <summary>Identifiant ou partie du nom.</summary>
    public string? Utilisateur { get; set; }
    public string? Action { get; set; }
    /// <summary>Table de l'enregistrement principal.</summary>
    public string? Objet { get; set; }
    /// <summary>Nom de l'enregistrement principal ou de la ligne, ou clé exacte.</summary>
    public string? Texte { get; set; }
    public int Page { get; set; } = 1;
    public int TaillePage { get; set; } = 50;
}

public sealed record PageAudit<T>(IReadOnlyList<T> Lignes, int Total, int Page);

/// <summary>Une action d'un utilisateur ; Id est celui de sa première ligne.</summary>
public sealed record OperationAudit(long Id, DateTime Date, string? UtilisateurId, string? Utilisateur, string Action, string Objet, string? Nom,
    string? Fonction, string? AdresseIp, int NombreLignes);

public sealed record ChampAudit(string Champ, string? Avant, string? Apres);

public sealed record LigneAudit(string Objet, string? Nom, string Action, IReadOnlyList<ChampAudit> Champs);

/// <summary>Lignes : les <see cref="ConsultationAudit{T}.LignesMaximum"/> premières ; NombreLignes les compte toutes.</summary>
public sealed record DetailAudit(OperationAudit Operation, IReadOnlyList<LigneAudit> Lignes);

public sealed record LigneExport(OperationAudit Operation, LigneAudit Ligne);

public sealed record ChoixAudit(string Valeur, string Libelle);

/// <summary>Fourni par l'application : noms de ses utilisateurs et de ses fonctions. Un code sans nom est affiché tel quel.</summary>
public interface IAnnuaireAudit
{
    Task<IReadOnlyDictionary<string, string>> UtilisateursAsync(IReadOnlyCollection<string> ids);
    Task<IReadOnlyDictionary<string, string>> FonctionsAsync();
    /// <summary>Utilisateurs dont l'identifiant ou le nom répond à une recherche.</summary>
    Task<IReadOnlyList<string>> ChercherUtilisateursAsync(string texte);
}

public interface IConsultationAudit
{
    Task<PageAudit<OperationAudit>> RechercherAsync(RechercheAudit recherche);
    /// <summary>Null si l'opération n'existe pas.</summary>
    Task<DetailAudit?> DetailAsync(long id);
    /// <summary>Objets présents dans le journal, pour le filtre.</summary>
    Task<IReadOnlyList<ChoixAudit>> ObjetsAsync();
    /// <summary>Lignes détaillées, les plus récentes d'abord.</summary>
    Task<IReadOnlyList<LigneExport>> ExporterAsync(RechercheAudit recherche, int maximum);
}

internal sealed class ConsultationAudit<TContexte>(TContexte bd, OptionsAudit options, IAnnuaireAudit annuaire) : IConsultationAudit where TContexte : DbContext
{
    public const int LignesMaximum = 500;
    private const int TaillePageMaximum = 200;

    public async Task<PageAudit<OperationAudit>> RechercherAsync(RechercheAudit r)
    {
        (r.Page, r.TaillePage) = (Math.Max(1, r.Page), Math.Clamp(r.TaillePage, 1, TaillePageMaximum));
        var lignes = await FiltrerAsync(r);
        // Une opération = sa première ligne parmi celles qui répondent aux filtres.
        var tetes = lignes.Where(a => a.OperationId == null || !lignes.Any(b => b.OperationId == a.OperationId && b.Id < a.Id));
        var total = await tetes.CountAsync();
        var page = await tetes.OrderByDescending(a => a.Id).Skip((r.Page - 1) * r.TaillePage).Take(r.TaillePage).ToListAsync();
        return new PageAudit<OperationAudit>(await EnOperationsAsync(page), total, r.Page);
    }

    public async Task<DetailAudit?> DetailAsync(long id)
    {
        var tete = await Journal.SingleOrDefaultAsync(a => a.Id == id);
        if (tete == null) return null;
        var lignes = tete.OperationId == null ? [tete]
            : await Journal.Where(a => a.OperationId == tete.OperationId).OrderBy(a => a.Id).Take(LignesMaximum).ToListAsync();

        var traduites = new List<LigneAudit>();
        foreach (var l in lignes) traduites.Add(await EnLigneAsync(l));
        return new DetailAudit((await EnOperationsAsync([tete]))[0], traduites);
    }

    public async Task<IReadOnlyList<ChoixAudit>> ObjetsAsync() =>
        (await Journal.Select(a => a.RootTable ?? a.TableName).Distinct().ToListAsync())
            .Select(t => new ChoixAudit(t, NomTable(t))).OrderBy(c => c.Libelle, StringComparer.CurrentCultureIgnoreCase).ToList();

    public async Task<IReadOnlyList<LigneExport>> ExporterAsync(RechercheAudit recherche, int maximum)
    {
        var lignes = await (await FiltrerAsync(recherche)).OrderByDescending(a => a.Id).Take(maximum).ToListAsync();
        var resultat = new List<LigneExport>();
        // Par lots : les noms des utilisateurs sont cherchés une fois par lot.
        foreach (var lot in lignes.Chunk(500))
            foreach (var (operation, ligne) in (await EnOperationsAsync(lot.ToList())).Zip(lot))
                resultat.Add(new LigneExport(operation, await EnLigneAsync(ligne)));
        return resultat;
    }

    private async Task<LigneAudit> EnLigneAsync(AuditLog l) =>
        new(NomTable(l.TableName), l.EntityLabel ?? (TypeDe(l.TableName) == null ? l.EntityId : null), l.Action, await ChampsAsync(l));

    private IQueryable<AuditLog> Journal => bd.Set<AuditLog>().AsNoTracking();

    private async Task<IQueryable<AuditLog>> FiltrerAsync(RechercheAudit r)
    {
        var lignes = Journal;
        if (r.Du is { } du) lignes = lignes.Where(a => a.OccurredAt >= du.Date);
        if (r.Au is { } au) lignes = lignes.Where(a => a.OccurredAt < au.Date.AddDays(1));
        if (Saisi(r.Utilisateur) is { } utilisateur)
        {
            var ids = await annuaire.ChercherUtilisateursAsync(utilisateur);
            lignes = lignes.Where(a => a.UserId == utilisateur || ids.Contains(a.UserId!));
        }
        if (Saisi(r.Objet) is { } objet) lignes = lignes.Where(a => (a.RootTable ?? a.TableName) == objet);
        if (Saisi(r.Texte) is { } texte)
            lignes = lignes.Where(a => a.RootLabel!.Contains(texte) || a.EntityLabel!.Contains(texte) || a.RootId == texte || a.EntityId == texte);
        if (Saisi(r.Action) is { } action) lignes = action == ActionsAudit.Modification
            // Ajouter ou retirer une ligne d'un document, c'est modifier ce document.
            ? lignes.Where(Expression.Lambda<Func<AuditLog, bool>>(Expression.OrElse(EstUneLigne.Body,
                Expression.Equal(Expression.Property(EstUneLigne.Parameters[0], nameof(AuditLog.Action)), Expression.Constant(action))), EstUneLigne.Parameters))
            : lignes.Where(a => a.Action == action && (a.RootId == null || (a.RootTable == a.TableName && a.RootId == a.EntityId)));
        return lignes;

        static string? Saisi(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();
    }

    private static readonly Expression<Func<AuditLog, bool>> EstUneLigne = a => a.RootId != null && (a.RootTable != a.TableName || a.RootId != a.EntityId);
    private static readonly Func<AuditLog, bool> EstUneLigneLue = EstUneLigne.Compile();

    private async Task<List<OperationAudit>> EnOperationsAsync(List<AuditLog> tetes)
    {
        var operations = tetes.Where(t => t.OperationId != null).Select(t => t.OperationId!.Value).Distinct().ToList();
        var nombres = await Journal.Where(a => a.OperationId != null && operations.Contains(a.OperationId.Value))
            .GroupBy(a => a.OperationId!.Value).Select(g => new { g.Key, Nombre = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Nombre);
        var noms = await annuaire.UtilisateursAsync(tetes.Select(t => t.UserId).OfType<string>().Distinct().ToList());
        var fonctions = await annuaire.FonctionsAsync();

        var resultat = new List<OperationAudit>();
        foreach (var t in tetes)
        {
            var table = t.RootTable ?? t.TableName;
            var id = t.RootId ?? t.EntityId;
            resultat.Add(new OperationAudit(t.Id, t.OccurredAt, t.UserId, t.UserId == null ? null : noms.GetValueOrDefault(t.UserId),
                EstUneLigneLue(t) ? ActionsAudit.Modification : t.Action, NomTable(table),
                t.RootLabel ?? await NomEnregistrementAsync(TypeDe(table), id) ?? (Guid.TryParse(id, out _) ? null : id),
                t.Operation == null ? null : fonctions.GetValueOrDefault(t.Operation, t.Operation), t.IpAddress,
                t.OperationId is { } o ? nombres[o] : 1));
        }
        return resultat;
    }

    // ───────────── Valeurs lisibles ─────────────

    private async Task<IReadOnlyList<ChampAudit>> ChampsAsync(AuditLog ligne)
    {
        using var json = JsonDocument.Parse(ligne.Changes);
        if (json.RootElement.ValueKind != JsonValueKind.Object) return [];
        var type = TypeDe(ligne.TableName);
        var champs = new List<ChampAudit>();
        foreach (var champ in json.RootElement.EnumerateObject())
        {
            if (champ.Name == LecteurEntites.ChampContenu)
            {
                champs.AddRange(champ.Value.EnumerateObject().Select(c => new ChampAudit(NomTable(c.Name), null, c.Value.GetRawText())));
                continue;
            }
            var propriete = type?.FindProperty(champ.Name);
            var nom = options.NomsChamps.GetValueOrDefault($"{ligne.TableName}.{champ.Name}") ?? options.NomsChamps.GetValueOrDefault(champ.Name, champ.Name);
            if (champ.Value.ValueKind == JsonValueKind.Object && champ.Value.TryGetProperty("avant", out var avant) && champ.Value.TryGetProperty("apres", out var apres))
                champs.Add(new ChampAudit(nom, await TexteAsync(avant, propriete), await TexteAsync(apres, propriete)));
            else if (ligne.Action == ActionsAudit.Suppression) champs.Add(new ChampAudit(nom, await TexteAsync(champ.Value, propriete), null));
            else champs.Add(new ChampAudit(nom, null, await TexteAsync(champ.Value, propriete)));
        }
        return champs;
    }

    private async Task<string?> TexteAsync(JsonElement valeur, IProperty? propriete)
    {
        var texte = valeur.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.True => "Oui",
            JsonValueKind.False => "Non",
            JsonValueKind.String => valeur.GetString(),
            JsonValueKind.Array => string.Join(", ", valeur.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText())),
            _ => valeur.GetRawText()
        };
        if (texte == null || propriete == null) return texte;
        if (Type(propriete) == typeof(DateTime) && DateTime.TryParse(texte, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date))
            return date.ToString("dd/MM/yyyy HH:mm");
        // Un identifiant ne dit rien au lecteur : le nom de ce qu'il désigne. Un code (texte) se lit déjà.
        var lien = propriete.GetContainingForeignKeys().FirstOrDefault(f => f.Properties.Count == 1 && f.PrincipalKey.IsPrimaryKey());
        return lien == null || Type(propriete) == typeof(string) ? texte : await NomEnregistrementAsync(lien.PrincipalEntityType, texte) ?? texte;
    }

    private static Type Type(IProperty p) => Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;

    /// <summary>Nom actuel ; null s'il n'existe plus.</summary>
    private async Task<string?> NomEnregistrementAsync(IEntityType? type, string id)
    {
        if (type?.FindPrimaryKey()?.Properties is not [var cle]) return null;
        object valeur;
        if (Type(cle) == typeof(Guid) && Guid.TryParse(id, out var guid)) valeur = guid;
        else if (Type(cle) == typeof(string)) valeur = id;
        else if (Type(cle) == typeof(int) && int.TryParse(id, out var entier)) valeur = entier;
        else return null;
        return await bd.FindAsync(type.ClrType, valeur) is { } entite ? options.Nom(type, entite, p => p.PropertyInfo?.GetValue(entite)) : null;
    }

    private IEntityType? TypeDe(string table) => bd.Model.GetEntityTypes().FirstOrDefault(t => t.GetTableName() == table);

    private string NomTable(string table) => options.NomsTables.GetValueOrDefault(table, table);
}
