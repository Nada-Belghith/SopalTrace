using Microsoft.EntityFrameworkCore;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Repositories;

public class UserAdministrationRepository : IUserAdministrationRepository
{
    private readonly SopalTraceDbContext _context;

    public UserAdministrationRepository(SopalTraceDbContext context)
    {
        _context = context;
    }

    /// <summary>Ligne lue en base ; le statut est déduit ensuite (même règle pour la liste et le filtre).</summary>
    private sealed record LigneCompte(string Matricule, string NomComplet, string? Email, string? RoleApp, string? RoleLabel, string? RoleMetier,
        string? AccountStatus, DateTime? LockoutEndsAt, DateTime? DateCreation, DateTime? DateDerniereConnexion, int Sessions,
        DateTime? ActivationTokenExpiresAt, string? ReviewedBy, DateTime? ReviewedAt, string? ReviewComment, string? CompteWindows,
        bool MotDePasseDefini, bool ActifErp);

    public async Task<PagedResult<UserAccountDto>> SearchUsersAsync(UserSearchCriteria criteria)
    {
        var maintenant = DateTime.Now;
        // Tous les employés actifs, avec leur compte s'ils en ont un ; un employé devenu inactif reste visible tant qu'il a un compte.
        var requete = _context.Employes.AsNoTracking().Where(a => a.Actif || a.UtilisateursApp != null);

        if (criteria.Matricule?.Trim() is { Length: > 0 } matricule)
            requete = requete.Where(a => a.Matricule.Contains(matricule));
        if (criteria.Name?.Trim() is { Length: > 0 } nom)
            requete = requete.Where(a => a.Nom.Contains(nom));
        if (criteria.WindowsAccount?.Trim() is { Length: > 0 } compteWindows)
            requete = requete.Where(a => a.CompteWindows!.Contains(compteWindows));
        if (!string.IsNullOrWhiteSpace(criteria.Role))
            requete = requete.Where(a => a.UtilisateursApp != null
                ? a.UtilisateursApp.Role!.Code == criteria.Role
                : a.PreassignedRole!.Role.Code == criteria.Role);

        requete = criteria.AuthMethod switch
        {
            MethodesConnexion.Windows => requete.Where(a => a.CompteWindows != null),
            MethodesConnexion.Formulaire => requete.Where(a => a.UtilisateursApp != null && a.CompteWindows == null),
            _ => requete
        };

        requete = criteria.Status switch
        {
            AccountStatuses.NoAccount => requete.Where(a => a.UtilisateursApp == null),
            AccountStatuses.Locked => requete.Where(a => a.UtilisateursApp!.AccountStatus == AccountStates.Active && a.UtilisateursApp.LockoutEndsAt > maintenant),
            AccountStatuses.Active => requete.Where(a => a.UtilisateursApp!.AccountStatus == AccountStates.Active
                && (a.UtilisateursApp.LockoutEndsAt == null || a.UtilisateursApp.LockoutEndsAt <= maintenant)),
            { Length: > 0 } statut => requete.Where(a => a.UtilisateursApp!.AccountStatus == statut),
            _ => requete
        };

        var total = await requete.CountAsync();
        // Demandes à traiter en tête, les plus anciennes d'abord ; puis par matricule.
        var tri = requete
            .OrderBy(a => a.UtilisateursApp!.AccountStatus == AccountStates.PendingApproval ? 0 : 1)
            .ThenBy(a => a.UtilisateursApp!.AccountStatus == AccountStates.PendingApproval ? a.UtilisateursApp.DateCreation : null)
            .ThenBy(a => a.Matricule);
        var lignes = await Projeter(tri, maintenant)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .ToListAsync();

        return new PagedResult<UserAccountDto>(lignes.Select(l => VersDto(l, maintenant)).ToList(), total, criteria.Page, criteria.PageSize);
    }

    public async Task<UserAccountDto?> GetUserAccountAsync(string matricule)
    {
        var maintenant = DateTime.Now;
        var ligne = await Projeter(_context.Employes.AsNoTracking().Where(a => a.Matricule == matricule), maintenant).FirstOrDefaultAsync();
        return ligne == null ? null : VersDto(ligne, maintenant);
    }

