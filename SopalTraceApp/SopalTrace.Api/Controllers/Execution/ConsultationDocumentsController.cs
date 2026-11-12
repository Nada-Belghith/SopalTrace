using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Interfaces.Execution;
using SopalTrace.Application.Rapports.Execution;
using SopalTrace.Application.Services;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers.Execution;

/// <summary>
/// Consultation à l'écran des documents remplis par les opérateurs (vérification machine, fiche d'échantillonnage,
/// résultat du contrôle au poste), en lecture seule : le responsable qualité les suit même pendant l'OF. Mêmes données
/// que les écrans des opérateurs ; aucune écriture ici.
/// </summary>
[Route("api/consultation")]
[ApiController]
[Authorize(Roles = RolesApp.Admin + "," + RolesApp.Operateur + "," + RolesApp.ResponsableQualite + "," + RolesApp.SuperviseurQualite)]
public class ConsultationDocumentsController : ControllerBase
{
    private readonly IDonneesExecutionRepository _donnees;

    public ConsultationDocumentsController(IDonneesExecutionRepository donnees) => _donnees = donnees;

    [HttpGet("verif-machine/{statutId:guid}")]
    public async Task<IActionResult> VerifMachine(Guid statutId, [FromServices] IVerifMachineExecutionService service) =>
        Ok(await service.GetExecVerifMachineAsync(statutId));

    [HttpGet("rc-poste/{statutId:guid}")]
    public async Task<IActionResult> ResultatControlePoste(Guid statutId, [FromServices] IExecRcPosteService service)
    {
        var dto = await service.GetPlanByStatutIdAsync(statutId);
        if (dto == null) return NotFound(new { message = "Résultat du contrôle au poste introuvable." });
        // Consultation : jamais de saisie depuis cet écran.
        dto.PeutSaisir = false;
        dto.MotifLectureSeule = "Consultation.";
        return Ok(dto);
    }

    [HttpGet("echantillonnage/{statutId:guid}")]
    public async Task<IActionResult> Echantillonnage(Guid statutId, [FromServices] IExecEchantillonnageService service)
    {
        var statut = await _donnees.GetStatutAsync(statutId);
        if (statut == null || statut.TypeDocument != TypesDocumentExecution.Echantillonnage)
            return NotFound(new { message = "Fiche d'échantillonnage introuvable." });
        var fiche = await service.GetPlanPourOfAsync(statut.ExecControleOfId, statut.PosteCode);
        return fiche == null ? NotFound(new { message = "Fiche d'échantillonnage introuvable." }) : Ok(fiche);
    }
}
