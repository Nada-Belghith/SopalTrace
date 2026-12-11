using SopalTrace.Application.DTOs.QualityPlans.Hub;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SopalTrace.Application.Interfaces;

public interface IHubService
{
    Task<IReadOnlyList<HubModeleDto>> GetTousLesModelesAsync();
    Task<HubStatistiquesDto> GetStatistiquesAsync();
    /// <summary>Type et statut d'un document, pour savoir quel droit il demande ; null s'il n'existe pas.</summary>
    Task<EtatDocumentDto?> GetEtatAsync(Guid id);
    Task<bool> ChangerStatutModeleAsync(string category, Guid id, string statut);
    Task<IReadOnlyList<HubPlanDto>> GetTousLesPlansAsync();
    Task<IReadOnlyList<HubPlanDto>> GetToutesLesStructuresAsync();
    Task<bool> ChangerStatutPlanAsync(string category, Guid id, string statut);
    Task<bool> SupprimerBrouillonPlanAsync(string category, Guid id);
}