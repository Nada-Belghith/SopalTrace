using System.Collections.Concurrent;

namespace Sopal.Performance;

/// <summary>
/// Compteurs en mémoire de la minute en cours, par route ; vidés en base chaque minute par <see cref="EcriturePerformance{T}"/>.
/// Une requête ne coûte qu'un verrou sur le compteur de sa route : aucune écriture en base pendant la requête.
/// </summary>
public sealed class CollecteurPerformance
{
    internal sealed class Compteur
    {
        public int Nombre, Erreurs5xx, Erreurs4xx, DureeMaxMs;
        public long DureeTotaleMs;
        public readonly int[] Paliers = new int[Histogramme.NombrePaliers];

        public void Ajouter(int statut, long dureeMs)
        {
            lock (this)
            {
                Nombre++;
                if (statut >= 500) Erreurs5xx++;
                else if (statut >= 400) Erreurs4xx++;
                DureeTotaleMs += dureeMs;
                DureeMaxMs = (int)Math.Max(DureeMaxMs, Math.Min(dureeMs, int.MaxValue));
                Paliers[Histogramme.Palier(dureeMs)]++;
            }
        }

        public void Fusionner(Compteur autre)
        {
            lock (this)
            {
                Nombre += autre.Nombre; Erreurs5xx += autre.Erreurs5xx; Erreurs4xx += autre.Erreurs4xx;
                DureeTotaleMs += autre.DureeTotaleMs; DureeMaxMs = Math.Max(DureeMaxMs, autre.DureeMaxMs);
                for (var i = 0; i < Paliers.Length; i++) Paliers[i] += autre.Paliers[i];
            }
        }
    }

    internal readonly record struct Cle(DateTime Minute, string Methode, string Route);

    /// <summary>Au-delà (base injoignable longtemps), les plus anciennes minutes sont abandonnées : la mémoire reste bornée.</summary>
    private const int CompteursMaximum = 20_000;

    private readonly ConcurrentDictionary<Cle, Compteur> _compteurs = new();
    private readonly ConcurrentDictionary<string, DateTime> _utilisateurs = new();
    private int _enCours;

    public TimeProvider Horloge { get; }

    public CollecteurPerformance(TimeProvider? horloge = null) => Horloge = horloge ?? TimeProvider.System;

    public int RequetesEnCours => Volatile.Read(ref _enCours);

    internal void Debut() => Interlocked.Increment(ref _enCours);

    /// <summary>Requête commencée mais non comptée (sonde de supervision).</summary>
    internal void Abandon() => Interlocked.Decrement(ref _enCours);

    internal void Fin(string methode, string route, int statut, long dureeMs, string? utilisateur)
    {
        Interlocked.Decrement(ref _enCours);
        var maintenant = Horloge.GetUtcNow().UtcDateTime;
        _compteurs.GetOrAdd(new Cle(Minute(maintenant), methode, route), _ => new Compteur()).Ajouter(statut, dureeMs);
        if (!string.IsNullOrEmpty(utilisateur)) _utilisateurs[utilisateur] = maintenant;
    }

    /// <summary>Utilisateurs distincts vus pendant les <paramref name="minutes"/> dernières minutes (sur ce serveur).</summary>
    public int UtilisateursActifs(int minutes = 15)
    {
        var limite = Horloge.GetUtcNow().UtcDateTime.AddMinutes(-minutes);
        foreach (var (nom, vu) in _utilisateurs)
            if (vu < limite) _utilisateurs.TryRemove(nom, out _);
        return _utilisateurs.Count;
    }

    /// <summary>Retire et rend les minutes terminées (toutes si <paramref name="tout"/>, à l'arrêt du serveur).</summary>
    internal List<(Cle Cle, Compteur Compteur)> Extraire(bool tout)
    {
        var minuteEnCours = Minute(Horloge.GetUtcNow().UtcDateTime);
        var sortie = new List<(Cle, Compteur)>();
        foreach (var cle in _compteurs.Keys)
            if ((tout || cle.Minute < minuteEnCours) && _compteurs.TryRemove(cle, out var compteur))
                sortie.Add((cle, compteur));
        return sortie;
    }

    /// <summary>Remet des minutes non enregistrées (base injoignable) : elles repartiront au prochain passage.</summary>
    internal void Remettre(IEnumerable<(Cle Cle, Compteur Compteur)> lignes)
    {
        foreach (var (cle, compteur) in lignes)
            _compteurs.AddOrUpdate(cle, compteur, (_, existant) => { existant.Fusionner(compteur); return existant; });
        if (_compteurs.Count <= CompteursMaximum) return;
        foreach (var cle in _compteurs.Keys.OrderBy(c => c.Minute).Take(_compteurs.Count - CompteursMaximum))
            _compteurs.TryRemove(cle, out _);
    }

    internal static DateTime Minute(DateTime utc) => new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);
}
