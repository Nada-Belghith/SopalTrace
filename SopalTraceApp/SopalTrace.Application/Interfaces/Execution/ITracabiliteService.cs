using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SopalTrace.Application.DTOs.Tracabilite;

namespace SopalTrace.Application.Interfaces.Execution
{
    public interface ITracabiliteService
    {
        /// <summary>Registre de l'OF vu depuis un poste : l'équipe qui saisit est celle qui tient le poste.</summary>
        Task<RegistreTracabiliteDto> GetRegistreTracabiliteAsync(Guid execControleOfId, string? posteCode = null);
        Task<RegistreTracabiliteRowDto> AddLigneTracabiliteAsync(AddRegistreTracabiliteDto dto, string matriculeOperateur);
        Task<bool> ValidateLotAsync(Guid execControleOfId, string typeArticle, string numeroLot);
        Task<List<string>> SearchLotsAsync(Guid execControleOfId, string typeArticle, string query);
        /// <summary>
        /// L'équipe en production confirme ses lots (avant sa fin de poste) ; <c>forcer</c> valide malgré des articles
        /// demandés au magasin pas encore scannés.
        /// </summary>
        Task ConfirmerEquipeAsync(Guid execControleOfId, string posteCode, string matriculeOperateur, bool forcer = false);
        /// <summary>Demande au magasin le scan de composants de la nomenclature (e-mail aux magasiniers).</summary>
        Task<List<ArticleNonScanneDto>> DemanderScanAsync(Guid execControleOfId, DemandeScanRequestDto dto, string matriculeOperateur);
        /// <summary>Annule une ligne erronée (gardée dans l'historique avec son motif).</summary>
        Task AnnulerLigneAsync(Guid ligneId, string raison, string matriculeOperateur);
    }
}
