using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.DTOs.QualityPlans.Modeles;
using SopalTrace.Application.Interfaces;
using System;
using System.Threading.Tasks;

using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers;

/// <summary>Modèles de fabrication. Les erreurs sont journalisées et traduites par ExceptionMiddleware.</summary>
[Autoriser(Droits.ModelesFabrication.Consulter)]
[ApiController]
[Route("api/[controller]")]
public class ModeleFabricationController : ControllerBase
{
    private readonly IModeleFabricationService _modeleService;
    private readonly IDroitsParRole _droits;

    public ModeleFabricationController(IModeleFabricationService modeleService, IDroitsParRole droits)
    {
        _modeleService = modeleService;
        _droits = droits;
    }

    [HttpGet]
    public async Task<IActionResult> GetByFilters(
        [FromQuery] string? natureComposantCode = null,
        [FromQuery] string? operationCode = null,
        [FromQuery] string? familleProduitCode = null,
        [FromQuery] string? statut = null)
    {
        return Ok(await _modeleService.GetModelsByFiltersAsync(natureComposantCode, operationCode, familleProduitCode, statut));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var modele = await _modeleService.GetModelByIdAsync(id);
        if (modele == null) return NotFound("Modèle non trouvé.");
        return Ok(modele);
    }

    /// <summary>
    /// L'écran enregistre aussi par ici la nouvelle version d'un modèle : « modifier » suffit si cette combinaison
    /// (nature, opération, famille) a déjà un modèle ; le premier demande « créer ».
    /// </summary>
    [Autoriser(Droits.ModelesFabrication.Creer, Droits.ModelesFabrication.Modifier)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateModeleRequestDto request)
    {
        if (!await _droits.PossedeAsync(User, Droits.ModelesFabrication.Creer)
            && (await _modeleService.GetModelsByFiltersAsync(request.NatureComposantCode, request.OperationCode, request.FamilleProduitCode)).Count == 0)
            return Forbid();
        var id = await _modeleService.CreateModelAsync(request);
        return Ok(new { id });
    }

    [Autoriser(Droits.ModelesFabrication.Modifier)]
    [HttpPost("nouvelle-version")]
    public async Task<IActionResult> CreateNewVersion([FromBody] NouvelleVersionModeleRequestDto request)
    {
        var id = await _modeleService.CreateNewVersionAsync(request);
        return Ok(new { id });
    }

    [Autoriser(Droits.ModelesFabrication.Modifier)]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CreateModeleRequestDto request)
    {
        var rowVersion = await _modeleService.UpdateModelAsync(id, request);
        if (rowVersion == null) return NotFound();
        return Ok(new { success = true, rowVersion });
    }
}
