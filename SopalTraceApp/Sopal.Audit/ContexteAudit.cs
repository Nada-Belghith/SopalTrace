using Microsoft.AspNetCore.Http;

namespace Sopal.Audit;

/// <summary>Qui agit, d'où, et dans quelle opération : une instance par requête.</summary>
public interface IContexteAudit
{
    Guid OperationId { get; }
    string? Operation { get; }
    string? Utilisateur { get; }
    string? AdresseIp { get; }
}

internal sealed class ContexteAuditHttp(IHttpContextAccessor acces, OptionsAudit options) : IContexteAudit
{
    /// <summary>Hors requête : tâche de fond.</summary>
    public const string TacheAutomatique = "TACHE_AUTOMATIQUE";

    public Guid OperationId { get; } = Guid.NewGuid();
    public string? Operation => acces.HttpContext is { } http ? options.Operation(http) : TacheAutomatique;
    public string? Utilisateur => acces.HttpContext is { } http ? options.Utilisateur(http) : null;

    public string? AdresseIp
    {
        get
        {
            var ip = acces.HttpContext?.Connection.RemoteIpAddress;
            return ip is { IsIPv4MappedToIPv6: true } ? ip.MapToIPv4().ToString() : ip?.ToString();
        }
    }
}
