namespace SopalTrace.Application.Interfaces;

/// <summary>
/// Accès par session Windows : l'identité est déjà prouvée par Kerberos (couche API) ; ce service décide, à chaque
/// requête, si elle correspond à un accès SopalTrace. Il n'ouvre aucune session : ni JWT ni jeton de rafraîchissement.
/// </summary>
public interface IAuthWindowsService
{
    /// <param name="nomAuthentifie">Nom fourni par le serveur (« DOMAINE\compte » ou « compte@ROYAUME »).</param>
    /// <param name="protocole">Protocole réellement utilisé : « Kerberos » ou « NTLM ».</param>
    Task<ResultatAccesWindows> VerifierAsync(string? nomAuthentifie, string? protocole);
}

public enum StatutConnexionWindows
{
    Reussie,
    /// <summary>NTLM (ou protocole inconnu) alors que seul Kerberos est accepté.</summary>
    ProtocoleRefuse,
    /// <summary>Domaine absent de Auth:Windows:Domaines, ou nom mal formé.</summary>
    DomaineNonAutorise,
    /// <summary>Aucun compte SopalTrace associé à ce compte Windows.</summary>
    CompteNonAssocie,
    /// <summary>Compte associé mais désactivé, non activé ou inactif dans l'ERP.</summary>
    CompteDesactive
}

/// <summary>Utilisateur reconnu par sa session Windows. Le rôle vient de SopalTrace, jamais de l'AD ni de l'ERP.</summary>
public sealed record ProfilWindows(Guid Id, string Matricule, string NomComplet, string Role, string CompteWindows);

/// <summary>Décision pour une requête ; le profil n'est renseigné que si l'accès est accordé.</summary>
public sealed record ResultatAccesWindows(StatutConnexionWindows Statut, string? CompteWindows, ProfilWindows? Profil = null);
