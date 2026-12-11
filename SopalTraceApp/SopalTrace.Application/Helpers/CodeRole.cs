using System.Globalization;
using System.Text;

namespace SopalTrace.Application.Helpers;

/// <summary>Code d'un rôle créé à l'écran, tiré de son nom : « Chef d'équipe » → CHEF_D_EQUIPE. Il ne change plus ensuite.</summary>
public static class CodeRole
{
    // 50 en base, moins la place d'un numéro.
    private const int LongueurMax = 45;

    public static string De(string nom)
    {
        var code = new StringBuilder();
        foreach (var c in nom.Normalize(NormalizationForm.FormD).ToUpperInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(c)) code.Append(c);
            else if (code.Length > 0 && code[^1] != '_') code.Append('_');
        }
        return code.ToString(0, Math.Min(code.Length, LongueurMax)).TrimEnd('_');
    }

    /// <summary>Même code suivi d'un numéro s'il est déjà pris (rôle supprimé, par exemple).</summary>
    public static string Libre(string nom, IReadOnlyCollection<string> pris)
    {
        var code = De(nom);
        var libre = code;
        for (var n = 2; pris.Contains(libre); n++) libre = $"{code}_{n}";
        return libre;
    }

    /// <summary>Le nom est enregistré en caractères latins (AppRole.Label) : d'autres écritures y deviendraient des « ? ».</summary>
    public static bool EstNomLisible(string nom) => De(nom).Length > 0 && nom.All(c => c <= 'ÿ' && !char.IsControl(c) || c is '’' or 'œ' or 'Œ');
}
