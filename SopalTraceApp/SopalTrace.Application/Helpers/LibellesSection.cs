using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Helpers;

/// <summary>
/// Règle unique du libellé d'une section de plan, appliquée à l'enregistrement (serveur) et à l'affichage (front,
/// utils/sectionTitleUtils.js → titreSection) :
/// <list type="bullet">
/// <item>section typée : titre du type de section (TypeSection.Libelle, ou TypeSection.LibelleProduitFini dans un
/// plan de produit fini) + « (périodicité) » si une périodicité est choisie ;</item>
/// <item>section sans type : le titre libre saisi.</item>
/// </list>
/// </summary>
public static class LibellesSection
{
    public const string Prefixe = "Caractéristiques à contrôler";
    private const int LongueurMaximale = 300;

    /// <summary>
    /// Titre du type de section pour ce type de document : LibelleProduitFini dans un plan de produit fini, Libelle
    /// ailleurs. Null = type non proposé dans ce document (la section garde alors son titre saisi).
    /// </summary>
    public static string? TitreType(TypeSection type, string? typeDocumentCode)
        => typeDocumentCode == TypesDocument.PlanProduitFini ? type.LibelleProduitFini : type.Libelle;

    public static string Construire(string? libelleType, string? libellePeriodicite, string? titreLibre)
    {
        string titre;
        if (!string.IsNullOrWhiteSpace(libelleType))
        {
            titre = libelleType.Trim();
            if (!string.IsNullOrWhiteSpace(libellePeriodicite))
                titre += $" ({libellePeriodicite.Trim()})";
        }
        else
        {
            titre = string.IsNullOrWhiteSpace(titreLibre) ? Prefixe : titreLibre.Trim();
        }
        return TexteReference.Tronquer(titre, LongueurMaximale);
    }

    /// <summary>Libellé d'une périodicité (identique à PeriodiciteDto.Libelle et au front).</summary>
    public static string Periodicite(int nbrPieces, string unite, int? nbrHeures)
    {
        var pluriel = nbrPieces > 1 ? "s" : "";
        if (unite == "HEURE")
        {
            var heures = nbrHeures is null or 1 ? "heure" : $"{nbrHeures} heures";
            return nbrPieces == 100 ? $"100% des pièces / {heures}" : $"{nbrPieces} pièce{pluriel} / {heures}";
        }
        return unite == "ECHANTILLON" ? $"{nbrPieces} échantillon{pluriel}" : $"une série de {nbrPieces} pièce{pluriel}";
    }
}
