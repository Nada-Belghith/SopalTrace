using System;
using System.Collections.Generic;

namespace SopalTrace.Domain.Entities;

public partial class MagPreparationOfLot
{
    public Guid Id { get; set; }

    public Guid PreparationOfid { get; set; }

    public string CodeArticle { get; set; } = null!;

    public string NumeroLotScanne { get; set; } = null!;

    public decimal? Quantite { get; set; }

    public string? QualityControlReport { get; set; }

    public string? ScannedContent { get; set; }

    public DateTime? DateScan { get; set; }

    /// <summary>Statut de contrôle de la réception au scan (A, AD, Q confirmé) ; null hors composant acheté.</summary>
    public string? StatutReception { get; set; }

    public virtual Article CodeArticleNavigation { get; set; } = null!;

    public virtual MagPreparationOf PreparationOf { get; set; } = null!;
}
