namespace SopalTrace.Application.Interfaces;

/// <summary>
/// Mémoire des accès Windows : l'identité étant vérifiée à chaque requête, elle évite une lecture en base et une ligne
/// de journal par appel d'API.
/// </summary>
public interface IMemoireAccesWindows
{
    /// <summary>
    /// Profil gardé 30 secondes au plus par compte. Un refus n'est jamais gardé : un accès accordé s'ouvre aussitôt.
    /// Les requêtes simultanées d'un même compte attendent la première vérification.
    /// </summary>
    Task<ResultatAccesWindows> ObtenirAsync(string compteWindows, Func<Task<ResultatAccesWindows>> verifier);

    /// <summary>Vrai à la première requête d'un compte, puis seulement après 30 minutes sans aucune requête.</summary>
    bool EstNouvelleSession(string compteWindows);

    /// <summary>Faux si le même refus vient d'être journalisé (30 secondes).</summary>
    bool DoitJournaliserRefus(string refus);

    /// <summary>Compte modifié par l'administrateur, ou déconnexion : tout est relu à la requête suivante.</summary>
    void Oublier(Guid userId);
}
