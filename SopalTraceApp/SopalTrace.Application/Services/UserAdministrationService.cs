using System.Net.Mail;
using Microsoft.Extensions.Logging;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.DTOs.Auth;
using SopalTrace.Application.Helpers;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Settings;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Application.Services;

/// <summary>
/// Gestion des comptes par l'administrateur : demandes d'accès (validation ou refus motivé), rôles pré-attribués,
/// rôle, désactivation, déverrouillage, sessions, renvoi de l'invitation.
/// Chaque changement de statut passe par la machine à états (<see cref="AccountStates"/>), ferme les sessions
/// concernées et laisse une trace dans le journal des connexions (qui, quand, quel rôle, quel motif) ;
/// les valeurs avant / après sont en plus écrites dans AuditLog par l'intercepteur d'audit.
/// </summary>
public class UserAdministrationService : IUserAdministrationService
{
    private const int TaillePageMax = 100;
    private const int LongueurMinimaleMotif = 5;
    private const int LongueurMaximaleCommentaire = 500;
    private const int LongueurMaximaleEmail = 150;

    private readonly IUserRepository _userRepository;
    private readonly IUserAdministrationRepository _administrationRepository;
    private readonly IJournalConnexionRepository _journalRepository;
    private readonly IUserSessionValidator _sessionValidator;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmailService _emailService;
    private readonly IEmployeRepository _employes;
    private readonly IProtectionAcces _protection;
    private readonly AuthSettings _settings;
    private readonly ILogger<UserAdministrationService> _logger;

    public UserAdministrationService(IUserRepository userRepository, IUserAdministrationRepository administrationRepository,
        IJournalConnexionRepository journalRepository, IUserSessionValidator sessionValidator, ICurrentUserService currentUser,
        IEmailService emailService, IEmployeRepository employes, IProtectionAcces protection, AuthSettings settings, ILogger<UserAdministrationService> logger)
    {
        _userRepository = userRepository;
        _administrationRepository = administrationRepository;
        _journalRepository = journalRepository;
        _sessionValidator = sessionValidator;
        _currentUser = currentUser;
        _emailService = emailService;
        _employes = employes;
        _protection = protection;
        _settings = settings;
        _logger = logger;
    }

    // ───────────────────────────── Lectures ─────────────────────────────

    public Task<PagedResult<UserAccountDto>> SearchUsersAsync(UserSearchCriteria criteria)
    {
        if (!string.IsNullOrEmpty(criteria.Status) && !AccountStatuses.All.Contains(criteria.Status))
            throw new RegleMetierException("Statut de compte inconnu.");
        if (!string.IsNullOrEmpty(criteria.AuthMethod) && criteria.AuthMethod is not (MethodesConnexion.Windows or MethodesConnexion.Formulaire))
            throw new RegleMetierException("Méthode de connexion inconnue.");
        (criteria.Page, criteria.PageSize) = Pagination(criteria.Page, criteria.PageSize);
        return _administrationRepository.SearchUsersAsync(criteria);
    }

    public Task<List<RoleDto>> GetRolesAsync() => _administrationRepository.GetActiveRolesAsync();

    public Task<AdminDashboardDto> GetDashboardAsync() => _administrationRepository.GetDashboardAsync();

    public Task<PagedResult<ConnectionLogEntryDto>> GetConnectionLogAsync(ConnectionLogCriteria criteria)
    {
        (criteria.Page, criteria.PageSize) = Pagination(criteria.Page, criteria.PageSize);
        return _administrationRepository.GetConnectionLogAsync(criteria);
    }

    // ───────────────────────────── Demandes d'accès ─────────────────────────────

    /// <summary>
    /// Accorde l'accès (demande en attente, ou refus reconsidéré) : rôle attribué, puis compte actif aussitôt s'il a un
    /// compte Windows, sinon lien d'activation envoyé.
    /// </summary>
    public async Task<InvitationResultDto> ApproveAsync(string matricule, ApproveAccessRequest request)
    {
        var user = await CompteCibleAsync(matricule);
        // Une demande déjà traitée (accès accordé entre-temps par un autre administrateur) ne se réapprouve pas :
        // la décision prise ne doit pas être écrasée. Le renvoi du lien passe par ResendInvitationAsync.
        if (user.AccountStatus is not (AccountStates.PendingApproval or AccountStates.Rejected))
            throw new RegleMetierException(
                $"Cette demande a déjà été traitée : le compte est « {AccountStates.Libelle(user.AccountStatus)} ».");

        var role = await RoleActifAsync(request.Role);
        var commentaire = Commentaire(request.Comment);
        var ancienStatut = user.AccountStatus;

        InterdireSurSoiMeme(user, "traiter votre propre demande");
        user.AttribuerRole(role);
        var jeton = await OuvrirAccesAsync(user);
        SignerDecision(user, commentaire);

        await _userRepository.UpdateUserAsync(user);
        await TracerAsync(user, "DEMANDE_APPROUVEE",
            $"Profil {role.Code}{(ancienStatut == AccountStates.Rejected ? " (refus reconsidéré)" : "")}{(commentaire != null ? $" : {commentaire}" : "")}");

        var envoye = jeton != null && await InvitationsCompte.EnvoyerAsync(user, jeton, _settings, _emailService, _journalRepository, _logger);
        return new InvitationResultDto(await CompteAsync(matricule), envoye);
    }

