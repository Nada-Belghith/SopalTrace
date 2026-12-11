using Microsoft.EntityFrameworkCore;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Repositories;

public class EmployeRepository : IEmployeRepository
{
    private readonly SopalTraceDbContext _context;

    public EmployeRepository(SopalTraceDbContext context)
    {
        _context = context;
    }

    public async Task<Employe?> GetActifAsync(string matricule) =>
        await _context.Employes.FirstOrDefaultAsync(e => e.Matricule == matricule && e.Actif);

    public async Task<List<string>> GetEmailsParRoleMetierAsync(string roleMetier) =>
        await _context.Employes
            .Where(e => e.RoleMetier == roleMetier && e.Actif && e.Email != null && e.Email != "")
            .Select(e => e.Email!)
            .Distinct()
            .ToListAsync();

    public async Task<bool> EstEmailPartageAsync(string email) =>
        await _context.Employes.CountAsync(e => e.Actif && e.Email == email) > 1;
}
