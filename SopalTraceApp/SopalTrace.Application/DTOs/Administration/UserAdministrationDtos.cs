using SopalTrace.Domain.Constants;

namespace SopalTrace.Application.DTOs.Administration;

/// <summary>
/// Statut affiché d'un compte : le statut stocké (<see cref="AccountStates"/>), plus LOCKED pour un compte
/// actif temporairement verrouillé après trop d'échecs de connexion.
/// </summary>
public static class AccountStatuses
{
    public const string PendingApproval = AccountStates.PendingApproval;
    public const string Invited = AccountStates.Invited;
    public const string Active = AccountStates.Active;
    public const string Rejected = AccountStates.Rejected;
    public const string Disabled = AccountStates.Disabled;
    public const string Locked = "LOCKED";
    /// <summary>Employé actif de l'ERP sans compte SopalTrace : l'administrateur peut lui donner accès.</summary>
    public const string NoAccount = "NO_ACCOUNT";

    public static readonly string[] All = { PendingApproval, Invited, Active, Rejected, Disabled, Locked, NoAccount };
}

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);

/// <summary>
/// Ligne de la table des utilisateurs : un employé de l'ERP, avec ou sans compte (NO_ACCOUNT).
/// Role / RoleLabel sont vides pour une demande sans rôle proposé ; sans compte : rôle pré-attribué éventuel. ReviewedBy / ReviewedAt / ReviewComment :
/// décision de l'administrateur sur la demande d'accès (motif du refus, commentaire d'approbation).
/// </summary>
public record UserAccountDto(
    string Matricule,
    string FullName,
    string? Email,
    string? Role,
    string? RoleLabel,
    string? JobTitle,
    string Status,
    DateTime? CreatedAt,
    DateTime? LastLoginAt,
    DateTime? LockoutEndsAt,
    int ActiveSessions,
    DateTime? InvitationExpiresAt,
    string? ReviewedBy,
    DateTime? ReviewedAt,
    string? ReviewComment,
    // Compte Windows du domaine (null : l'utilisateur n'en a pas, il se connecte par le formulaire).
    string? WindowsAccount = null,
    // Voir MethodesConnexion : WINDOWS, FORM ou WINDOWS_AND_FORM.
    string AuthMethod = MethodesConnexion.Formulaire,
    bool HasPassword = false,
    bool ErpActive = true);

public record RoleDto(string Code, string Label);

public class UserSearchCriteria
{
    public string? Matricule { get; set; }
    public string? Name { get; set; }
    public string? WindowsAccount { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    /// <summary>WINDOWS : comptes liés à un compte Windows ; FORM : comptes qui n'en ont pas.</summary>
    public string? AuthMethod { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public record ChangeUserRoleRequest(string Role);

public record ChangeUserDisabledRequest(bool IsDisabled);

/// <summary>Accès donné à un employé qui n'a pas encore de compte ; l'identité vient de l'annuaire (Employe).</summary>
public record CreateAccountRequest(string Role);

/// <summary>Accorde l'accès : rôle attribué et commentaire facultatif (tracé).</summary>
public record ApproveAccessRequest(string Role, string? Comment);

/// <summary>Refuse la demande : le motif est obligatoire, tracé et communiqué à l'employé.</summary>
public record RejectAccessRequest(string Reason);

/// <summary>EmailSent = false : le compte est à jour mais l'e-mail n'est pas parti (à renvoyer depuis l'écran).</summary>
public record InvitationResultDto(UserAccountDto Account, bool EmailSent);

public record PreassignedRoleDto(string Matricule, string FullName, string? Email, string? JobTitle, string Role, string RoleLabel,
    string AssignedBy, DateTime AssignedAt);

public record SetPreassignedRoleRequest(string Role);

public record RoleCountDto(string Role, string RoleLabel, int Users);

public record ConnectionLogEntryDto(DateTime? Date, string Matricule, string? FullName, string Action, string? Details, string? IpAddress);

public class ConnectionLogCriteria
{
    public DateTime? From { get; set; }
    /// <summary>Jour compris.</summary>
    public DateTime? To { get; set; }
    public string? Matricule { get; set; }
    public string? Action { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>UsersWithOpenSession : utilisateurs ayant au moins un jeton de rafraîchissement valide.</summary>
public record AdminDashboardDto(
    int TotalAccounts,
    int ActiveAccounts,
    int PendingApprovalAccounts,
    int InvitedAccounts,
    int RejectedAccounts,
    int DisabledAccounts,
    int LockedAccounts,
    int UsersWithOpenSession,
    int SuccessfulLogins24h,
    int FailedLogins24h,
    List<RoleCountDto> UsersByRole,
    List<ConnectionLogEntryDto> RecentActivity);
