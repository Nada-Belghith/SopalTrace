using System;

namespace SopalTrace.Domain.Entities;

/// <summary>
/// Copie Sage : réception d'un achat. Le n° de réception est le n° de lot du composant acheté ; un même n° peut couvrir
/// plusieurs articles reçus ensemble.
/// </summary>
public partial class Reception
{
    public string NumeroReception { get; set; } = null!;

    public string CodeArticle { get; set; } = null!;

    public DateTime? DateReception { get; set; }

    public decimal? Quantite { get; set; }

    /// <summary>Q pas encore contrôlé, A accepté, AD accepté par dérogation, R refusé.</summary>
    public string StatutControle { get; set; } = null!;

    public virtual Article CodeArticleNavigation { get; set; } = null!;
}
