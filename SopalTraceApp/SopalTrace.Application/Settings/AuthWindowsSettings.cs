using SopalTrace.Application.Helpers;

namespace SopalTrace.Application.Settings;

/// <summary>
/// Connexion Windows intégrée (section « Auth:Windows »). Désactivée par défaut : l'application garde alors
/// uniquement la connexion par matricule et mot de passe.
/// </summary>
public class AuthWindowsSettings
{
    public const string Section = "Auth:Windows";

    /// <summary>Accepte les requêtes authentifiées par la session Windows (Negotiate / Kerberos, sans JWT).</summary>
    public bool Active { get; set; }

    /// <summary>
    /// Domaines acceptés, sous leurs deux formes : nom NetBIOS (« SOPAL », vu par IIS) et royaume Kerberos
    /// (« SOPAL.LOCAL », vu sous Linux). Le PREMIER est le nom NetBIOS : c'est lui qui est écrit dans la table des
    /// employés. Liste vide = aucune connexion Windows acceptée.
    /// </summary>
    public string[] Domaines { get; set; } = Array.Empty<string>();

    /// <summary>
    /// NTLM refusé par défaut : sans authentification mutuelle, vulnérable au relais et à la réutilisation
    /// d'empreinte, et inutilisable derrière un proxy (il exige que la connexion TCP soit conservée).
    /// </summary>
    public bool AutoriserNtlm { get; set; }

    /// <summary>
    /// Forme écrite dans Employe.CompteWindows, la même quel que soit l'hébergement :
    /// « SOPAL\prenom.nom ». null si aucun domaine n'est configuré.
    /// </summary>
    public string? NomEnregistre(IdentiteWindows identite) =>
        Domaines.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)) is { } domaine
            ? $"{domaine.Trim().ToUpperInvariant()}\\{identite.Compte}"
            : null;

    public bool EstDomaineAutorise(string? domaine) =>
        !string.IsNullOrWhiteSpace(domaine)
        && Domaines.Any(d => string.Equals(d.Trim(), domaine.Trim(), StringComparison.OrdinalIgnoreCase));
}
