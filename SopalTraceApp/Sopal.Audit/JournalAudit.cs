using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Sopal.Audit;

/// <summary>Événements qui ne changent aucune donnée : accès refusé, fichier téléchargé.</summary>
public interface IJournalAudit
{
    Task AjouterAsync(string action, string objet, string id, string? nom = null);
}

/// <summary>Écrit avec son propre contexte : celui de la requête peut contenir des modifications abandonnées.</summary>
internal sealed class JournalAudit<TContexte>(IServiceScopeFactory portees, IContexteAudit contexte) : IJournalAudit where TContexte : DbContext
{
    public async Task AjouterAsync(string action, string objet, string id, string? nom = null)
    {
        var ligne = new AuditLog { Action = action, TableName = objet, EntityId = id, EntityLabel = nom, RootTable = objet, RootId = id, RootLabel = nom };
        contexte.Completer(ligne);
        ligne.RootId = ligne.EntityId;
        await using var portee = portees.CreateAsyncScope();
        var bd = portee.ServiceProvider.GetRequiredService<TContexte>();
        bd.Add(ligne);
        await bd.SaveChangesAsync();
    }
}

/// <summary>Journalise les réponses 403 et les fichiers joints. Une panne du journal ne bloque pas l'utilisateur.</summary>
internal sealed class SuiviRequetes(RequestDelegate suite, ILogger<SuiviRequetes> logs)
{
    public const string Acces = "ACCES";
    public const string Fichier = "FICHIER";

    public async Task InvokeAsync(HttpContext http, IJournalAudit journal)
    {
        string? fichier = null;
        http.Response.OnStarting(() =>
        {
            if (ContentDispositionHeaderValue.TryParse(http.Response.Headers.ContentDisposition.ToString(), out var d) && d.DispositionType == "attachment")
                fichier = d.FileNameStar.HasValue ? d.FileNameStar.Value : HeaderUtilities.RemoveQuotes(d.FileName).Value;
            return Task.CompletedTask;
        });
        await suite(http);

        var route = $"{http.Request.Method} {http.Request.Path}";
        try
        {
            if (http.Response.StatusCode == StatusCodes.Status403Forbidden) await journal.AjouterAsync(ActionsAudit.Refus, Acces, route);
            else if (fichier != null && http.Response.StatusCode == StatusCodes.Status200OK) await journal.AjouterAsync(ActionsAudit.Export, Fichier, route, fichier);
        }
        catch (Exception e)
        {
            logs.LogError(e, "Journal d'audit : {Route} non enregistrée.", route);
        }
    }
}
