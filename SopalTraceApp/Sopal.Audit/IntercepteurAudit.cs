using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Sopal.Audit;

/// <summary>
/// Écrit le journal dans la même transaction que les données, à chaque SaveChanges. Seul l'utile est gardé :
/// - création : une ligne pour l'enregistrement principal, avec le nombre de ses lignes ;
/// - modification : les champs changés, avant et après ;
/// - suppression : les valeurs perdues.
/// </summary>
public sealed class IntercepteurAudit(OptionsAudit options, IContexteAudit contexte) : SaveChangesInterceptor
{
    /// <summary>Créés pendant cette opération : leurs lignes, enregistrées un peu après, font partie de la création.</summary>
    private readonly HashSet<Cle> _crees = new();

    private readonly List<AuditLog> _ecrites = new();
    private readonly List<(EntityEntry Entree, AuditLog Ligne)> _cleAVenir = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData evenement, InterceptionResult<int> resultat)
    {
        Preparer(evenement.Context);
        return resultat;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData evenement, InterceptionResult<int> resultat, CancellationToken annulation = default)
    {
        Preparer(evenement.Context);
        return ValueTask.FromResult(resultat);
    }

    public override int SavedChanges(SaveChangesCompletedEventData evenement, int resultat)
    {
        if (ClesAttribuees(evenement.Context)) evenement.Context!.SaveChanges();
        return resultat;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData evenement, int resultat, CancellationToken annulation = default)
    {
        if (ClesAttribuees(evenement.Context)) await evenement.Context!.SaveChangesAsync(annulation);
        return resultat;
    }

    public override void SaveChangesFailed(DbContextErrorEventData evenement) => Annuler(evenement.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData evenement, CancellationToken annulation = default)
    {
        Annuler(evenement.Context);
        return Task.CompletedTask;
    }

    /// <summary>Enregistrement refusé : ses lignes de journal ne doivent pas partir avec le suivant.</summary>
    private void Annuler(DbContext? bd)
    {
        foreach (var ligne in _ecrites) bd!.Entry(ligne).State = EntityState.Detached;
        _ecrites.Clear();
        _cleAVenir.Clear();
    }

    /// <summary>Clé numérique donnée par la base : la ligne de journal n'est complète qu'après l'insertion.</summary>
    private bool ClesAttribuees(DbContext? bd)
    {
        _ecrites.Clear();
        if (_cleAVenir.Count == 0) return false;
        foreach (var (entree, ligne) in _cleAVenir)
        {
            var id = entree.CleDe().Id;
            if (ligne.RootId == ligne.EntityId && ligne.RootTable == ligne.TableName) ligne.RootId = id;
            ligne.EntityId = id;
            bd!.Add(ligne);
        }
        _cleAVenir.Clear();
        return true;
    }

    private void Preparer(DbContext? bd)
    {
        if (bd == null) return;
        // Reste d'un conflit de concurrence : EF ne le signale pas par SaveChangesFailed.
        Annuler(bd);
        bd.ChangeTracker.DetectChanges();
        var suivies = bd.ChangeTracker.Entries().ToList();

        // Lignes écrites à la main par l'application : auteur, date et opération sont complétés ici.
        foreach (var ligne in suivies.Where(e => e.State == EntityState.Added).Select(e => e.Entity).OfType<AuditLog>())
            contexte.Completer(ligne);

        var entrees = suivies.Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            && !options.TypesIgnores.Contains(e.Metadata.ClrType)).ToList();
        if (entrees.Count == 0) return;

        var parCle = new Dictionary<Cle, EntityEntry>();
        foreach (var e in suivies.Where(e => e.Metadata.FindPrimaryKey() != null)) parCle[e.CleDe()] = e;

        var recreees = new LignesRecreees(entrees, options, e => Ancetres(e, parCle).Count());
        foreach (var paire in recreees.Paires.Where(p => p.Champs.Count > 0))
            Ecrire(paire.Nouvelle, ActionsAudit.Modification, LecteurEntites.Modification(paire.Champs));

        var restantes = entrees.Where(e => !recreees.Contient(e)).OrderBy(e => Ancetres(e, parCle).Count()).ToList();
        var nouvelles = restantes.Where(e => e.State == EntityState.Added && !options.CreationsIgnorees.Contains(e.Metadata.ClrType)).ToHashSet();
        _crees.UnionWith(nouvelles.Select(e => e.CleDe()));
        var contenus = new Dictionary<Cle, Dictionary<string, int>>();
        foreach (var e in nouvelles)
            if (ParentCree(e, parCle) is { } parent)
            {
                var contenu = contenus.TryGetValue(parent, out var c) ? c : contenus[parent] = new();
                contenu[e.Metadata.Table()] = contenu.GetValueOrDefault(e.Metadata.Table()) + 1;
            }

        foreach (var e in restantes)
            switch (e.State)
            {
                case EntityState.Added when nouvelles.Contains(e) && ParentCree(e, parCle) == null:
                    Ecrire(e, ActionsAudit.Creation, LecteurEntites.Creation(Valeurs(e), contenus.GetValueOrDefault(e.CleDe())));
                    break;
                case EntityState.Modified:
                    var changes = options.ChampsUtiles(e.Metadata).Select(p => e.Property(p.Name))
                        .Where(p => p.IsModified && !Equals(LignesRecreees.Normaliser(p.OriginalValue), LignesRecreees.Normaliser(p.CurrentValue)))
                        .Select(p => (p.Metadata.Name, p.OriginalValue, p.CurrentValue)).ToList();
                    if (changes.Count > 0) Ecrire(e, ActionsAudit.Modification, LecteurEntites.Modification(changes));
                    break;
                case EntityState.Deleted:
                    Ecrire(e, ActionsAudit.Suppression, LecteurEntites.Creation(Valeurs(e)));
                    break;
            }

        void Ecrire(EntityEntry e, string action, string changements)
        {
            var cle = e.CleDe();
            var (cleRacine, racine) = Ancetres(e, parCle).LastOrDefault((cle, e));
            var ligne = new AuditLog
            {
                TableName = cle.Table, EntityId = cle.Id, Action = action, Changes = changements,
                EntityLabel = options.Nom(e.Metadata, e.Entity, e.Valeur),
                RootTable = cleRacine.Table, RootId = cleRacine.Id,
                RootLabel = racine == null ? null : options.Nom(racine.Metadata, racine.Entity, racine.Valeur)
            };
            contexte.Completer(ligne);
            if (e.Properties.Any(p => p.IsTemporary && p.Metadata.IsPrimaryKey())) _cleAVenir.Add((e, ligne));
            else
            {
                bd.Add(ligne);
                _ecrites.Add(ligne);
            }
        }
    }

    private IEnumerable<(string, object?)> Valeurs(EntityEntry e) => options.ChampsUtiles(e.Metadata).Select(p => (p.Name, e.Valeur(p)));

    /// <summary>Le plus haut parent créé dans la même opération.</summary>
    private Cle? ParentCree(EntityEntry entree, Dictionary<Cle, EntityEntry> parCle) =>
        Ancetres(entree, parCle).Where(a => _crees.Contains(a.Cle)).Select(a => (Cle?)a.Cle).LastOrDefault();

    /// <summary>Du parent direct à l'enregistrement principal ; s'arrête au premier que la requête n'a pas chargé.</summary>
    private IEnumerable<(Cle Cle, EntityEntry? Entree)> Ancetres(EntityEntry? entree, Dictionary<Cle, EntityEntry> parCle)
    {
        const int profondeurMaximale = 10;
        for (var i = 0; entree != null && i < profondeurMaximale; i++)
        {
            var parents = options.Parents(entree.Metadata, entree.Valeur).Select(p => p.Cle).ToList();
            if (parents.Count == 0) yield break;
            // Parent chargé le plus proche ; à défaut le plus lointain connu, qui est l'enregistrement principal.
            var cle = parents.Any(parCle.ContainsKey) ? parents.First(parCle.ContainsKey) : parents[^1];
            entree = parCle.GetValueOrDefault(cle);
            yield return (cle, entree);
        }
    }
}

internal static class ComplementAudit
{
    public static void Completer(this IContexteAudit contexte, AuditLog ligne)
    {
        ligne.OperationId ??= contexte.OperationId;
        ligne.Operation ??= contexte.Operation;
        ligne.UserId ??= contexte.Utilisateur;
        ligne.IpAddress ??= contexte.AdresseIp;
        if (ligne.OccurredAt == default) ligne.OccurredAt = DateTime.Now;
        ligne.EntityId = Couper(ligne.EntityId, 100)!;
        ligne.EntityLabel = Couper(ligne.EntityLabel, 300);
        ligne.RootId = Couper(ligne.RootId, 100);
        ligne.RootLabel = Couper(ligne.RootLabel, 300);
        ligne.Operation = Couper(ligne.Operation, 150);
        ligne.UserId = Couper(ligne.UserId, 100);
    }

    private static string? Couper(string? texte, int longueur) => texte?.Length > longueur ? texte[..longueur] : texte;
}
