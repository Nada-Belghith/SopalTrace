using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SopalTrace.Application.Interfaces;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Services.Security;

/// <summary>
/// Droits de chaque rôle gardés 30 secondes en mémoire, comme l'état des comptes (<see cref="UserSessionValidator"/>). Une
/// modification faite dans l'application s'applique aussitôt ; faite directement en base, en 30 secondes au plus.
/// </summary>
public class DroitsParRole : IDroitsParRole
{
    private static readonly TimeSpan DureeCache = TimeSpan.FromSeconds(30);

    private readonly SopalTraceDbContext _context;
    private readonly IMemoryCache _cache;

    public DroitsParRole(SopalTraceDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<IReadOnlySet<string>> LireAsync(string role) =>
        (await _cache.GetOrCreateAsync<IReadOnlySet<string>>(Cle(role), async entree =>
        {
            entree.AbsoluteExpirationRelativeToNow = DureeCache;
            return (await _context.RoleDroits.AsNoTracking()
                .Where(d => d.Role.Code == role)
                .Select(d => d.Droit.Code)
                .ToListAsync()).ToHashSet();
        }))!;

    public void Oublier(string role) => _cache.Remove(Cle(role));

    private static string Cle(string role) => $"droits:{role}";
}
