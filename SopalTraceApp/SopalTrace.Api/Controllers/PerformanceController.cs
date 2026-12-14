using Microsoft.AspNetCore.Mvc;
using Sopal.Performance;
using SopalTrace.Api.Autorisation;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Api.Controllers;

/// <summary>Écran « Performance » : trafic, erreurs, temps de réponse et état des serveurs (module Sopal.Performance). Lecture seule.</summary>
[Autoriser(Droits.Performance.Consulter)]
[ApiController]
[Route("api/performance")]
public class PerformanceController(IConsultationPerformance performance) : ControllerBase
{
    private static readonly string[] Periodes = { "1h", "24h", "7j", "30j" };

    /// <summary>Indicateurs de la période : 1h, 24h, 7j ou 30j.</summary>
    [HttpGet]
    public async Task<IActionResult> Tableau([FromQuery] string periode = "1h", CancellationToken annulation = default) =>
        Periodes.Contains(periode)
            ? Ok(await performance.TableauAsync(periode, annulation))
            : BadRequest(new { message = $"Période inconnue : {periode}. Valeurs possibles : {string.Join(", ", Periodes)}." });
}
