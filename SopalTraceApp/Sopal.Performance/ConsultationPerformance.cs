using System.Diagnostics;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sopal.Performance;

/// <summary>Valeur d'un indicateur et son état : « ok », « attention », « alerte », ou vide sans seuil ni donnée.</summary>
public sealed record Indicateur(double? Valeur, string Etat);

/// <summary>
/// Les « signaux » standard d'une application en production : volume (requêtes, débit), erreurs (taux de 5xx), latence
/// (percentiles, Apdex) ; la saturation est dans <see cref="EtatServeur"/>.
/// </summary>
public sealed record IndicateursPerformance(long Requetes, double DebitParMinute, Indicateur TauxErreur, long Erreurs5xx, long Erreurs4xx,
    Indicateur P50Ms, Indicateur P95Ms, Indicateur P99Ms, int? MaxMs, double? MoyenneMs, Indicateur Apdex, int UtilisateursActifs);

public sealed record PointPerformance(DateTime Debut, long Requetes, long Erreurs5xx, int? P95Ms, double? CpuPourcent, int? MemoireMo);

public sealed record RoutePerformance(string Methode, string Route, long Requetes, long Erreurs5xx, long Erreurs4xx, double TauxErreur,
    int? P50Ms, int? P95Ms, int? P99Ms, int MaxMs, double MoyenneMs);

/// <summary>Dernier état connu d'un serveur d'API (minute écoulée).</summary>
public sealed record EtatServeur(string Serveur, DateTime Minute, Indicateur CpuPourcent, int MemoireMo, int TasGcMo, int Threads,
    Indicateur FileAttente, int RequetesEnCours);

public sealed record EtatSante(string Nom, string Statut, string? Description, double DureeMs);

public sealed record BaseDeDonnees(double? DonneesMo, double? JournalMo);

public sealed record TableauPerformance(string Periode, DateTime Debut, DateTime Fin, int PasMinutes, DateTime Demarrage, string? Version,
    string Serveur, IReadOnlyList<EtatSante> Sante, IndicateursPerformance Indicateurs, IReadOnlyList<PointPerformance> Serie,
    IReadOnlyList<RoutePerformance> PlusLentes, IReadOnlyList<RoutePerformance> EnErreur, IReadOnlyList<RoutePerformance> PlusDemandees,
    IReadOnlyList<EtatServeur> Serveurs, BaseDeDonnees Base, SeuilsPerformance Seuils);

public interface IConsultationPerformance
{
    /// <summary>Périodes acceptées : 1h, 24h, 7j, 30j.</summary>
    Task<TableauPerformance> TableauAsync(string periode, CancellationToken annulation = default);
}

