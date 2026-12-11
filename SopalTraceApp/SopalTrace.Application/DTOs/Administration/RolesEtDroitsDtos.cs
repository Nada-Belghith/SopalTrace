namespace SopalTrace.Application.DTOs.Administration;

/// <summary>Requires : droit de consultation sans lequel celui-ci ne sert à rien ; l'écran les coche ensemble.</summary>
public record DroitDto(string Code, string Label, string? Requires);

public record ModuleDto(string Code, string Label, List<DroitDto> Rights);

/// <summary>
/// Rights : droits cochés ; BuiltIn : rôle d'origine, qui ne se supprime pas. Selon l'utilisateur connecté (IProtectionAcces) :
/// LockedRights, droits qu'il ne peut ni cocher ni décocher ; Protected, rôle auquel il ne peut pas toucher.
/// </summary>
public record RoleRightsDto(string Code, string Label, int Users, List<string> Rights, List<string> LockedRights, bool BuiltIn, bool Protected);

/// <summary>Contenu de l'écran « Profils et droits ».</summary>
public record RolesEtDroitsDto(List<ModuleDto> Modules, List<RoleRightsDto> Roles);

/// <summary>
/// Rights : tous les droits cochés ; DisplayedRights : ceux qui l'étaient à l'ouverture de l'écran, pour refuser d'écraser
/// la modification d'un autre administrateur ; Label : nouveau nom, ou null pour garder l'actuel.
/// </summary>
public record SaveRoleRightsRequest(List<string>? Rights, List<string>? DisplayedRights, string? Label = null);

public record CreateRoleRequest(string? Label, List<string>? Rights);
