using Microsoft.AspNetCore.Http;

namespace Sopal.Performance;

/// <summary>Réglages du suivi ; les valeurs par défaut sont celles d'usage courant pour une application de gestion.</summary>
public sealed class OptionsPerformance
{
    /// <summary>Adresses non mesurées (sondes de supervision, fichiers techniques). Comparées au début du chemin.</summary>
    public List<string> CheminsIgnores { get; } = new() { "/api/health" };

    /// <summary>Utilisateur de la requête, pour compter les utilisateurs actifs ; null : non compté.</summary>
    public Func<HttpContext, string?>? Utilisateur { get; set; }

    /// <summary>Mesures gardées en base (jours) ; les plus anciennes sont effacées chaque jour.</summary>
    public int JoursConservation { get; set; } = 90;

    public SeuilsPerformance Seuils { get; } = new();
}

/// <summary>
/// Seuils « attention » puis « alerte » de chaque indicateur. Défauts : SRE de Google (taux d'erreur), norme Apdex
/// (0,85 « bon », 0,70 « passable »), temps de réponse perçu (1 s : l'utilisateur attend ; 3 s : il décroche).
/// </summary>
public sealed class SeuilsPerformance
{
    public double TauxErreurAttention { get; set; } = 1;
    public double TauxErreurAlerte { get; set; } = 5;
    public int P95AttentionMs { get; set; } = 1000;
    public int P95AlerteMs { get; set; } = 3000;
    public double ApdexAttention { get; set; } = 0.85;
    public double ApdexAlerte { get; set; } = 0.70;
    public double CpuAttention { get; set; } = 70;
    public double CpuAlerte { get; set; } = 90;
    public int FileAttenteAttention { get; set; } = 10;
    public int FileAttenteAlerte { get; set; } = 100;
}
