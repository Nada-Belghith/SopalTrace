using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Interfaces;

public interface IMagasinRepository
{
    /// <summary>OF avec son article (et sa nature) et ses besoins (nomenclature) avec leurs articles.</summary>
    Task<MfgheadOrdreFabrication?> GetOfAvecNomenclatureAsync(string numeroOf);

    /// <summary>Préparation non annulée de l'OF, avec ses lots.</summary>
    Task<MagPreparationOf?> GetPreparationActiveAsync(string numeroOf);
    Task<MagPreparationOf?> GetPreparationAsync(Guid id);
    void AjouterPreparation(MagPreparationOf preparation);
    void AjouterLot(MagPreparationOfLot lot);
    void SupprimerLot(MagPreparationOfLot lot);

    /// <summary>Réception Sage de ce n° pour cet article (le n° de lot d'un composant acheté).</summary>
    Task<Reception?> GetReceptionAsync(string numeroReception, string codeArticle);

    /// <summary>Demandes de scan en attente (d'un OF, ou de tous si null), les plus anciennes d'abord.</summary>
    Task<List<MagDemandeScan>> GetDemandesEnAttenteAsync(string? numeroOf = null);
    void AjouterDemande(MagDemandeScan demande);

    /// <summary>
    /// Premier lot d'un composant scanné après des lignes du registre de traçabilité de l'OF : il est ajouté aux lignes
    /// valides qui n'ont pas encore ce composant (depuis la 1re ligne).
    /// </summary>
    Task CompleterRegistreAsync(string numeroOf, string codeArticle, string designation, string lot);

    /// <summary>Le composant a déjà au moins un lot scanné pour l'OF (préparations non annulées).</summary>
    Task<bool> ComposantDejaScanneAsync(string numeroOf, string codeArticle);

    Task<Sdelivery?> GetBlAsync(string numeroBl);
    /// <summary>Expédition du BL avec ses OF (et leurs articles).</summary>
    Task<MagExpeditionBl?> GetExpeditionDuBlAsync(string numeroBl);
    Task<MagExpeditionBl?> GetExpeditionAsync(Guid id);
    void AjouterExpedition(MagExpeditionBl expedition);
    void AjouterOfExpedie(MagExpeditionBlScanOf scan);
    void SupprimerOfExpedie(MagExpeditionBlScanOf scan);

    /// <summary>Toutes les opérations de la gamme de l'OF ont une exécution clôturée et aucune n'est encore ouverte.</summary>
    Task<bool> ProductionTermineeAsync(string numeroOf);

    Task SaveChangesAsync();
}
