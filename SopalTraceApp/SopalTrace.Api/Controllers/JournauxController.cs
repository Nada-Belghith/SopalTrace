using Microsoft.AspNetCore.Mvc;
using Sopal.Audit;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Infrastructure.Audit;

namespace SopalTrace.Api.Controllers;

/// <summary>Écran « Journaux » : qui a fait quoi (module Sopal.Audit) et qui s'est connecté. Lecture seule.</summary>
[Autoriser(Droits.Journaux.Consulter)]
[ApiController]
[Route("api/journaux")]
public class JournauxController(IConsultationAudit audit, IUserAdministrationService utilisateurs, ExportJournaux export) : ControllerBase
{
    private const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("modifications")]
    public async Task<IActionResult> Modifications([FromQuery] RechercheAudit recherche) => Ok(await audit.RechercherAsync(recherche));

    [HttpGet("modifications/{id:long}")]
    public async Task<IActionResult> Modification(long id) => await audit.DetailAsync(id) is { } detail ? Ok(detail) : NotFound();

    /// <summary>Types d'objets présents dans le journal, pour le filtre.</summary>
    [HttpGet("objets")]
    public async Task<IActionResult> Objets() => Ok(await audit.ObjetsAsync());

    [HttpGet("modifications/export")]
    public async Task<IActionResult> ExporterModifications([FromQuery] RechercheAudit recherche) =>
        File(await export.ModificationsAsync(recherche), Excel, $"Modifications_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");

    [HttpGet("connexions")]
    public async Task<IActionResult> Connexions([FromQuery] ConnectionLogCriteria criteres) => Ok(await utilisateurs.GetConnectionLogAsync(criteres));

    [HttpGet("connexions/export")]
    public async Task<IActionResult> ExporterConnexions([FromQuery] ConnectionLogCriteria criteres) =>
        File(await export.ConnexionsAsync(criteres), Excel, $"Connexions_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
}
