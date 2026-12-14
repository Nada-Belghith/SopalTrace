using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Sopal.Performance;

/// <summary>
/// Enregistre en base, chaque minute, les compteurs des minutes terminées et l'état du serveur ; efface chaque jour les
/// mesures plus vieilles que <see cref="OptionsPerformance.JoursConservation"/>.
/// </summary>
public sealed class EcriturePerformance<TContexte>(IServiceScopeFactory portees, CollecteurPerformance collecteur,
    OptionsPerformance options, ILogger<EcriturePerformance<TContexte>> journal) where TContexte : DbContext
{
    private readonly Process _processus = Process.GetCurrentProcess();
    private TimeSpan _cpuPrecedent;
    private DateTime _instantPrecedent;

    /// <summary>Minutes terminées (toutes si <paramref name="tout"/>) et état du serveur. Une erreur est journalisée, jamais levée.</summary>
    public async Task EnregistrerAsync(bool tout = false, CancellationToken annulation = default)
    {
        var lignes = collecteur.Extraire(tout);
        var systeme = MesurerSysteme();
        try
        {
            using var portee = portees.CreateScope();
            var bd = portee.ServiceProvider.GetRequiredService<TContexte>();
            foreach (var (cle, c) in lignes)
            {
                var mesure = new PerfRequete
                {
                    Minute = cle.Minute, Methode = Tronquer(cle.Methode, 10), Route = Tronquer(cle.Route, 300), Nombre = c.Nombre,
                    Erreurs5xx = c.Erreurs5xx, Erreurs4xx = c.Erreurs4xx, DureeTotaleMs = c.DureeTotaleMs, DureeMaxMs = c.DureeMaxMs
                };
                mesure.Remplir(c.Paliers);
                bd.Add(mesure);
            }
            if (systeme != null) bd.Add(systeme);
            await bd.SaveChangesAsync(annulation);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            collecteur.Remettre(lignes);
            journal.LogWarning(ex, "Mesures de performance non enregistrées : nouvel essai à la minute suivante.");
        }
    }

    /// <summary>Efface les mesures plus vieilles que la durée de conservation.</summary>
    public async Task PurgerAsync(CancellationToken annulation = default)
    {
        var limite = collecteur.Horloge.GetUtcNow().UtcDateTime.AddDays(-options.JoursConservation);
        try
        {
            using var portee = portees.CreateScope();
            var bd = portee.ServiceProvider.GetRequiredService<TContexte>();
            var requetes = await bd.Set<PerfRequete>().Where(m => m.Minute < limite).ExecuteDeleteAsync(annulation);
            var systeme = await bd.Set<PerfSysteme>().Where(m => m.Minute < limite).ExecuteDeleteAsync(annulation);
            if (requetes + systeme > 0)
                journal.LogInformation("Mesures de performance de plus de {Jours} jours effacées : {Lignes} lignes.", options.JoursConservation, requetes + systeme);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            journal.LogWarning(ex, "Effacement des anciennes mesures de performance impossible : nouvel essai demain.");
        }
    }

    /// <summary>État du serveur sur la minute écoulée ; null au premier passage (pas encore de minute de référence pour le processeur).</summary>
    private PerfSysteme? MesurerSysteme()
    {
        _processus.Refresh();
        var maintenant = collecteur.Horloge.GetUtcNow().UtcDateTime;
        var cpu = _processus.TotalProcessorTime;
        PerfSysteme? mesure = null;
        if (_instantPrecedent != default && maintenant > _instantPrecedent)
        {
            var part = (cpu - _cpuPrecedent).TotalMilliseconds / ((maintenant - _instantPrecedent).TotalMilliseconds * Environment.ProcessorCount) * 100;
            mesure = new PerfSysteme
            {
                Minute = CollecteurPerformance.Minute(maintenant),
                Serveur = Tronquer(Environment.MachineName, 100),
                CpuPourcent = Math.Round(Math.Clamp(part, 0, 100), 1),
                MemoireMo = (int)(_processus.WorkingSet64 / (1024 * 1024)),
                TasGcMo = (int)(GC.GetGCMemoryInfo().HeapSizeBytes / (1024 * 1024)),
                Threads = ThreadPool.ThreadCount,
                FileAttente = (int)Math.Min(ThreadPool.PendingWorkItemCount, int.MaxValue),
                RequetesEnCours = collecteur.RequetesEnCours
            };
        }
        _cpuPrecedent = cpu;
        _instantPrecedent = maintenant;
        return mesure;
    }

    private static string Tronquer(string texte, int longueur) => texte.Length <= longueur ? texte : texte[..longueur];
}

/// <summary>Tâche de fond : enregistre au début de chaque minute, purge une fois par jour, vide tout à l'arrêt.</summary>
internal sealed class TacheEcriturePerformance<TContexte>(EcriturePerformance<TContexte> ecriture, CollecteurPerformance collecteur)
    : BackgroundService where TContexte : DbContext
{
    private DateTime _dernierePurge;

    protected override async Task ExecuteAsync(CancellationToken arret)
    {
        try
        {
            while (!arret.IsCancellationRequested)
            {
                var maintenant = collecteur.Horloge.GetUtcNow().UtcDateTime;
                // Quelques secondes après le changement de minute : les requêtes de la minute écoulée sont terminées.
                var prochaine = CollecteurPerformance.Minute(maintenant).AddMinutes(1).AddSeconds(2);
                await Task.Delay(prochaine - maintenant, collecteur.Horloge, arret);
                await ecriture.EnregistrerAsync(annulation: arret);
                if (_dernierePurge.Date != prochaine.Date)
                {
                    _dernierePurge = prochaine;
                    await ecriture.PurgerAsync(arret);
                }
            }
        }
        catch (OperationCanceledException) when (arret.IsCancellationRequested) { }
    }

    public override async Task StopAsync(CancellationToken annulation)
    {
        await base.StopAsync(annulation);
        await ecriture.EnregistrerAsync(tout: true);
    }
}