internal sealed class ConsultationPerformance<TContexte>(TContexte bd, CollecteurPerformance collecteur, OptionsPerformance options,
    IServiceProvider services) : IConsultationPerformance where TContexte : DbContext
{
    /// <summary>Période → (durée, pas des courbes) : une soixantaine à une centaine de points par courbe.</summary>
    public static readonly IReadOnlyDictionary<string, (TimeSpan Duree, int PasMinutes)> Periodes = new Dictionary<string, (TimeSpan, int)>
    {
        ["1h"] = (TimeSpan.FromHours(1), 1),
        ["24h"] = (TimeSpan.FromHours(24), 15),
        ["7j"] = (TimeSpan.FromDays(7), 120),
        ["30j"] = (TimeSpan.FromDays(30), 720)
    };

    private const int TailleClassement = 10;
    /// <summary>Une route vue deux fois n'a pas de percentile parlant : pas de classement « plus lentes » en dessous.</summary>
    private const int RequetesMinimumClassement = 5;

    private sealed class Cumul
    {
        public long Nombre, Erreurs5xx, Erreurs4xx, DureeTotaleMs;
        public int MaxMs;
        public long[] Paliers = new long[Histogramme.NombrePaliers];
    }

    public async Task<TableauPerformance> TableauAsync(string periode, CancellationToken annulation = default)
    {
        if (!Periodes.TryGetValue(periode, out var p)) throw new ArgumentException($"Période inconnue : {periode}.", nameof(periode));
        var fin = collecteur.Horloge.GetUtcNow().UtcDateTime;
        var debut = CollecteurPerformance.Minute(fin - p.Duree);
        var s = options.Seuils;

        // Par route (classements, puis total) et par minute (courbes) : sommes calculées par la base.
        var routes = await bd.Set<PerfRequete>().AsNoTracking().Where(m => m.Minute >= debut)
            .GroupBy(m => new { m.Methode, m.Route })
            .Select(g => new
            {
                g.Key.Methode, g.Key.Route, Nombre = g.Sum(x => (long)x.Nombre), E5 = g.Sum(x => (long)x.Erreurs5xx), E4 = g.Sum(x => (long)x.Erreurs4xx),
                Total = g.Sum(x => x.DureeTotaleMs), Max = g.Max(x => x.DureeMaxMs),
                H00 = g.Sum(x => (long)x.H00), H01 = g.Sum(x => (long)x.H01), H02 = g.Sum(x => (long)x.H02), H03 = g.Sum(x => (long)x.H03),
                H04 = g.Sum(x => (long)x.H04), H05 = g.Sum(x => (long)x.H05), H06 = g.Sum(x => (long)x.H06), H07 = g.Sum(x => (long)x.H07),
                H08 = g.Sum(x => (long)x.H08), H09 = g.Sum(x => (long)x.H09), H10 = g.Sum(x => (long)x.H10)
            }).ToListAsync(annulation);
        var minutes = await bd.Set<PerfRequete>().AsNoTracking().Where(m => m.Minute >= debut)
            .GroupBy(m => m.Minute)
            .Select(g => new
            {
                Minute = g.Key, Nombre = g.Sum(x => (long)x.Nombre), E5 = g.Sum(x => (long)x.Erreurs5xx), Max = g.Max(x => x.DureeMaxMs),
                H00 = g.Sum(x => (long)x.H00), H01 = g.Sum(x => (long)x.H01), H02 = g.Sum(x => (long)x.H02), H03 = g.Sum(x => (long)x.H03),
                H04 = g.Sum(x => (long)x.H04), H05 = g.Sum(x => (long)x.H05), H06 = g.Sum(x => (long)x.H06), H07 = g.Sum(x => (long)x.H07),
                H08 = g.Sum(x => (long)x.H08), H09 = g.Sum(x => (long)x.H09), H10 = g.Sum(x => (long)x.H10)
            }).ToListAsync(annulation);
        var systeme = await bd.Set<PerfSysteme>().AsNoTracking().Where(m => m.Minute >= debut)
            .Select(m => new { m.Minute, m.Serveur, m.CpuPourcent, m.MemoireMo, m.TasGcMo, m.Threads, m.FileAttente, m.RequetesEnCours })
            .ToListAsync(annulation);

        var parRoute = routes.Select(r => (r.Methode, r.Route, Cumul: new Cumul
        {
            Nombre = r.Nombre, Erreurs5xx = r.E5, Erreurs4xx = r.E4, DureeTotaleMs = r.Total, MaxMs = r.Max,
            Paliers = new[] { r.H00, r.H01, r.H02, r.H03, r.H04, r.H05, r.H06, r.H07, r.H08, r.H09, r.H10 }
        })).ToList();
        var total = new Cumul();
        foreach (var (_, _, c) in parRoute) Ajouter(total, c);

        var tauxErreur = total.Nombre == 0 ? (double?)null : Math.Round(100.0 * total.Erreurs5xx / total.Nombre, 2);
        var p95 = Histogramme.Percentile(total.Paliers, 0.95, total.MaxMs);
        var apdex = Histogramme.Apdex(total.Paliers, total.Erreurs5xx);
        var indicateurs = new IndicateursPerformance(
            total.Nombre,
            Math.Round(total.Nombre / Math.Max(1, (fin - debut).TotalMinutes), 2),
            new Indicateur(tauxErreur, Etat(tauxErreur, s.TauxErreurAttention, s.TauxErreurAlerte)),
            total.Erreurs5xx, total.Erreurs4xx,
            new Indicateur(Histogramme.Percentile(total.Paliers, 0.50, total.MaxMs), ""),
            new Indicateur(p95, Etat(p95, s.P95AttentionMs, s.P95AlerteMs)),
            new Indicateur(Histogramme.Percentile(total.Paliers, 0.99, total.MaxMs), ""),
            total.Nombre == 0 ? null : total.MaxMs,
            total.Nombre == 0 ? null : Math.Round((double)total.DureeTotaleMs / total.Nombre, 1),
            new Indicateur(apdex, apdex is null ? "" : apdex < s.ApdexAlerte ? "alerte" : apdex < s.ApdexAttention ? "attention" : "ok"),
            collecteur.UtilisateursActifs());

        // Courbes : minutes regroupées par pas, de la première à la dernière tranche de la période (tranches vides comprises).
        var tranches = new SortedDictionary<DateTime, Cumul>();
        for (var t = Tranche(debut, p.PasMinutes); t <= fin; t = t.AddMinutes(p.PasMinutes)) tranches[t] = new Cumul();
        foreach (var m in minutes)
            if (tranches.TryGetValue(Tranche(m.Minute, p.PasMinutes), out var c))
                Ajouter(c, new Cumul
                {
                    Nombre = m.Nombre, Erreurs5xx = m.E5, MaxMs = m.Max,
                    Paliers = new[] { m.H00, m.H01, m.H02, m.H03, m.H04, m.H05, m.H06, m.H07, m.H08, m.H09, m.H10 }
                });
        var systemeParTranche = systeme.GroupBy(m => Tranche(DateTime.SpecifyKind(m.Minute, DateTimeKind.Utc), p.PasMinutes))
            .ToDictionary(g => g.Key, g => (Cpu: Math.Round(g.Average(x => x.CpuPourcent), 1), Memoire: (int)g.Average(x => x.MemoireMo)));
        var serie = tranches.Select(t =>
        {
            var sys = systemeParTranche.TryGetValue(t.Key, out var v) ? v : ((double, int)?)null;
            return new PointPerformance(t.Key, t.Value.Nombre, t.Value.Erreurs5xx, Histogramme.Percentile(t.Value.Paliers, 0.95, t.Value.MaxMs),
                sys?.Item1, sys?.Item2);
        }).ToList();

        var lignes = parRoute.Select(r => Ligne(r.Methode, r.Route, r.Cumul)).ToList();

        // Dernier état de chaque serveur (moins de 5 minutes : un serveur arrêté n'apparaît plus).
        var serveurs = systeme.Where(m => m.Minute >= fin.AddMinutes(-5)).GroupBy(m => m.Serveur)
            .Select(g => g.OrderByDescending(m => m.Minute).First())
            .Select(m => new EtatServeur(m.Serveur, DateTime.SpecifyKind(m.Minute, DateTimeKind.Utc),
                new Indicateur(m.CpuPourcent, Etat(m.CpuPourcent, s.CpuAttention, s.CpuAlerte)), m.MemoireMo, m.TasGcMo, m.Threads,
                new Indicateur(m.FileAttente, Etat(m.FileAttente, s.FileAttenteAttention, s.FileAttenteAlerte)), m.RequetesEnCours))
            .OrderBy(e => e.Serveur).ToList();

        return new TableauPerformance(periode, debut, fin, p.PasMinutes, Process.GetCurrentProcess().StartTime.ToUniversalTime(),
            Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            Environment.MachineName, await SanteAsync(annulation), indicateurs, serie,
            lignes.Where(l => l.Requetes >= RequetesMinimumClassement).OrderByDescending(l => l.P95Ms).ThenByDescending(l => l.MoyenneMs).Take(TailleClassement).ToList(),
            lignes.Where(l => l.Erreurs5xx > 0).OrderByDescending(l => l.Erreurs5xx).ThenByDescending(l => l.TauxErreur).Take(TailleClassement).ToList(),
            lignes.OrderByDescending(l => l.Requetes).Take(TailleClassement).ToList(),
            serveurs, await BaseAsync(annulation), s);
    }

    private static RoutePerformance Ligne(string methode, string route, Cumul c) => new(methode, route, c.Nombre, c.Erreurs5xx, c.Erreurs4xx,
        c.Nombre == 0 ? 0 : Math.Round(100.0 * c.Erreurs5xx / c.Nombre, 2),
        Histogramme.Percentile(c.Paliers, 0.50, c.MaxMs), Histogramme.Percentile(c.Paliers, 0.95, c.MaxMs), Histogramme.Percentile(c.Paliers, 0.99, c.MaxMs),
        c.MaxMs, c.Nombre == 0 ? 0 : Math.Round((double)c.DureeTotaleMs / c.Nombre, 1));

    private static void Ajouter(Cumul total, Cumul c)
    {
        total.Nombre += c.Nombre; total.Erreurs5xx += c.Erreurs5xx; total.Erreurs4xx += c.Erreurs4xx;
        total.DureeTotaleMs += c.DureeTotaleMs; total.MaxMs = Math.Max(total.MaxMs, c.MaxMs);
        for (var i = 0; i < total.Paliers.Length; i++) total.Paliers[i] += c.Paliers[i];
    }

    private static DateTime Tranche(DateTime minute, int pasMinutes)
    {
        var pas = TimeSpan.TicksPerMinute * pasMinutes;
        return new DateTime(minute.Ticks - minute.Ticks % pas, DateTimeKind.Utc);
    }

    internal static string Etat(double? valeur, double attention, double alerte) =>
        valeur is null ? "" : valeur >= alerte ? "alerte" : valeur >= attention ? "attention" : "ok";

    /// <summary>Contrôles de santé de l'application (base, sauvegardes…), limités à 10 secondes.</summary>
    private async Task<IReadOnlyList<EtatSante>> SanteAsync(CancellationToken annulation)
    {
        if (services.GetService(typeof(HealthCheckService)) is not HealthCheckService sante) return Array.Empty<EtatSante>();
        using var delai = CancellationTokenSource.CreateLinkedTokenSource(annulation);
        delai.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var rapport = await sante.CheckHealthAsync(delai.Token);
            return rapport.Entries.Select(e => new EtatSante(e.Key, e.Value.Status.ToString(), e.Value.Description ?? e.Value.Exception?.Message,
                Math.Round(e.Value.Duration.TotalMilliseconds))).ToList();
        }
        catch (OperationCanceledException) when (!annulation.IsCancellationRequested)
        {
            return new[] { new EtatSante("sante", nameof(HealthStatus.Unhealthy), "Contrôles de santé trop longs (plus de 10 s).", 10_000) };
        }
    }

    /// <summary>Taille des fichiers de la base (SQL Server) ; null ailleurs ou sans le droit de la lire.</summary>
    private async Task<BaseDeDonnees> BaseAsync(CancellationToken annulation)
    {
        if (!bd.Database.IsRelational() || bd.Database.ProviderName?.Contains("SqlServer") != true) return new BaseDeDonnees(null, null);
        try
        {
            var fichiers = await bd.Database.SqlQueryRaw<TailleFichier>(
                "SELECT type_desc AS Type, CAST(SUM(CAST(size AS BIGINT)) * 8 / 1024.0 AS FLOAT) AS Mo FROM sys.database_files GROUP BY type_desc")
                .ToListAsync(annulation);
            return new BaseDeDonnees(fichiers.FirstOrDefault(f => f.Type == "ROWS")?.Mo, fichiers.FirstOrDefault(f => f.Type == "LOG")?.Mo);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new BaseDeDonnees(null, null);
        }
    }

}

/// <summary>Ligne lue dans sys.database_files.</summary>
internal sealed class TailleFichier
{
    public string Type { get; set; } = "";
    public double Mo { get; set; }
}
