namespace SopalTrace.Application.Helpers;

/// <summary>
/// Identité Windows découpée en domaine et compte. Le serveur la reçoit sous deux formes selon l'hébergement :
/// « SOPAL\jdupont » (IIS / Windows) ou « jdupont@SOPAL.LOCAL » (principal Kerberos, Kestrel sous Linux).
/// Le compte est normalisé en minuscules ; pour la forme enregistrée, voir AuthWindowsSettings.NomEnregistre.
/// </summary>
public sealed record IdentiteWindows(string? Domaine, string Compte)
{
    /// <summary>Longueur maximale acceptée (sAMAccountName : 20 caractères ; marge pour d'autres annuaires).</summary>
    public const int LongueurMaximale = 104;

    // Caractères interdits dans un nom de compte Active Directory.
    private static readonly char[] CaracteresInterdits = "\"/\\[]:;|=,+*?<>@ ".ToCharArray();

    /// <summary>null si le nom est vide ou mal formé.</summary>
    public static IdentiteWindows? Analyser(string? nom)
    {
        if (string.IsNullOrWhiteSpace(nom)) return null;
        nom = nom.Trim();

        string? domaine = null;
        string compte = nom;
        var barre = nom.IndexOf('\\');
        var arobase = nom.LastIndexOf('@');
        if (barre >= 0)
        {
            domaine = nom[..barre];
            compte = nom[(barre + 1)..];
        }
        else if (arobase >= 0)
        {
            compte = nom[..arobase];
            domaine = nom[(arobase + 1)..];
        }

        compte = compte.Trim().ToLowerInvariant();
        domaine = string.IsNullOrWhiteSpace(domaine) ? null : domaine.Trim();

        if (compte.Length == 0 || compte.Length > LongueurMaximale || compte.IndexOfAny(CaracteresInterdits) >= 0)
            return null;
        if (domaine != null && domaine.IndexOfAny(CaracteresInterdits) >= 0)
            return null;

        return new IdentiteWindows(domaine, compte);
    }

    public override string ToString() => Domaine == null ? Compte : $"{Domaine}\\{Compte}";
}
