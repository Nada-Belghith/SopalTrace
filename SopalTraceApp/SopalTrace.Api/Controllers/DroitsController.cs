using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SopalTrace.Api.Autorisation;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers;

/// <summary>Droits de l'utilisateur connecté (menu et boutons du front) et gestion des rôles.</summary>
[ApiController]
[Route("api/droits")]
public class DroitsController : ControllerBase
{
    private readonly IDroitsParRole _droits;
    private readonly IRolesEtDroitsService _service;

    public DroitsController(IDroitsParRole droits, IRolesEtDroitsService service)
    {
        _droits = droits;
        _service = service;
    }

    /// <summary>Le front s'en sert pour l'affichage ; chaque route vérifie de toute façon le droit.</summary>
    [Authorize]
    [HttpGet("miens")]
    public async Task<IActionResult> GetMesDroits()
    {
        var role = User.FindFirstValue(ClaimTypes.Role);
        return Ok(new { role, nomRole = await _service.NomAsync(role), droits = (await _droits.DeAsync(User)).Order() });
    }

    [Autoriser(Droits.RolesEtDroits.Consulter)]
    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles() => Ok(await _service.GetAsync());

    [Autoriser(Droits.RolesEtDroits.Creer)]
    [HttpPost("roles")]
    public async Task<IActionResult> Creer([FromBody] CreateRoleRequest request) => Ok(await _service.CreerAsync(request));

    [Autoriser(Droits.RolesEtDroits.Modifier)]
    [HttpPut("roles/{role}")]
    public async Task<IActionResult> Enregistrer(string role, [FromBody] SaveRoleRightsRequest request) =>
        Ok(await _service.EnregistrerAsync(role, request));

    [Autoriser(Droits.RolesEtDroits.Supprimer)]
    [HttpDelete("roles/{role}")]
    public async Task<IActionResult> Supprimer(string role)
    {
        await _service.SupprimerAsync(role);
        return NoContent();
    }
}