    public async Task<List<RoleDto>> GetActiveRolesAsync() =>
        await _context.AppRoles.AsNoTracking()
            .Where(r => r.Active)
            .OrderBy(r => r.Label)
            .Select(r => new RoleDto(r.Code, r.Label))
            .ToListAsync();

    public async Task<List<string>> GetRolesDesGestionnairesAsync()
    {
        var gestion = Droits.GestionDesAcces.ToList();
        return await _context.UtilisateursApps.AsNoTracking()
            .Where(u => u.AccountStatus == AccountStates.Active && u.Employe.Actif
                && u.Role!.RoleDroits.Count(d => gestion.Contains(d.Droit.Code)) == gestion.Count)
            .Select(u => u.Role!.Code)
            .ToListAsync();
    }

    public async Task<AdminDashboardDto> GetDashboardAsync()
    {
        var maintenant = DateTime.Now;
        var hier = maintenant.AddHours(-24);
        var comptes = _context.UtilisateursApps.AsNoTracking();

        var parStatut = await comptes.GroupBy(u => u.AccountStatus)
            .Select(g => new { Statut = g.Key, Nombre = g.Count() })
            .ToDictionaryAsync(g => g.Statut, g => g.Nombre);
        int Compter(string statut) => parStatut.GetValueOrDefault(statut);
        var total = parStatut.Values.Sum();
        var verrouilles = await comptes.CountAsync(u => u.AccountStatus == AccountStates.Active && u.LockoutEndsAt > maintenant);
        var avecSession = await comptes.CountAsync(u => u.RefreshTokens.Any(rt => rt.EstRevoque != true && rt.DateExpiration > maintenant));

        var connexions = await _context.JournalConnexions.AsNoTracking()
            .Where(j => j.DateAction >= hier && (j.Action == "CONNEXION" || j.Action == "CONNEXION_ECHEC"))
            .GroupBy(j => j.Action)
            .Select(g => new { Action = g.Key, Nombre = g.Count() })
            .ToListAsync();

        var parRole = await _context.AppRoles.AsNoTracking()
            .Where(r => r.Active)
            .OrderBy(r => r.Label)
            .Select(r => new RoleCountDto(r.Code, r.Label, r.UtilisateursApps.Count(u => u.AccountStatus == AccountStates.Active)))
            .ToListAsync();

        var activite = await GetConnectionLogAsync(new ConnectionLogCriteria { Page = 1, PageSize = 10 });

        return new AdminDashboardDto(
            total, Compter(AccountStates.Active) - verrouilles, Compter(AccountStates.PendingApproval), Compter(AccountStates.Invited),
            Compter(AccountStates.Rejected), Compter(AccountStates.Disabled), verrouilles, avecSession,
            connexions.FirstOrDefault(c => c.Action == "CONNEXION")?.Nombre ?? 0,
            connexions.FirstOrDefault(c => c.Action == "CONNEXION_ECHEC")?.Nombre ?? 0,
            parRole, activite.Items);
    }

    public async Task<PagedResult<ConnectionLogEntryDto>> GetConnectionLogAsync(ConnectionLogCriteria criteria)
    {
        var requete = _context.JournalConnexions.AsNoTracking();
        if (criteria.From is { } debut) requete = requete.Where(j => j.DateAction >= debut.Date);
        if (criteria.To is { } fin) requete = requete.Where(j => j.DateAction < fin.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(criteria.Matricule))
        {
            var personne = criteria.Matricule.Trim();
            requete = requete.Where(j => j.Matricule == personne || _context.Employes.Any(e => e.Matricule == j.Matricule && e.Nom.Contains(personne)));
        }
        if (!string.IsNullOrWhiteSpace(criteria.Action))
            requete = requete.Where(j => j.Action == criteria.Action);

        var total = await requete.CountAsync();
        var lignes = await requete
            .OrderByDescending(j => j.DateAction)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .Select(j => new ConnectionLogEntryDto(
                j.DateAction, j.Matricule,
                _context.Employes.Where(e => e.Matricule == j.Matricule).Select(e => e.Nom).FirstOrDefault(),
                j.Action, j.Details, j.AdresseIp))
            .ToListAsync();

        return new PagedResult<ConnectionLogEntryDto>(lignes, total, criteria.Page, criteria.PageSize);
    }

