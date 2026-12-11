using Microsoft.Extensions.Logging;
using SopalTrace.Application.Helpers;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Settings;
using SopalTrace.Domain.Constants;

namespace SopalTrace.Application.Services;

/// <summary>
/// Accès par session Windows (voir <see cref="IAuthWindowsService"/>). La session Windows désigne un employé
/// (Employe.CompteWindows, fourni par l'ERP) ; il n'entre que si l'administrateur lui a donné un rôle (UtilisateursApp).
/// Appelé à chaque requête : protocole et domaine sont toujours contrôlés, l'état du compte est gardé 30 s au plus.
/// </summary>
public class AuthWindowsService : IAuthWindowsService
{
    private const string ProtocoleKerberos = "Kerberos";

    private readonly IUserRepository _userRepository;
    private readonly IJournalConnexionRepository _journalRepository;
    private readonly IMemoireAccesWindows _memoire;
    private readonly AuthWindowsSettings _settings;
    private readonly ILogger<AuthWindowsService> _logger;

    public AuthWindowsService(IUserRepository userRepository, IJournalConnexionRepository journalRepository,
        IMemoireAccesWindows memoire, AuthWindowsSettings settings, ILogger<AuthWindowsService> logger)
    {
        _userRepository = userRepository;
        _journalRepository = journalRepository;
        _memoire = memoire;
        _settings = settings;
        _logger = logger;
    }

    public async Task<ResultatAccesWindows> VerifierAsync(string? nomAuthentifie, string? protocole)
    {
        var identite = IdentiteWindows.Analyser(nomAuthentifie);
        var trace = identite?.Compte ?? "inconnu";

        // 1. Protocole : Kerberos seulement (sauf choix contraire explicite dans la configuration).
        if (!_settings.AutoriserNtlm && !string.Equals(protocole, ProtocoleKerberos, StringComparison.OrdinalIgnoreCase))
            return await RefuserAsync(StatutConnexionWindows.ProtocoleRefuse, identite?.ToString(), trace,
                $"Protocole {protocole ?? "inconnu"} refusé (Kerberos exigé) : {nomAuthentifie}");

        // 2. Domaine : seuls les domaines de l'entreprise configurés (un domaine approuvé par relation
        //    d'approbation pourrait sinon présenter un compte de même nom).
        if (identite == null || !_settings.EstDomaineAutorise(identite.Domaine))
            return await RefuserAsync(StatutConnexionWindows.DomaineNonAutorise, identite?.ToString(), trace,
                $"Domaine non autorisé : {nomAuthentifie}");

        var compteWindows = _settings.NomEnregistre(identite)!;
        var resultat = await _memoire.ObtenirAsync(compteWindows, () => VerifierCompteAsync(compteWindows, identite, protocole));

        // Prolonge la session du journal : une nouvelle ligne n'est écrite qu'après 30 minutes sans requête.
        if (resultat.Profil != null && _memoire.EstNouvelleSession(compteWindows))
            await JournaliserConnexionAsync(resultat.Profil, protocole);
        return resultat;
    }

    private async Task<ResultatAccesWindows> VerifierCompteAsync(string compteWindows, IdentiteWindows identite, string? protocole)
    {
        // 3. Employé ayant ce compte Windows ET un accès à SopalTrace.
        var user = await _userRepository.GetUserByCompteWindowsAsync(compteWindows);
        if (user == null)
            return await RefuserAsync(StatutConnexionWindows.CompteNonAssocie, identite.ToString(), identite.Compte,
                $"Aucun accès SopalTrace pour {identite}");

        if (!user.Employe.Actif)
            return await RefuserAsync(StatutConnexionWindows.CompteDesactive, identite.ToString(), user.Matricule, "Employé inactif dans l'ERP");

        // 4. Accès déjà accordé par lien d'activation, puis compte Windows ajouté dans l'ERP : le lien devient sans objet.
        if (user.AccountStatus == AccountStates.Invited)
        {
            InvitationsCompte.ActiverParWindows(user);
            await _userRepository.UpdateUserAsync(user);
        }

        // 5. Mêmes règles de compte que la connexion par mot de passe. Le verrouillage après échecs de mot de passe
        //    ne s'applique pas : il protège contre la devinette du mot de passe, que Kerberos n'utilise pas ici.
        if (!AccountStates.PeutSeConnecter(user.AccountStatus) || user.RoleApp is not { } role)
            return await RefuserAsync(StatutConnexionWindows.CompteDesactive, identite.ToString(), user.Matricule,
                $"Compte {AccountStates.Libelle(user.AccountStatus)}");

        return new ResultatAccesWindows(StatutConnexionWindows.Reussie, compteWindows,
            new ProfilWindows(user.Id, user.Matricule, user.NomComplet, role, compteWindows));
    }

    private async Task JournaliserConnexionAsync(ProfilWindows profil, string? protocole)
    {
        var user = await _userRepository.GetByIdAsync(profil.Id);
        if (user != null)
        {
            user.DateDerniereConnexion = DateTime.Now;
            await _userRepository.UpdateUserAsync(user);
        }
        await _journalRepository.LogActionAsync(profil.Matricule, "CONNEXION_WINDOWS", $"Succès ({protocole}, {profil.CompteWindows})");
        _logger.LogInformation("Connexion Windows de {Matricule} ({Compte}, {Protocole})", profil.Matricule, profil.CompteWindows, protocole);
    }

    private async Task<ResultatAccesWindows> RefuserAsync(StatutConnexionWindows statut, string? compteWindows, string trace, string motif)
    {
        if (_memoire.DoitJournaliserRefus($"{trace}:{motif}"))
        {
            _logger.LogWarning("Connexion Windows refusée pour {Trace} : {Motif}", trace, motif);
            await _journalRepository.LogActionAsync(trace, "CONNEXION_WINDOWS_ECHEC", motif);
        }
        return new ResultatAccesWindows(statut, compteWindows);
    }
}
