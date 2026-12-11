using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Sopal.Audit;

/// <summary>
/// Certains écrans effacent toutes les lignes d'un document puis les recréent. Chaque ligne supprimée est rapprochée de celle
/// qui la remplace, pour n'écrire que ce qui a vraiment changé.
/// </summary>
internal sealed class LignesRecreees
{
    /// <summary>Ligne modifiée ; Champs est vide si elle n'a pas changé.</summary>
    public sealed record Paire(EntityEntry Nouvelle, List<(string Champ, object? Avant, object? Apres)> Champs);

    private readonly OptionsAudit _options;
    private readonly Dictionary<Cle, Cle> _nouvelleCle = new();
    private readonly HashSet<object> _rapprochees = new(ReferenceEqualityComparer.Instance);

    public List<Paire> Paires { get; } = new();

    public bool Contient(EntityEntry entree) => _rapprochees.Contains(entree.Entity);

    public LignesRecreees(IReadOnlyCollection<EntityEntry> entrees, OptionsAudit options, Func<EntityEntry, int> profondeur)
    {
        _options = options;
        var types = entrees.Where(e => e.State is EntityState.Added or EntityState.Deleted)
            .GroupBy(e => e.Metadata)
            .Where(g => g.Any(e => e.State == EntityState.Added) && g.Any(e => e.State == EntityState.Deleted))
            // Les parents d'abord : leurs lignes se comparent ensuite sous le parent qui a remplacé l'ancien.
            .OrderBy(g => g.Max(profondeur))
            .ToList();
        foreach (var type in types)
        {
            var ajoutees = type.Where(e => e.State == EntityState.Added).ToLookup(CleDuParent);
            foreach (var supprimees in type.Where(e => e.State == EntityState.Deleted).GroupBy(CleDuParent))
                Rapprocher(type.Key, supprimees.ToList(), ajoutees[supprimees.Key].ToList());
        }
    }

    private string CleDuParent(EntityEntry entree) => string.Join("|", _options.Parents(entree.Metadata, entree.Valeur)
        .Select(p => _nouvelleCle.GetValueOrDefault(p.Cle, p.Cle)));

    private void Rapprocher(IEntityType type, List<EntityEntry> supprimees, List<EntityEntry> ajoutees)
    {
        var champs = _options.ChampsUtiles(type).Where(p => !_options.CleVersParent.Contains(p.Name)).ToList();
        var ordres = champs.Where(p => _options.ChampsOrdre.Contains(p.Name)).ToList();
        var contenu = champs.Except(ordres).ToList();

        Associer(e => Signature(e, champs), champs);
        var deplacees = Associer(e => Signature(e, contenu), contenu);
        // Simple changement d'ordre : il est écrit. Décalage dû à une ligne ajoutée ou retirée : il ne l'est pas.
        if (supprimees.Count == 0 && ajoutees.Count == 0)
            foreach (var (ancienne, nouvelle) in deplacees)
                Paires.Add(new Paire(nouvelle, Differences(ancienne, nouvelle, ordres)));

        if (ordres.Count > 0) Associer(e => Signature(e, ordres), contenu, ecrire: true);
        if (supprimees.Count == 1 && ajoutees.Count == 1) Associer(_ => "", contenu, ecrire: true);

        List<(EntityEntry, EntityEntry)> Associer(Func<EntityEntry, string> signature, List<IProperty> compares, bool ecrire = false)
        {
            var paires = new List<(EntityEntry, EntityEntry)>();
            var disponibles = ajoutees.GroupBy(signature).ToDictionary(g => g.Key, g => new Queue<EntityEntry>(g));
            foreach (var ancienne in supprimees.ToList())
            {
                if (!disponibles.TryGetValue(signature(ancienne), out var file) || !file.TryDequeue(out var nouvelle)) continue;
                supprimees.Remove(ancienne);
                ajoutees.Remove(nouvelle);
                _nouvelleCle[ancienne.CleDe()] = nouvelle.CleDe();
                _rapprochees.Add(ancienne.Entity);
                _rapprochees.Add(nouvelle.Entity);
                if (ecrire) Paires.Add(new Paire(nouvelle, Differences(ancienne, nouvelle, compares)));
                paires.Add((ancienne, nouvelle));
            }
            return paires;
        }
    }

    private static string Signature(EntityEntry entree, List<IProperty> champs) =>
        LecteurEntites.EnJson(champs.Select(p => Normaliser(entree.Valeur(p))));

    private static List<(string, object?, object?)> Differences(EntityEntry ancienne, EntityEntry nouvelle, List<IProperty> champs) =>
        champs.Select(p => (p.Name, Avant: ancienne.Valeur(p), Apres: nouvelle.Valeur(p)))
            .Where(c => !Equals(Normaliser(c.Avant), Normaliser(c.Apres)))
            .ToList();

    /// <summary>Un texte vide et un texte absent se lisent pareil ; 5 et 5,000 aussi.</summary>
    public static object? Normaliser(object? valeur) => valeur switch
    {
        "" => null,
        decimal d => d / 1.000000000000000000000000000000000m,
        _ => valeur
    };
}
