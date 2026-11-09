using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Application.Rapports.Execution;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers.Execution;

/// <summary>
/// Consultation à l'écran des résultats d'assemblage d'une équipe sur un poste : mêmes valeurs que la fiche PDF
/// (contrôles de lot, tableau horaire des contrôles de production, fin de poste), sans générer de document.
/// </summary>
[Route("api/operateur/plan-assemblage")]
[ApiController]
[Authorize(Roles = RolesApp.Admin + "," + RolesApp.Operateur + "," + RolesApp.ResponsableQualite + "," + RolesApp.SuperviseurQualite)]
public class ResultatsAssemblageController : ControllerBase
{
    private readonly DefinitionRapportResultatsAssemblage _definition;

    public ResultatsAssemblageController(IEnumerable<IDefinitionRapportExecution> definitions) =>
        _definition = definitions.OfType<DefinitionRapportResultatsAssemblage>().First();

    /// <summary>Document du poste pour la journée, commun à toutes les équipes (pas un document par équipe).</summary>
    [HttpGet("{statutId:guid}/resultats")]
    public async Task<IActionResult> GetResultats(Guid statutId)
    {
        var d = await _definition.ChargerPosteDuJourAsync(statutId);
        if (d == null) return NotFound(new { message = "Aucun résultat d'assemblage pour ce document." });

        return Ok(new
        {
            champs = d.Champs,
            sections = d.Sections.Select(s => new
            {
                champs = s.Champs,
                lignes = s.Lignes.Select(l => l.Champs)
            })
        });
    }
}
