using SopalTrace.Domain.Constants;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.DTOs.QualityPlans.Hub;
using SopalTrace.Application.Interfaces;
using System;
using System.Threading.Tasks;


namespace SopalTrace.Api.Controllers;

// Écriture : le droit dépend du type et du statut du document, il est vérifié dans l'action.
[Autoriser(Droits.TableauBord.Documents, Droits.Documents.Consulter, Droits.ModelesFabrication.Consulter, Droits.PlansFabrication.Consulter,
    Droits.Structures.Consulter)]
[Route("api/hub")]
[ApiController]
public class HubController : ControllerBase
{
    private readonly IHubService _service;
    private readonly IDroitsParRole _droits;

    public HubController(IHubService service, IDroitsParRole droits)
    {
        _service = service;
        _droits = droits;
    }

    /// <summary>Compteurs du tableau de bord superviseur : documents génériques / spécifiques par statut et par type.</summary>
    [HttpGet("statistiques")]
    public async Task<IActionResult> GetStatistiques() => Ok(await _service.GetStatistiquesAsync());

    [HttpGet("modeles")]
    public async Task<IActionResult> GetTousLesModeles()
    {
        var data = await _service.GetTousLesModelesAsync();
        return Ok(new { success = true, data });
    }

    [HttpGet("plans")]
    public async Task<IActionResult> GetTousLesPlans()
    {
        var data = await _service.GetTousLesPlansAsync();
        return Ok(new { success = true, data });
    }

    [HttpGet("structures")]
    public async Task<IActionResult> GetToutesLesStructures()
    {
        var data = await _service.GetToutesLesStructuresAsync();
        return Ok(new { success = true, data });
    }

    /// <summary>
    /// Le type vient du document lui-même, pas de l'adresse : un droit sur un type ne doit pas agir sur un autre. Document
    /// introuvable : le type annoncé, l'action répond ensuite « introuvable ».
    /// </summary>
    private async Task<EtatDocumentDto> EtatAsync(string category, Guid id, string typeFabrication) =>
        await _service.GetEtatAsync(id) ?? new EtatDocumentDto(category.ToUpperInvariant() switch
        {
            "FAB" => typeFabrication,
            "VM" => TypesDocument.VerifMachine,
            "ECH" => TypesDocument.PlanEchantillonnage,
            _ => TypesDocument.PlanAssemblage
        }, null);

    private async Task<bool> PeutChangerStatutAsync(string category, Guid id, string typeFabrication, string statut)
    {
        var etat = await EtatAsync(category, id, typeFabrication);
        return await _droits.PossedeAsync(User, DroitsDocument.De(etat.TypeDocumentCode).PourStatut(etat.Statut, statut));
    }

    [HttpPut("modeles/{category}/{id}/statut")]
    public async Task<IActionResult> ChangerStatutModele(string category, Guid id, [FromQuery] string statut)
    {
        if (!await PeutChangerStatutAsync(category, id, TypesDocument.ModeleFabrication, statut)) return Forbid();
        if (statut != StatutsPlan.Actif && statut != StatutsPlan.Archive)
        {
            return BadRequest("Le statut doit être ACTIF ou ARCHIVE.");
        }

        var updated = await _service.ChangerStatutModeleAsync(category, id, statut);
        if (!updated)
        {
            return BadRequest("Catégorie inconnue ou modèle introuvable.");
        }

        return Ok(new { success = true, message = $"Le modèle a été passé en {statut}." });
    }

    [HttpPut("plans/{category}/{id}/statut")]
    public async Task<IActionResult> ChangerStatutPlan(string category, Guid id, [FromQuery] string statut)
    {
        if (!await PeutChangerStatutAsync(category, id, TypesDocument.PlanFabrication, statut)) return Forbid();
        if (statut != StatutsPlan.Actif && statut != StatutsPlan.Archive)
        {
            return BadRequest("Le statut doit être ACTIF ou ARCHIVE.");
        }

        var updated = await _service.ChangerStatutPlanAsync(category, id, statut);
        if (!updated)
        {
            return BadRequest("Catégorie inconnue, plan introuvable ou action non autorisée (ex: archivage d'un brouillon). ");
        }

        return Ok(new { success = true, message = $"Le plan a été passé en {statut}." });
    }

    [HttpDelete("plans/{category}/{id}")]
    public async Task<IActionResult> SupprimerBrouillonPlan(string category, Guid id)
    {
        var etat = await EtatAsync(category, id, TypesDocument.PlanFabrication);
        if (DroitsDocument.De(etat.TypeDocumentCode).Supprimer is not { } droit || !await _droits.PossedeAsync(User, droit)) return Forbid();

        var deleted = await _service.SupprimerBrouillonPlanAsync(category, id);
        if (!deleted)
        {
            return BadRequest("Catégorie inconnue, plan introuvable ou plan non brouillon.");
        }

        return Ok(new { success = true, message = "Le brouillon a été retiré de la liste." });
    }
}
