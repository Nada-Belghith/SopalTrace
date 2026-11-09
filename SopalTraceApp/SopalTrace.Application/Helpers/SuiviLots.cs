using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Helpers;

/// <summary>
/// Origine du lot d'un composant de la nomenclature :
/// * semi-fini fabriqué chez Sopal (corps, volant, piston) : son lot est un n° d'OF, pas de réception ;
/// * composant acheté : son lot est un n° de réception Sage, contrôlé au scan.
/// </summary>
public static class SuiviLots
{
    /// <summary>
    /// Servi par le magasin : tout sauf les semi-finis (corps, volant) qui arrivent de l'atelier qui les fabrique ;
    /// le piston, semi-fini lui aussi, passe par le magasin.
    /// </summary>
    public static bool ServiParMagasin(Article? article) =>
        article is not { TypeArticle: "SF" } a || a.NatureArticleCode == NaturesArticle.Piston;

    public static bool EstFabrique(Article? article) =>
        article is { TypeArticle: "SF" } || article?.NatureArticleCode == NaturesArticle.Piston;

    /// <summary>Le lot scanné doit être une réception Sage acceptée (A, AD) ou confirmée (Q).</summary>
    public static bool ControleReception(Article? article) => article != null && !EstFabrique(article);
}
