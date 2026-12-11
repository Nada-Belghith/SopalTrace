namespace Sopal.Audit;

/// <summary>Une ligne du journal : ce qui a changé sur un enregistrement. Jamais modifiée ni supprimée (trigger en base).</summary>
public class AuditLog
{
    public long Id { get; set; }

    /// <summary>Commun à toutes les lignes d'une même requête : une action de l'utilisateur = une opération.</summary>
    public Guid? OperationId { get; set; }

    /// <summary>Fonction de l'application utilisée, selon <see cref="OptionsAudit.Operation"/>.</summary>
    public string? Operation { get; set; }

    public string TableName { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public string? EntityLabel { get; set; }

    /// <summary>Enregistrement principal (le document d'une ligne de document) ; lui-même s'il n'est rattaché à rien.</summary>
    public string? RootTable { get; set; }
    public string? RootId { get; set; }
    public string? RootLabel { get; set; }

    /// <summary>Voir <see cref="ActionsAudit"/>.</summary>
    public string Action { get; set; } = null!;

    /// <summary>JSON : { champ: { avant, apres } } pour une modification, { champ: valeur } sinon.</summary>
    public string Changes { get; set; } = "{}";

    public string? UserId { get; set; }
    public string? IpAddress { get; set; }
    public DateTime OccurredAt { get; set; }
}

public static class ActionsAudit
{
    public const string Creation = "INSERT";
    public const string Modification = "UPDATE";
    public const string Suppression = "DELETE";
    /// <summary>Action refusée, faute de droit (403).</summary>
    public const string Refus = "REFUS";
    /// <summary>Fichier téléchargé.</summary>
    public const string Export = "EXPORT";
}
