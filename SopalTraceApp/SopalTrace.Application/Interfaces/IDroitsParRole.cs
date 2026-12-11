namespace SopalTrace.Application.Interfaces;

/// <summary>
/// Droits d'un rôle, lus à chaque requête (Windows ou formulaire) : jamais écrits dans le jeton, ils changent donc sans
/// reconnexion.
/// </summary>
public interface IDroitsParRole
{
    /// <summary>Codes des droits cochés pour le rôle (voir Droits) ; vide pour un rôle inconnu.</summary>
    Task<IReadOnlySet<string>> LireAsync(string role);

    /// <summary>À appeler après une modification des droits du rôle pour qu'elle s'applique aussitôt.</summary>
    void Oublier(string role);
}
