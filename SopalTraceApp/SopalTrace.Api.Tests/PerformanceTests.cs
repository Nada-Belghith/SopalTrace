using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sopal.Performance;
using SopalTrace.Domain.Constants;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Api.Tests;

/// <summary>Écran « Performance » : le module Sopal.Performance branché sur la vraie API.</summary>
public class PerformanceTests
{
    private const string Admin = @"SOPAL\jean.dupont|Kerberos";
    private const string Operateur = @"SOPAL\op|Kerberos";

    [Fact]
    public async Task LesRequetesSontMesureesParRoute_EtLuesParLAdministrateur()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await api.Windows("/api/admin/users", Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Windows("/api/inexistante/42", Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Windows("/api/health", null)).StatusCode);
        await api.Services.GetRequiredService<EcriturePerformance<SopalTraceDbContext>>().EnregistrerAsync(tout: true);

        var reponse = await api.Windows("/api/performance?periode=24h", Admin);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        var tableau = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal("24h", tableau.GetProperty("periode").GetString());
        var routes = tableau.GetProperty("plusDemandees").EnumerateArray()
            .ToDictionary(r => r.GetProperty("route").GetString()!, r => r.GetProperty("requetes").GetInt64());
        Assert.Equal(3, routes["api/admin/users"]);
        // Adresse inconnue regroupée, jamais gardée telle quelle ; sonde de supervision non comptée.
        Assert.Equal(1, routes["(aucune route)"]);
        Assert.DoesNotContain(routes.Keys, r => r.Contains("inexistante") || r.Contains("health"));
        var indicateurs = tableau.GetProperty("indicateurs");
        Assert.True(indicateurs.GetProperty("requetes").GetInt64() >= 4);
        Assert.Equal(0, indicateurs.GetProperty("erreurs5xx").GetInt64());
        Assert.Equal(1, indicateurs.GetProperty("utilisateursActifs").GetInt32());
        Assert.InRange(tableau.GetProperty("serie").GetArrayLength(), 96, 97);  // 24 h par tranches de 15 min
    }

    [Fact]
    public async Task ReserveAuDroitPerformance_EtPeriodeControlee()
    {
        using var api = new ApiDeTest();
        api.Compte("1", @"SOPAL\jean.dupont", RolesApp.Admin);
        api.Compte("2", @"SOPAL\op", RolesApp.Operateur);

        Assert.Equal(HttpStatusCode.Forbidden, (await api.Windows("/api/performance", Operateur)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Windows("/api/performance?periode=2h", Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Windows("/api/performance", Admin)).StatusCode);
    }
}
