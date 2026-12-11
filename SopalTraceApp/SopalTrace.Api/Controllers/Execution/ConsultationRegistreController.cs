using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.Interfaces.Execution;
using SopalTrace.Application.Rapports.Execution;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers.Execution;

/// <summary>
/// Consultation à l'écran du registre de traçabilité d'un poste (un seul registre pour toutes les équipes de l'OF),
/// en lecture seule : le responsable qualité suit les lignes même pendant l'OF. Aucune écriture ici.
/// </summary>
[Route("api/consultation/registre")]
[ApiController]
[Autoriser(Droits.Execution.Operer, Droits.Tracabilite.DocumentsRemplis, Droits.Tracabilite.DossierOf)]
public class ConsultationRegistreController : ControllerBase
{
    private readonly IDonneesExecutionRepository _donnees;
    private readonly ITracabiliteService _tracabilite;

    public ConsultationRegistreController(IDonneesExecutionRepository donnees, ITracabiliteService tracabilite)
    {
        _donnees = donnees;
        _tracabilite = tracabilite;
    }

    [HttpGet("{statutId:guid}")]
    public async Task<IActionResult> Get(Guid statutId)
    {
        var statut = await _donnees.GetStatutAsync(statutId);
        if (statut == null || statut.TypeDocument != TypesDocumentExecution.RegistreTracabilite || string.IsNullOrEmpty(statut.PosteCode))
            return NotFound(new { message = "Registre de traçabilité introuvable." });

        var registre = await _tracabilite.GetRegistreTracabiliteAsync(statut.ExecControleOfId, statut.PosteCode);
        return Ok(new
        {
            numeroOf = statut.NumeroOf,
            codeArticle = statut.CodeArticle,
            designationArticle = statut.DesignationArticle,
            posteCode = statut.PosteCode,
            estTermine = registre.EstTermine,
            composants = registre.ComposantsDisponibles,
            lignes = registre.LignesHistorique,
            confirmations = registre.Confirmations
        });
    }
}
