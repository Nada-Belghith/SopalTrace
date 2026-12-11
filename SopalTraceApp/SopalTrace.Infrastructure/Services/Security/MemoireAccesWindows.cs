using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using SopalTrace.Application.Interfaces;

namespace SopalTrace.Infrastructure.Services.Security;

/// <summary>Voir <see cref="IMemoireAccesWindows"/>. Une seule instance pour toute l'application.</summary>
public class MemoireAccesWindows : IMemoireAccesWindows
{
    /// <summary>Même délai que <see cref="UserSessionValidator"/> : une révocation faite en base s'applique en 30 s au plus.</summary>
    private static readonly TimeSpan DureeProfil = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan InactiviteNouvelleSession = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan IntervalleRefus = TimeSpan.FromSeconds(30);

    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _verrous = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Lire puis écrire en une seule fois : des requêtes simultanées écriraient sinon chacune leur ligne de journal.</summary>
    private readonly object _verrouJournal = new();

    public MemoireAccesWindows(IMemoryCache cache) => _cache = cache;

    public async Task<ResultatAccesWindows> ObtenirAsync(string compteWindows, Func<Task<ResultatAccesWindows>> verifier)
    {
        if (_cache.TryGetValue(CleProfil(compteWindows), out ResultatAccesWindows? connu)) return connu!;

        // Au chargement d'une page, plusieurs requêtes arrivent ensemble : une seule lit (et, au besoin, active) le compte.
        var verrou = _verrous.GetOrAdd(compteWindows, _ => new SemaphoreSlim(1, 1));
        await verrou.WaitAsync();
        try
        {
            if (_cache.TryGetValue(CleProfil(compteWindows), out connu)) return connu!;

            var resultat = await verifier();
            if (resultat.Profil != null)
            {
                _cache.Set(CleCompte(resultat.Profil.Id), compteWindows, TimeSpan.FromHours(24));
                _cache.Set(CleProfil(compteWindows), resultat, DureeProfil);
            }
            return resultat;
        }
        finally
        {
            verrou.Release();
        }
    }

    public bool EstNouvelleSession(string compteWindows)
    {
        lock (_verrouJournal)
        {
            // La lecture prolonge l'entrée (expiration glissante) : elle ne disparaît qu'après une vraie inactivité.
            if (_cache.TryGetValue(CleSession(compteWindows), out _)) return false;
            _cache.Set(CleSession(compteWindows), true, new MemoryCacheEntryOptions { SlidingExpiration = InactiviteNouvelleSession });
            return true;
        }
    }

    public bool DoitJournaliserRefus(string refus)
    {
        var cle = $"windows:refus:{refus.ToUpperInvariant()}";
        lock (_verrouJournal)
        {
            if (_cache.TryGetValue(cle, out _)) return false;
            _cache.Set(cle, true, IntervalleRefus);
            return true;
        }
    }

    public void Oublier(Guid userId)
    {
        if (!_cache.TryGetValue(CleCompte(userId), out string? compteWindows)) return;
        _cache.Remove(CleProfil(compteWindows!));
        _cache.Remove(CleSession(compteWindows!));
    }

    private static string CleProfil(string compte) => $"windows:profil:{compte.ToUpperInvariant()}";
    private static string CleSession(string compte) => $"windows:session:{compte.ToUpperInvariant()}";
    private static string CleCompte(Guid userId) => $"windows:compte:{userId}";
}
