using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SopalTrace.Infrastructure.Services;

/// <summary>
/// Fait passer /api/health en « Degraded » quand les sauvegardes automatiques (deploy/scripts-sauvegarde) sont en retard.
/// Lit l'historique que SQL Server tient lui-même (msdb), donc aucun fichier ni table à maintenir.
/// Actif seulement si <c>Sauvegardes:Surveiller=true</c> (serveur) : un poste de développement n'a pas de sauvegardes.
/// </summary>
public class SanteSauvegardes : IHealthCheck
{
    /// <summary>Complète chaque nuit : retard au-delà de 26 heures (une nuit manquée plus une marge).</summary>
    public const int MinutesMaxComplete = 26 * 60;
    /// <summary>Journal toutes les 15 minutes : retard au-delà d'une heure.</summary>
    public const int MinutesMaxJournal = 60;
    /// <summary>Test de restauration chaque dimanche : retard au-delà de 8 jours.</summary>
    public const int MinutesMaxTest = 8 * 24 * 60;

    // Âges en minutes calculés par SQL Server : pas d'écart de fuseau horaire entre l'API et la base.
    private const string Requete = @"
SELECT d.recovery_model_desc,
       DATEDIFF(minute, (SELECT MAX(backup_finish_date) FROM msdb.dbo.backupset WHERE database_name = d.name AND type = 'D'), GETDATE()),
       DATEDIFF(minute, (SELECT MAX(backup_finish_date) FROM msdb.dbo.backupset WHERE database_name = d.name AND type = 'L'), GETDATE()),
       DATEDIFF(minute, (SELECT MAX(restore_date) FROM msdb.dbo.restorehistory
                         WHERE destination_database_name = d.name + '_TestRestauration'), GETDATE())
FROM sys.databases d WHERE d.database_id = DB_ID();";

    private readonly string _connexion;

    public SanteSauvegardes(string connexion) => _connexion = connexion;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var cnx = new SqlConnection(_connexion);
            await cnx.OpenAsync(cancellationToken);
            await using var cmd = new SqlCommand(Requete, cnx);
            await using var lecteur = await cmd.ExecuteReaderAsync(cancellationToken);
            if (!await lecteur.ReadAsync(cancellationToken))
                return HealthCheckResult.Degraded("Base introuvable pour vérifier les sauvegardes.");
            int? Age(int i) => lecteur.IsDBNull(i) ? null : lecteur.GetInt32(i);
            var (sain, message) = Evaluer(lecteur.GetString(0), Age(1), Age(2), Age(3));
            return sain ? HealthCheckResult.Healthy(message) : HealthCheckResult.Degraded(message);
        }
        catch (SqlException ex)
        {
            // Le compte de l'API ne lit pas msdb : voir installer-sauvegardes.ps1 -CompteApplication.
            return HealthCheckResult.Degraded("Historique des sauvegardes illisible : " + ex.Message);
        }
    }

    /// <summary>Règle seule, sans base : âges en minutes (null = jamais).</summary>
    public static (bool Sain, string Message) Evaluer(string recuperation, int? ageComplete, int? ageJournal, int? ageTest)
    {
        var retards = new List<string>();
        if (ageComplete is null || ageComplete > MinutesMaxComplete)
            retards.Add(ageComplete is null ? "aucune sauvegarde complète" : $"dernière sauvegarde complète il y a {ageComplete / 60} h");
        if (recuperation == "FULL" && (ageJournal is null || ageJournal > MinutesMaxJournal))
            retards.Add(ageJournal is null ? "aucune sauvegarde du journal" : $"dernière sauvegarde du journal il y a {ageJournal} min");
        if (recuperation == "SIMPLE")
            retards.Add("base en mode SIMPLE (retour seulement à la dernière sauvegarde complète)");
        if (ageTest is null || ageTest > MinutesMaxTest)
            retards.Add(ageTest is null ? "aucun test de restauration" : $"dernier test de restauration il y a {ageTest / 1440} jours");

        return retards.Count == 0
            ? (true, $"Sauvegardes à jour (complète il y a {ageComplete / 60} h, journal il y a {ageJournal} min).")
            : (false, "Sauvegardes : " + string.Join(" ; ", retards) + ".");
    }
}
