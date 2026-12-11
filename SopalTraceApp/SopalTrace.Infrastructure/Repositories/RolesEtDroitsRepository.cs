using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sopal.Audit;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Repositories;

public class RolesEtDroitsRepository : IRolesEtDroitsRepository
{
    /// <summary>Ordre du programme : un droit ajouté par une migration se range avec ceux de son module.</summary>
    private static readonly Dictionary<string, int> Ordre = Droits.Tous.Select((code, i) => (code, i)).ToDictionary(d => d.code, d => d.i);

    private readonly SopalTraceDbContext _context;

    public RolesEtDroitsRepository(SopalTraceDbContext context) => _context = context;

    public async Task<List<ModuleDto>> GetModulesAsync() =>
        (await _context.Modules.AsNoTracking().Include(m => m.Droits.Where(d => Droits.Tous.Contains(d.Code))).OrderBy(m => m.Id).ToListAsync())
            .Select(m => new ModuleDto(m.Code, m.Libelle, m.Droits.OrderBy(d => Ordre[d.Code]).Select(d => new DroitDto(d.Code, d.Libelle, Droits.ConsultationDe(d.Code))).ToList()))
            .ToList();

    public async Task<List<RoleRightsDto>> GetRolesAsync(string? codeRole = null) =>
        (await _context.AppRoles.AsNoTracking()
            .Where(r => r.Active && (codeRole == null || r.Code == codeRole))
            .OrderBy(r => r.Label)
            .Select(r => new
            {
                r.Code, r.Label,
                Utilisateurs = r.UtilisateursApps.Count(u => u.AccountStatus == AccountStates.Active),
                Droits = r.RoleDroits.OrderBy(d => d.DroitId).Select(d => d.Droit.Code).ToList()
            })
            .ToListAsync())
            .Select(r => new RoleRightsDto(r.Code, r.Label, r.Utilisateurs, r.Droits, new List<string>(), false, false))
            .ToList();

    public async Task<string?> GetNomAsync(string codeRole) =>
        await _context.AppRoles.AsNoTracking().Where(r => r.Code == codeRole).Select(r => r.Label).FirstOrDefaultAsync();

    public async Task<List<string>> GetCodesAsync() => await _context.AppRoles.AsNoTracking().Select(r => r.Code).ToListAsync();

    public async Task<int> CompterAttributionsAsync(string codeRole) =>
        await _context.UtilisateursApps.CountAsync(u => u.Role!.Code == codeRole) + await _context.PreassignedRoles.CountAsync(p => p.Role.Code == codeRole);

    public async Task CreerAsync(string codeRole, string nom, IReadOnlyCollection<string> droits, string matricule)
    {
        var coches = await _context.Droits.Where(d => droits.Contains(d.Code)).ToListAsync();
        _context.AppRoles.Add(new AppRole { Code = codeRole, Label = nom, Active = true, RoleDroits = coches.Select(d => new RoleDroit { Droit = d }).ToList() });
        Tracer("AppRole", codeRole, nom, ActionsAudit.Creation, new { nom, droits }, matricule);
        await _context.SaveChangesAsync();
    }

    public async Task EnregistrerAsync(string codeRole, string nom, IReadOnlyCollection<string> ajoutes, IReadOnlyCollection<string> retires, string matricule)
    {
        var role = await _context.AppRoles.Include(r => r.RoleDroits).ThenInclude(d => d.Droit).SingleAsync(r => r.Code == codeRole);
        var nouveaux = await _context.Droits.Where(d => ajoutes.Contains(d.Code)).ToListAsync();

        _context.RoleDroits.RemoveRange(role.RoleDroits.Where(d => retires.Contains(d.Droit.Code)));
        _context.RoleDroits.AddRange(nouveaux.Select(d => new RoleDroit { RoleId = role.Id, DroitId = d.Id }));
        if (ajoutes.Count + retires.Count > 0) Tracer("RoleDroit", role.Code, nom, ActionsAudit.Modification, new { ajoutes, retires }, matricule);
        if (nom != role.Label) Tracer("AppRole", role.Code, nom, ActionsAudit.Modification, new { ancienNom = role.Label, nom }, matricule);
        role.Label = nom;
        await _context.SaveChangesAsync();
    }

    /// <summary>Le rôle reste en base, inactif : l'historique des comptes y fait référence.</summary>
    public async Task SupprimerAsync(string codeRole, string matricule)
    {
        var role = await _context.AppRoles.Include(r => r.RoleDroits).SingleAsync(r => r.Code == codeRole);
        role.Active = false;
        _context.RoleDroits.RemoveRange(role.RoleDroits);
        Tracer("AppRole", role.Code, role.Label, ActionsAudit.Suppression, new { nom = role.Label }, matricule);
        await _context.SaveChangesAsync();
    }

    /// <summary>Une ligne lisible par enregistrement (codes), plutôt qu'une ligne d'identifiants par case.</summary>
    private void Tracer(string table, string codeRole, string nom, string action, object details, string matricule) =>
        _context.AuditLogs.Add(new AuditLog
        {
            TableName = table, EntityId = codeRole, EntityLabel = nom, RootTable = table, RootId = codeRole, RootLabel = nom,
            Action = action, Changes = JsonSerializer.Serialize(details), UserId = matricule, OccurredAt = DateTime.Now
        });
}
