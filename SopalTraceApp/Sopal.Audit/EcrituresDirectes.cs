using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Sopal.Audit;

/// <summary>
/// ExecuteUpdate, ExecuteDelete et les procédures stockées ne passent pas par SaveChanges : l'intercepteur ne les voit pas.
/// </summary>
public static class EcrituresDirectes
{
    /// <summary>
    /// Exécute une écriture directe et journalise ce qu'elle a changé sur ces lignes, dans la même transaction.
    /// <code>await bd.EcrireAvecAuditAsync(lignes, () => lignes.ExecuteUpdateAsync(...));</code>
    /// L'écriture peut être rejouée (coupure réseau) : ne pas y appeler SaveChanges.
    /// </summary>
    /// <param name="racine">Enregistrement principal, s'il n'est pas le parent direct de ces lignes.</param>
    public static async Task EcrireAvecAuditAsync<T>(this DbContext bd, IQueryable<T> lignes, Func<Task> ecriture, (Type Type, object Cle)? racine = null)
        where T : class
    {
        var services = bd.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider;
        if (services?.GetService<OptionsAudit>() is not { } options)
        {
            await ecriture();
            return;
        }
        var contexte = services.GetRequiredService<IContexteAudit>();

        if (bd.Database.CurrentTransaction != null) await EcrireAsync();
        else
            await bd.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await bd.Database.BeginTransactionAsync();
                await EcrireAsync();
                await transaction.CommitAsync();
            });

        async Task EcrireAsync()
        {
            var type = bd.Model.FindEntityType(typeof(T))!;
            var champs = options.ChampsUtiles(type).ToList();
            var avant = await lignes.AsNoTracking().ToListAsync();
            await ecriture();
            if (avant.Count == 0) return;
            // Relues par leur clé : l'écriture a pu changer ce qui les faisait choisir (statut).
            var apres = (await ParCle(avant).ToListAsync()).ToDictionary(e => type.CleDe(p => Lire(p, e)));

            foreach (var ancienne in avant)
            {
                var cle = type.CleDe(p => Lire(p, ancienne));
                if (!apres.TryGetValue(cle, out var nouvelle))
                {
                    await JournaliserAsync(ancienne, cle, ActionsAudit.Suppression, LecteurEntites.Creation(champs.Select(p => (p.Name, Lire(p, ancienne)))));
                    continue;
                }
                var changes = champs.Select(p => (p.Name, Avant: Lire(p, ancienne), Apres: Lire(p, nouvelle))).Where(c => !Equals(c.Avant, c.Apres)).ToList();
                if (changes.Count > 0) await JournaliserAsync(nouvelle, cle, ActionsAudit.Modification, LecteurEntites.Modification(changes));
            }

            IQueryable<T> ParCle(List<T> entites)
            {
                var cle = type.FindPrimaryKey()!.Properties.Single();
                return (IQueryable<T>)typeof(EcrituresDirectes).GetMethod(nameof(Relire), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(typeof(T), cle.ClrType).Invoke(null, [bd, cle.Name, entites.Select(e => Lire(cle, e))])!;
            }

            async Task JournaliserAsync(T entite, Cle cle, string action, string changements)
            {
                Func<IProperty, object?> valeur = p => Lire(p, entite);
                var principal = racine is { } r ? new Cle(bd.Model.FindEntityType(r.Type)!.Table(), LecteurEntites.Texte(r.Cle))
                    : options.Parents(type, valeur).Select(p => p.Cle).LastOrDefault(cle);
                var ligne = new AuditLog
                {
                    TableName = cle.Table, EntityId = cle.Id, EntityLabel = options.Nom(type, entite, valeur), Action = action, Changes = changements,
                    RootTable = principal.Table, RootId = principal.Id, RootLabel = principal == cle ? options.Nom(type, entite, valeur) : null
                };
                contexte.Completer(ligne);
                await InsererAsync(bd, ligne);
            }
        }
    }

    private static IQueryable<T> Relire<T, TCle>(DbContext bd, string champ, IEnumerable<object?> cles) where T : class
    {
        var valeurs = cles.Cast<TCle>().ToList();
        return bd.Set<T>().AsNoTracking().Where(e => valeurs.Contains(EF.Property<TCle>(e, champ)));
    }

    /// <summary>Sans SaveChanges, qui enregistrerait aussi ce que l'appelant est en train de préparer.</summary>
    private static Task InsererAsync(DbContext bd, AuditLog l)
    {
        var journal = bd.Model.FindEntityType(typeof(AuditLog))!;
        var sql = $"INSERT INTO {journal.GetSchema() ?? "dbo"}.{journal.GetTableName()} (OperationId, Operation, TableName, EntityId, EntityLabel, "
            + "RootTable, RootId, RootLabel, Action, Changes, UserId, IpAddress, OccurredAt) "
            + "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, {9}, {10}, {11}, {12})";
        object?[] valeurs = [l.OperationId, l.Operation, l.TableName, l.EntityId, l.EntityLabel, l.RootTable, l.RootId, l.RootLabel, l.Action,
            l.Changes, l.UserId, l.IpAddress, l.OccurredAt];
        return bd.Database.ExecuteSqlRawAsync(sql, valeurs!);
    }

    private static object? Lire(IProperty champ, object entite) => champ.PropertyInfo!.GetValue(entite);
}
