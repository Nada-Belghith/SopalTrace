namespace SopalTrace.Domain.Constants;

/// <summary>Statut du contrôle qualité d'une réception d'achat (copie Sage).</summary>
public static class StatutsReception
{
    /// <summary>Pas encore contrôlée : scan accepté seulement si le magasinier le confirme.</summary>
    public const string NonControlee = "Q";
    public const string Acceptee = "A";
    public const string AccepteeParDerogation = "AD";
    /// <summary>Refusée : jamais servie en production.</summary>
    public const string Refusee = "R";
}

/// <summary>Demande de scan adressée au magasin par l'opérateur.</summary>
public static class StatutsDemandeScan
{
    public const string EnAttente = "EN_ATTENTE";
    public const string Servie = "SERVIE";
}