    // ───────────── Rôles pré-attribués ─────────────

    public async Task<List<PreassignedRoleDto>> GetPreassignedRolesAsync() =>
        await ProjeterPreattributions(_context.PreassignedRoles.AsNoTracking().OrderBy(p => p.Employe.Nom))
            .ToListAsync();

    public async Task<PreassignedRoleDto?> GetPreassignedRoleDtoAsync(string matricule) =>
        await ProjeterPreattributions(_context.PreassignedRoles.AsNoTracking().Where(p => p.Employe.Matricule == matricule))
            .FirstOrDefaultAsync();

    public async Task SavePreassignedRoleAsync(int employeId, int roleId, string assignedBy)
    {
        var ligne = await _context.PreassignedRoles.FirstOrDefaultAsync(p => p.EmployeId == employeId);
        if (ligne == null)
        {
            ligne = new PreassignedRole { EmployeId = employeId };
            _context.PreassignedRoles.Add(ligne);
        }
        ligne.RoleId = roleId;
        ligne.AssignedBy = assignedBy;
        ligne.AssignedAt = DateTime.Now;
        await _context.SaveChangesAsync();
    }

    public async Task<bool> DeletePreassignedRoleAsync(string matricule) =>
        await _context.PreassignedRoles.Where(p => p.Employe.Matricule == matricule).ExecuteDeleteAsync() > 0;

    private static IQueryable<PreassignedRoleDto> ProjeterPreattributions(IQueryable<PreassignedRole> requete) =>
        requete.Select(p => new PreassignedRoleDto(
            p.Employe.Matricule, p.Employe.Nom, p.Employe.Email, p.Employe.RoleMetier,
            p.Role.Code, p.Role.Label, p.AssignedBy, p.AssignedAt));

    private static IQueryable<LigneCompte> Projeter(IQueryable<Employe> requete, DateTime maintenant) =>
        requete.Select(a => new LigneCompte(
            a.Matricule, a.Nom, a.Email,
            a.UtilisateursApp != null ? a.UtilisateursApp.Role!.Code : a.PreassignedRole!.Role.Code,
            a.UtilisateursApp != null ? a.UtilisateursApp.Role!.Label : a.PreassignedRole!.Role.Label,
            a.RoleMetier,
            a.UtilisateursApp!.AccountStatus, a.UtilisateursApp.LockoutEndsAt, a.UtilisateursApp.DateCreation, a.UtilisateursApp.DateDerniereConnexion,
            a.UtilisateursApp.RefreshTokens.Count(rt => rt.EstRevoque != true && rt.DateExpiration > maintenant),
            a.UtilisateursApp.ActivationTokenExpiresAt, a.UtilisateursApp.ReviewedBy, a.UtilisateursApp.ReviewedAt, a.UtilisateursApp.ReviewComment,
            a.CompteWindows, a.UtilisateursApp.MotDePasseHash != null, a.Actif));

    private static UserAccountDto VersDto(LigneCompte l, DateTime maintenant)
    {
        // Le verrouillage (temporaire) ne concerne qu'un compte actif ; il s'affiche à la place de « actif ».
        var statut = l.AccountStatus == AccountStates.Active && l.LockoutEndsAt > maintenant ? AccountStatuses.Locked
            : l.AccountStatus ?? AccountStatuses.NoAccount;

        return new UserAccountDto(l.Matricule, l.NomComplet, l.Email, l.RoleApp, l.RoleLabel, l.RoleMetier, statut,
            l.DateCreation, l.DateDerniereConnexion, statut == AccountStatuses.Locked ? l.LockoutEndsAt : null, l.Sessions,
            l.AccountStatus == AccountStates.Invited ? l.ActivationTokenExpiresAt : null, l.ReviewedBy, l.ReviewedAt, l.ReviewComment, l.CompteWindows,
            MethodesConnexion.Pour(l.CompteWindows, l.RoleApp), l.MotDePasseDefini, l.ActifErp);
    }
}