    /// <summary>Refuse la demande ; le motif est obligatoire, tracé et communiqué à l'employé.</summary>
    public async Task<UserAccountDto> RejectAsync(string matricule, RejectAccessRequest request)
    {
        var motif = Commentaire(request.Reason);
        if (motif == null || motif.Length < LongueurMinimaleMotif)
            throw new RegleMetierException($"Le motif du refus est obligatoire ({LongueurMinimaleMotif} caractères minimum) : il est communiqué à l'employé.");

        var user = await CompteCibleAsync(matricule);
        InterdireSurSoiMeme(user, "traiter votre propre demande");
        user.PasserA(AccountStates.Rejected);
        SignerDecision(user, motif);

        await _userRepository.UpdateUserAsync(user);
        await TracerAsync(user, "DEMANDE_REFUSEE", motif);
        await InvitationsCompte.EssayerAsync(() => _emailService.SendAccessRequestRejectedEmailAsync(user.Email!, user.NomComplet, motif),
            user.Matricule, "refus de la demande", _journalRepository, _logger);
        return await CompteAsync(matricule);
    }

    /// <summary>Nouveau lien d'activation (lien expiré, perdu, ou e-mail non parti) ; l'ancien lien devient invalide.</summary>
    public async Task<InvitationResultDto> ResendInvitationAsync(string matricule)
    {
        var user = await CompteCibleAsync(matricule);
        if (user.AccountStatus != AccountStates.Invited)
            throw new RegleMetierException(user.AccountStatus == AccountStates.Active
                ? "Ce compte est déjà activé : l'utilisateur peut utiliser « Mot de passe oublié »."
                : $"Aucune invitation à renvoyer : le compte est « {AccountStates.Libelle(user.AccountStatus)} ».");

        var jeton = await OuvrirAccesAsync(user);
        await _userRepository.UpdateUserAsync(user);
        await TracerAsync(user, "INVITATION_RENVOYEE", jeton == null ? "Compte Windows connu de l'ERP : compte actif sans lien" : "");

        var envoye = jeton != null && await InvitationsCompte.EnvoyerAsync(user, jeton, _settings, _emailService, _journalRepository, _logger);
        return new InvitationResultDto(await CompteAsync(matricule), envoye);
    }

    // ───────────────────────────── Comptes ─────────────────────────────

    /// <summary>Rôle d'un compte auquel l'accès a déjà été accordé ; une demande se traite par Approuver.</summary>
    public async Task<UserAccountDto> ChangeRoleAsync(string matricule, string codeRole)
    {
        var user = await CompteCibleAsync(matricule);
        codeRole = (codeRole ?? "").Trim().ToUpperInvariant();
        if (!AccountStates.RoleObligatoire(user.AccountStatus))
            throw new RegleMetierException("Cette demande n'est pas encore acceptée : choisissez le profil en l'approuvant.");
        if (user.RoleApp == codeRole) return await CompteAsync(matricule);

        var role = await RoleActifAsync(codeRole);
        InterdireSurSoiMeme(user, "modifier votre propre profil");
        await _protection.GarderUnGestionnaireAsync(user, role.Code, "changer son profil");

        var ancienRole = user.RoleApp;
        user.AttribuerRole(role);
        await SessionsUtilisateur.FermerAsync(user, _userRepository, _sessionValidator);
        await TracerAsync(user, "ROLE_MODIFIE", $"{ancienRole} -> {role.Code}");
        return await CompteAsync(matricule);
    }

