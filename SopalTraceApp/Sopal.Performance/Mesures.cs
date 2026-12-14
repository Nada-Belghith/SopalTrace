namespace Sopal.Performance;

/// <summary>
/// Requêtes d'une route pendant une minute (UTC) : nombre, erreurs, durée totale et maximale, et répartition des durées
/// par palier (<see cref="Histogramme"/>). Les paliers s'additionnent : percentiles et Apdex se calculent sur n'importe
/// quelle période sans garder chaque requête.
/// </summary>
public class PerfRequete
{
    public long Id { get; set; }
    public DateTime Minute { get; set; }
    public string Methode { get; set; } = "";
    /// <summary>Modèle de la route (« api/documents/{id} »), jamais l'adresse réelle : pas d'identifiant ni de donnée.</summary>
    public string Route { get; set; } = "";
    public int Nombre { get; set; }
    public int Erreurs5xx { get; set; }
    public int Erreurs4xx { get; set; }
    public long DureeTotaleMs { get; set; }
    public int DureeMaxMs { get; set; }
    public int H00 { get; set; }
    public int H01 { get; set; }
    public int H02 { get; set; }
    public int H03 { get; set; }
    public int H04 { get; set; }
    public int H05 { get; set; }
    public int H06 { get; set; }
    public int H07 { get; set; }
    public int H08 { get; set; }
    public int H09 { get; set; }
    public int H10 { get; set; }

    internal void Remplir(int[] paliers)
    {
        (H00, H01, H02, H03, H04, H05) = (paliers[0], paliers[1], paliers[2], paliers[3], paliers[4], paliers[5]);
        (H06, H07, H08, H09, H10) = (paliers[6], paliers[7], paliers[8], paliers[9], paliers[10]);
    }
}

/// <summary>État d'un serveur d'API à une minute (UTC) : processeur, mémoire, file d'attente.</summary>
public class PerfSysteme
{
    public long Id { get; set; }
    public DateTime Minute { get; set; }
    public string Serveur { get; set; } = "";
    /// <summary>Part du processeur de la machine utilisée par l'API pendant la minute écoulée.</summary>
    public double CpuPourcent { get; set; }
    public int MemoireMo { get; set; }
    public int TasGcMo { get; set; }
    public int Threads { get; set; }
    /// <summary>Travaux en attente d'un thread : au-delà de quelques-uns, le serveur sature.</summary>
    public int FileAttente { get; set; }
    public int RequetesEnCours { get; set; }
}
