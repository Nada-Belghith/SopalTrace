namespace Sopal.Performance;

/// <summary>
/// Durées des requêtes rangées par palier, comme les histogrammes de Prometheus : les percentiles s'en déduisent par
/// interpolation dans le palier, avec une précision suffisante pour un tableau de bord.
/// </summary>
public static class Histogramme
{
    /// <summary>Bornes hautes (ms) des 10 premiers paliers ; le 11e reçoit tout le reste.</summary>
    public static readonly int[] Bornes = { 10, 25, 50, 100, 250, 500, 1000, 2000, 5000, 10000 };

    public const int NombrePaliers = 11;

    /// <summary>
    /// Seuil de l'Apdex (norme Apdex : 500 ms par défaut). Satisfaisant jusqu'à T, tolérable jusqu'à 4T, frustrant au-delà ;
    /// T et 4T sont des bornes de palier pour un calcul exact.
    /// </summary>
    public const int SeuilApdexMs = 500;

    public static int Palier(long dureeMs)
    {
        for (var i = 0; i < Bornes.Length; i++)
            if (dureeMs <= Bornes[i]) return i;
        return Bornes.Length;
    }

    /// <summary>Durée (ms) sous laquelle se trouve la part <paramref name="q"/> des requêtes (0,95 pour le p95) ; null sans requête.</summary>
    public static int? Percentile(IReadOnlyList<long> paliers, double q, int dureeMaxMs)
    {
        var total = paliers.Sum();
        if (total == 0) return null;
        var rang = q * total;
        long cumul = 0;
        for (var i = 0; i < paliers.Count; i++)
        {
            if (paliers[i] == 0) continue;
            if (cumul + paliers[i] >= rang)
            {
                var bas = i == 0 ? 0 : Bornes[i - 1];
                var haut = i < Bornes.Length ? Bornes[i] : Math.Max(bas, dureeMaxMs);
                var valeur = bas + (haut - bas) * (rang - cumul) / paliers[i];
                return (int)Math.Round(Math.Min(valeur, Math.Max(dureeMaxMs, 1)));
            }
            cumul += paliers[i];
        }
        return dureeMaxMs;
    }

    /// <summary>
    /// Indice Apdex entre 0 et 1 : (satisfaisantes + tolérables / 2) / total. Une réponse en erreur (5xx) est frustrante
    /// quelle que soit sa durée : les erreurs sont retirées des réponses rapides d'abord. Null sans requête.
    /// </summary>
    public static double? Apdex(IReadOnlyList<long> paliers, long erreurs)
    {
        var total = paliers.Sum();
        if (total == 0) return null;
        var t = Array.IndexOf(Bornes, SeuilApdexMs);
        var t4 = Array.IndexOf(Bornes, 4 * SeuilApdexMs);
        long satisfaisantes = 0, tolerables = 0;
        for (var i = 0; i < paliers.Count; i++)
        {
            if (i <= t) satisfaisantes += paliers[i];
            else if (i <= t4) tolerables += paliers[i];
        }
        var retirees = Math.Min(erreurs, satisfaisantes);
        satisfaisantes -= retirees;
        tolerables = Math.Max(0, tolerables - (erreurs - retirees));
        return Math.Round((satisfaisantes + tolerables / 2.0) / total, 3);
    }
}