    /// <summary>
    /// Désactivation (compte actif ou invité) ou réactivation : ACTIVE si un mot de passe ou un compte Windows existe,
    /// sinon nouvelle invitation (EmailSent indique si le lien est parti).
    /// </summary>
    public async Task<InvitationResultDto> SetDisabledAsync(string matricule, bool isDisabled)
    {
        var user = await CompteCibleAsync(matricule);
        if ((user.AccountStatus == AccountStates.Disabled) == isDisabled)
            return new InvitationResultDto(await CompteAsync(matricule), false);

        string? jeton = null;
        if (isDisabled)
        {
            InterdireSurSoiMeme(user, "désactiver votre propre compte");
            await _protection.GarderUnGestionnaireAsync(user, null, "désactiver ce compte");
            user.PasserA(AccountStates.Disabled);
            user.ActivationTokenHash = null;
            user.ActivationTokenExpiresAt = null;
        }
        else if (user.MotDePasseHash != null)
        {
            user.PasserA(AccountStates.Active);
        }
        else
        {
            jeton = await OuvrirAccesAsync(user);
        }

        await SessionsUtilisateur.FermerAsync(user, _userRepository, _sessionValidator);
        await TracerAsync(user, isDisabled ? "COMPTE_DESACTIVE" : "COMPTE_REACTIVE",
            jeton != null ? "Mot de passe jamais défini : nouvelle invitation" : "");

        var envoye = jeton != null && await InvitationsCompte.EnvoyerAsync(user, jeton, _settings, _emailService, _journalRepository, _logger);
        return new InvitationResultDto(await CompteAsync(matricule), envoye);
    }

    public async Task<UserAccountDto> UnlockAsync(string matricule)
    {
        var user = await CompteCibleAsync(matricule);
        user.FailedLoginCount = 0;
        user.LockoutEndsAt = null;
        await _userRepository.UpdateUserAsync(user);
        await TracerAsync(user, "COMPTE_DEVERROUILLE", "");
        return await CompteAsync(matricule);
    }

    public async Task<UserAccountDto> RevokeSessionsAsync(string matricule)
    {
        var user = await CompteCibleAsync(matricule);
        await SessionsUtilisateur.FermerAsync(user, _userRepository, _sessionValidator);
        await TracerAsync(user, "SESSIONS_REVOQUEES", "");
        return await CompteAsync(matricule);
    }

    /// <summary>
    /// Accès donné depuis la liste des utilisateurs à un employé qui n'a pas encore de compte : l'administrateur choisit
    /// seulement le rôle, l'identité et la méthode de connexion viennent de l'annuaire.
    /// </summary>
    public async Task<InvitationResultDto> CreateAccountAsync(string matricule, CreateAccountRequest request)
    {
        var role = await RoleActifAsync(request.Role);
        var employe = await EmployeSansCompteAsync(matricule);

        var user = UtilisateursApp.Pour(employe, DateTime.Now);
        user.AttribuerRole(role);
        var jeton = await OuvrirAccesAsync(user);
        SignerDecision(user, "Accès donné par l'administrateur");

        // Un rôle pré-attribué à cet employé est consommé : le rôle choisi ici le remplace.
        var preattribution = await _userRepository.GetPreassignedRoleAsync(employe.Matricule);
        if (!await _userRepository.TryAddUserAsync(user, preattribution))
            throw new RegleMetierException($"Un compte existe déjà pour le matricule {employe.Matricule}.");

        await TracerAsync(user, "COMPTE_CREE", $"Profil {role.Code}, {(user.CompteWindows != null ? $"compte Windows {user.CompteWindows}" : "connexion par formulaire")}");
        var envoye = jeton != null && await InvitationsCompte.EnvoyerAsync(user, jeton, _settings, _emailService, _journalRepository, _logger);
        return new InvitationResultDto(await CompteAsync(user.Matricule), envoye);
    }

    /// <summary>
    /// Ouvre l'accès selon l'annuaire. Compte Windows : actif aussitôt, sans mot de passe (null). Sinon : lien d'activation
    /// à envoyer (jeton renvoyé), ce qui exige une adresse e-mail personnelle.
    /// </summary>
    private async Task<string?> OuvrirAccesAsync(UtilisateursApp user)
    {
        if (user.CompteWindows == null)
        {
            if (string.IsNullOrWhiteSpace(user.Email))
                throw new RegleMetierException($"L'ERP ne connaît ni compte Windows ni adresse e-mail pour {user.NomComplet} : sans l'un des deux, cet employé ne peut pas se connecter.");
            // Celui qui lit une boîte partagée pourrait activer le compte d'un autre.
            if (await _employes.EstEmailPartageAsync(user.Email))
                throw new RegleMetierException($"L'adresse {user.Email} est partagée par plusieurs employés dans l'ERP : le lien d'activation ne peut pas y être envoyé.");
        }

        var jeton = InvitationsCompte.Preparer(user, _settings, DateTime.Now);
        if (user.CompteWindows == null) return jeton;
        InvitationsCompte.ActiverParWindows(user);
        return null;
    }

