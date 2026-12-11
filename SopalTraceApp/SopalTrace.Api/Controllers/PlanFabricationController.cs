using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.DTOs.QualityPlans.Fabrication;
using SopalTrace.Application.DTOs.QualityPlans.Documents;
using SopalTrace.Application.Interfaces;
using System;
using System.Threading.Tasks;

using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers;

/// <summary>Plans de fabrication par article. Les erreurs sont journalisées et traduites par ExceptionMiddleware.</summary>
[Autoriser(Droits.PlansFabrication.Consulter)]
[ApiController]
[Route("api/[controller]")]
public class PlanFabricationController : ControllerBase
{
    private readonly IPlanFabricationService _planService;
    private readonly IHubService _hub;
    private readonly IDroitsParRole _droits;

    public PlanFabricationController(IPlanFabricationService planService, IHubService hub, IDroitsParRole droits)
    {
        _planService = planService;
        _hub = hub;
        _droits = droits;
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var plan = await _planService.GetPlanByIdAsync(id);
        if (plan == null) return NotFound("Plan non trouvé.");
        return Ok(plan);
    }

    [HttpGet]
    public async Task<IActionResult> GetByFilters(
        [FromQuery] string? natureComposantCode = null,
        [FromQuery] string? operationCode = null,
        [FromQuery] string? familleProduitCode = null,
        [FromQuery] string? statut = null,
        [FromQuery] string? codeArticleSageVersionne = null)
    {
        return Ok(await _planService.GetPlansByFiltersAsync(natureComposantCode, operationCode, familleProduitCode, statut, codeArticleSageVersionne));
    }

    [Autoriser(Droits.PlansFabrication.Creer)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePlanFabricationRequestDto request)
    {
        var id = await _planService.CreatePlanAsync(request);
        return Ok(new { id });
    }

    [Autoriser(Droits.PlansFabrication.Modifier)]
    [HttpPost("nouvelle-version")]
    public async Task<IActionResult> NouvelleVersion([FromBody] NouvelleVersionPlanFabricationRequestDto request)
    {
        var id = await _planService.CreateNewVersionAsync(request);
        return Ok(new { id });
    }

    [Autoriser(Droits.PlansFabrication.Modifier)]
    [HttpPost("{id}/upgrade")]
    public async Task<IActionResult> UpgradePlanArchive(Guid id)
    {
        var newId = await _planService.UpgradeArchivedPlanAsync(id);
        return Ok(new { id = newId });
    }

    /// <summary>Un brouillon s'enregistre aussi avec le droit de créer : sa création n'est pas terminée.</summary>
    [Autoriser(Droits.PlansFabrication.Creer, Droits.PlansFabrication.Modifier)]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePlanFabricationRequestDto request)
    {
        var etat = await _hub.GetEtatAsync(id);
        if (etat == null) return NotFound();
        if (!await _droits.PossedeAsync(User, DroitsDocument.De(etat.TypeDocumentCode).PourEnregistrer(etat.Statut))) return Forbid();

        var rowVersion = await _planService.UpdatePlanAsync(id, request);
        if (rowVersion == null) return NotFound();
        return Ok(new { success = true, rowVersion });
    }

    [Autoriser(Droits.PlansFabrication.Supprimer)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var success = await _planService.DeletePlanAsync(id);
        if (!success) return NotFound();
        return Ok(new { success = true });
    }
}
