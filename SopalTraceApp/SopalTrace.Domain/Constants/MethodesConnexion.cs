namespace SopalTrace.Domain.Constants;

/// <summary>
/// Méthode de connexion d'un compte, déduite de l'annuaire (Employe.CompteWindows) et du rôle :
/// compte Windows renseigné → ouverture automatique par la session Windows ; NULL → formulaire matricule / mot de passe.
/// Exception : un administrateur ayant un compte Windows garde aussi le formulaire (accès de secours).
/// </summary>
public static class MethodesConnexion
{
    public const string Windows = "WINDOWS";
    public const string Formulaire = "FORM";
    public const string WindowsEtFormulaire = "WINDOWS_AND_FORM";

    public static string Pour(string? compteWindows, string? role) =>
        string.IsNullOrEmpty(compteWindows) ? Formulaire
        : role == RolesApp.Admin ? WindowsEtFormulaire
        : Windows;

    public static bool FormulaireAutorise(string? compteWindows, string? role) => Pour(compteWindows, role) != Windows;
}