    private async Task<Employe> EmployeSansCompteAsync(string? matricule)
    {
        matricule = (matricule ?? "").Trim();
        var employe = await _employes.GetActifAsync(matricule)
            ?? throw new RegleMetierException($"Le matricule {matricule} n'existe pas ou n'est pas actif dans l'ERP.");
        if (await _userRepository.GetUserByMatriculeAsync(employe.Matricule) != null)
            throw new RegleMetierException($"Un compte existe déjà pour le matricule {employe.Matricule} : modifiez son profil ou traitez sa demande dans la liste des utilisateurs.");
        return employe;
    }

    // ───────────────────────────── Rôles pré-attribués ─────────────────────────────

    public Task<List<PreassignedRoleDto>> GetPreassignedRolesAsync() => _administrationRepository.GetPreassignedRolesAsync();

    /// <summary>
    /// Rôle choisi avant l'inscription : quand l'employé fera sa demande (matricule et e-mail de l'ERP),
    /// il recevra directement son lien d'activation.
    /// </summary>
    public async Task<PreassignedRoleDto> SetPreassignedRoleAsync(string matricule, string codeRole)
    {
        var employe = await EmployeSansCompteAsync(matricule);
        var role = await RoleActifAsync(codeRole);
        await _administrationRepository.SavePreassignedRoleAsync(employe.Id, role.Id, _currentUser.MatriculeRequis);
        await TracerMatriculeAsync(employe.Matricule, "ROLE_PREATTRIBUE", $"Profil {role.Code}");
        return await _administrationRepository.GetPreassignedRoleDtoAsync(employe.Matricule)
            ?? throw new RessourceIntrouvableException($"Pré-attribution introuvable pour {employe.Matricule}.");
    }

    public async Task DeletePreassignedRoleAsync(string matricule)
    {
        if (!await _administrationRepository.DeletePreassignedRoleAsync(matricule))
            throw new RessourceIntrouvableException($"Aucun profil pré-attribué pour le matricule {matricule}.");
        await TracerMatriculeAsync(matricule, "PREATTRIBUTION_SUPPRIMEE", "");
    }

    // ───────────────────────────── Règles ─────────────────────────────

    /// <summary>Décision sur un accès : administrateur, date et commentaire tracés sur le compte.</summary>
    private void SignerDecision(UtilisateursApp user, string? commentaire)
    {
        user.ReviewedBy = _currentUser.MatriculeRequis;
        user.ReviewedAt = DateTime.Now;
        user.ReviewComment = commentaire;
    }

    private async Task<AppRole> RoleActifAsync(string? code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        var role = (code.Length == 0 ? null : await _userRepository.GetActiveRoleAsync(code))
            ?? throw new RegleMetierException($"Le profil « {code} » n'existe pas ou n'est plus actif.");
        await _protection.VerifierPorteeAsync(role.Code, role.Label);
        return role;
    }

    private static string? Commentaire(string? texte)
    {
        var t = texte?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        return t.Length <= LongueurMaximaleCommentaire ? t : t[..LongueurMaximaleCommentaire];
    }

    /// <summary>Compte sur lequel l'utilisateur connecté veut agir : toute action passe par ici.</summary>
    private async Task<UtilisateursApp> CompteCibleAsync(string matricule)
    {
        var user = await _userRepository.GetUserByMatriculeAsync(matricule)
            ?? throw new RessourceIntrouvableException($"Aucun compte pour le matricule {matricule}.");
        if (user.Role != null) await _protection.VerifierPorteeAsync(user.Role.Code, user.Role.Label);
        return user;
    }

    private async Task<UserAccountDto> CompteAsync(string matricule) =>
        await _administrationRepository.GetUserAccountAsync(matricule)
        ?? throw new RessourceIntrouvableException($"Aucun compte pour le matricule {matricule}.");

    /// <summary>Un administrateur ne peut pas se retirer ses propres droits : il risquerait de se fermer l'accès.</summary>
    private void InterdireSurSoiMeme(UtilisateursApp user, string action)
    {
        if (string.Equals(user.Matricule, _currentUser.MatriculeRequis, StringComparison.OrdinalIgnoreCase))
            throw new RegleMetierException($"Vous ne pouvez pas {action}.");
    }

    private Task TracerAsync(UtilisateursApp user, string action, string details) => TracerMatriculeAsync(user.Matricule, action, details);

    private async Task TracerMatriculeAsync(string matricule, string action, string details)
    {
        var admin = _currentUser.MatriculeRequis;
        var texte = string.IsNullOrEmpty(details) ? $"Par l'administrateur {admin}" : $"{details} (par l'administrateur {admin})";
        await _journalRepository.LogActionAsync(matricule, action, texte);
        _logger.LogInformation("Administration : {Action} sur {Matricule} par {Admin} {Details}", action, matricule, admin, details);
    }

    private static (int Page, int PageSize) Pagination(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, TaillePageMax));
}
