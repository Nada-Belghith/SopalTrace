using System;

namespace SopalTrace.Domain.Entities;

/// <summary>Article de la nomenclature d'un OF que l'opérateur demande au magasin de scanner.</summary>
public partial class MagDemandeScan
{
    public Guid Id { get; set; }

    public string NumeroOf { get; set; } = null!;

    public string CodeArticle { get; set; } = null!;

    public string? PosteCode { get; set; }

    public string MatriculeDemandeur { get; set; } = null!;

    public DateTime DateDemande { get; set; }

    public string Statut { get; set; } = null!;

    public DateTime? DateServie { get; set; }

    public virtual Article CodeArticleNavigation { get; set; } = null!;
}
