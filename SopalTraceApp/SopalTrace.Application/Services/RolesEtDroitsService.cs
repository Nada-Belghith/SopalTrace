using Microsoft.Extensions.Logging;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Helpers;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Application.Services;

/// <summary>Voir <see cref="IRolesEtDroitsService"/>. Les droits eux-mêmes sont fixés par le programme (<see cref="Droits"/>).</summary>
public class RolesEtDroitsService : IRolesEtDroitsService
{
    private const int LongueurMinNom = 3;
    private const int LongueurMaxNom = 100;

    private readonly IRolesEtDroitsRepository _depot;
    private readonly IDroitsParRole _droitsParRole;
    private readonly IProtectionAcces _protection;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<RolesEtDroitsService> _logger;

    public RolesEtDroitsService(IRolesEtDroitsRepository depot, IDroitsParRole droitsParRole, IProtectionAcces protection,
        ICurrentUserService currentUser, ILogger<RolesEtDroitsService> logger)
    {
        _depot = depot;
        _droitsParRole = droitsParRole;
        _protection = protection;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<RolesEtDroitsDto> GetAsync()
    {
        var roles = new List<RoleRightsDto>();
        foreach (var role in await _depot.GetRolesAsync()) roles.Add(await CompleterAsync(role));
        return new(await _depot.GetModulesAsync(), roles);
    }

    public Task<string?> NomAsync(string? codeRole) => codeRole == null ? Task.FromResult<string?>(null) : _depot.GetNomAsync(codeRole);

    public async Task<RoleRightsDto> CreerAsync(CreateRoleRequest request)
    {
        var nom = await NomValideAsync(request.Label);
        var droits = DroitsValides(request.Rights);
        await VerifierAjoutAsync(droits);
        var code = CodeRole.Libre(nom, await _depot.GetCodesAsync());

        await _depot.CreerAsync(code, nom, droits, _currentUser.MatriculeRequis);
        _droitsParRole.Oublier(code);
        _logger.LogInformation("Rôle {Role} créé par {Admin} : {Droits}", code, _currentUser.Matricule, droits);
        return await RoleAsync(code);
    }

    public async Task<RoleRightsDto> EnregistrerAsync(string codeRole, SaveRoleRightsRequest request)
    {
        var role = await RoleAsync(codeRole);
        var demandes = DroitsValides(request.Rights);
        var nom = request.Label == null ? role.Label : await NomValideAsync(request.Label, role.Code);
        await _protection.VerifierPorteeAsync(role.Code, role.Label);

        if (request.DisplayedRights != null && !role.Rights.ToHashSet().SetEquals(request.DisplayedRights))
            throw new ConflitConcurrenceException($"Les droits du profil « {role.Label} » ont été modifiés entre-temps.");

        var ajoutes = demandes.Except(role.Rights).ToList();
        var retires = role.Rights.Except(demandes).ToList();
        if (ajoutes.Count == 0 && retires.Count == 0 && nom == role.Label) return role;
        await VerifierAjoutAsync(ajoutes);
        if (retires.Any(role.LockedRights.Contains))
            throw new RegleMetierException($"« {role.Label} » est le seul profil dont un utilisateur actif gère tous les accès : donnez d'abord ces droits à un autre profil, attribué à un utilisateur actif.");

        await _depot.EnregistrerAsync(role.Code, nom, ajoutes, retires, _currentUser.MatriculeRequis);
        _droitsParRole.Oublier(role.Code);
        _logger.LogInformation("Rôle {Role} ({Nom}) modifié par {Admin} : droits ajoutés {Ajoutes}, retirés {Retires}",
            role.Code, nom, _currentUser.Matricule, ajoutes, retires);
        return await RoleAsync(role.Code);
    }

    public async Task SupprimerAsync(string codeRole)
    {
        var role = await RoleAsync(codeRole);
        await _protection.VerifierPorteeAsync(role.Code, role.Label);
        if (role.BuiltIn)
            throw new RegleMetierException($"Le profil « {role.Label} » fait partie de l'application : il ne se supprime pas.");
        if (await _depot.CompterAttributionsAsync(role.Code) is > 0 and var attributions)
            throw new RegleMetierException($"Le profil « {role.Label} » est encore attribué {attributions} fois (comptes désactivés et profils pré-attribués compris). "
                + "Donnez d'abord un autre profil à ces utilisateurs.");

        await _depot.SupprimerAsync(role.Code, _currentUser.MatriculeRequis);
        _droitsParRole.Oublier(role.Code);
        _logger.LogInformation("Rôle {Role} supprimé par {Admin}", role.Code, _currentUser.Matricule);
    }

    private async Task VerifierAjoutAsync(IEnumerable<string> ajoutes)
    {
        if ((await _protection.HorsDePorteeAsync(ajoutes)).Count > 0)
            throw new RegleMetierException("Vous ne pouvez pas donner, sur les utilisateurs ou les profils, un droit que vous n'avez pas.");
    }

    private static HashSet<string> DroitsValides(List<string>? droits)
    {
        var demandes = (droits ?? throw new RegleMetierException("La liste des droits est obligatoire.")).ToHashSet();
        return demandes.FirstOrDefault(d => !Droits.Tous.Contains(d)) is { } inconnu
            ? throw new RegleMetierException($"Le droit « {inconnu} » n'existe pas.")
            : demandes;
    }

    /// <summary>Deux noms qui ne diffèrent que par les accents, les majuscules ou la ponctuation se confondraient à l'écran.</summary>
    private async Task<string> NomValideAsync(string? saisi, string? codeRole = null)
    {
        var nom = string.Join(' ', (saisi ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (nom.Length is < LongueurMinNom or > LongueurMaxNom)
            throw new RegleMetierException($"Le nom du profil doit avoir entre {LongueurMinNom} et {LongueurMaxNom} caractères.");
        if (!CodeRole.EstNomLisible(nom))
            throw new RegleMetierException("Le nom du profil doit être écrit en lettres latines.");
        if ((await _depot.GetRolesAsync()).Any(r => r.Code != codeRole && CodeRole.De(r.Label) == CodeRole.De(nom)))
            throw new RegleMetierException($"Un profil « {nom} » existe déjà.");
        return nom;
    }

    private async Task<RoleRightsDto> RoleAsync(string codeRole) =>
        (await _depot.GetRolesAsync(codeRole)).FirstOrDefault() is { } role
            ? await CompleterAsync(role)
            : throw new RessourceIntrouvableException($"Le profil « {codeRole} » n'existe pas ou n'est plus actif.");

    private async Task<RoleRightsDto> CompleterAsync(RoleRightsDto role)
    {
        // Droits absents que l'utilisateur connecté ne peut pas donner ; droits présents que le dernier gestionnaire doit garder.
        var verrouilles = await _protection.HorsDePorteeAsync(Droits.GestionDesAcces.Except(role.Rights));
        if (Droits.GestionDesAcces.All(role.Rights.Contains) && !await _protection.GereeParUnAutreRoleAsync(role.Code))
            verrouilles.AddRange(Droits.GestionDesAcces);
        return role with
        {
            LockedRights = verrouilles,
            BuiltIn = RolesApp.EstDOrigine(role.Code),
            Protected = (await _protection.HorsDePorteeAsync(role.Rights)).Count > 0
        };
    }
}
