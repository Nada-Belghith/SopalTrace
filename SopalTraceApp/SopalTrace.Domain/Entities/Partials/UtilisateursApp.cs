using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Domain.Entities;

// Complément du code généré (Database First) : ce fichier n'est pas écrasé par le scaffold.
public partial class UtilisateursApp
{
    /// <summary>Statut par défaut identique au DEFAULT SQL : une inscription est d'abord une demande.</summary>
    public UtilisateursApp()
    {
        AccountStatus = AccountStates.PendingApproval;
    }

    // Identité lue dans Employe, toujours chargé avec le compte (jamais copiée ici).
    // Ces raccourcis ne se traduisent pas en SQL : une requête passe par u.Employe.
    public string Matricule => Employe.Matricule;
    public string NomComplet => Employe.Nom;
    public string? Email => Employe.Email;
    public string? CompteWindows => Employe.CompteWindows;

    /// <summary>Code du rôle (voir RolesApp), lu dans AppRole ; le rôle est toujours chargé avec le compte.</summary>
    public string? RoleApp => Role?.Code;

    /// <summary>Compte d'un employé, à l'état de demande : sans rôle ni accès.</summary>
    public static UtilisateursApp Pour(Employe employe, DateTime maintenant) => new()
    {
        Id = Guid.NewGuid(),
        EmployeId = employe.Id,
        Employe = employe,
        SecurityStamp = Guid.NewGuid(),
        DateCreation = maintenant
    };

    public void AttribuerRole(AppRole role)
    {
        Role = role;
        RoleId = role.Id;
    }

    /// <summary>
    /// Seul point de changement du statut : la transition doit figurer dans <see cref="AccountStates"/>.
    /// Le rôle obligatoire est aussi garanti par la base ; le moyen de connexion, lui, porte sur deux tables
    /// (mot de passe ici, compte Windows dans Employe) et n'est contrôlé qu'ici.
    /// </summary>
    public void PasserA(string nouveauStatut)
    {
        if (!AccountStates.PeutPasser(AccountStatus, nouveauStatut))
            throw new RegleMetierException(
                $"Action impossible : le compte {Matricule} est « {AccountStates.Libelle(AccountStatus)} » et ne peut pas passer à « {AccountStates.Libelle(nouveauStatut)} ».");

        if (AccountStates.RoleObligatoire(nouveauStatut) && string.IsNullOrEmpty(RoleApp))
            throw new RegleMetierException($"Un profil doit être attribué au compte {Matricule} avant de lui donner accès.");

        // Moyen de connexion obligatoire : mot de passe, ou compte Windows.
        if (nouveauStatut == AccountStates.Active && string.IsNullOrEmpty(MotDePasseHash) && string.IsNullOrEmpty(CompteWindows))
            throw new RegleMetierException($"Le compte {Matricule} ne peut être actif qu'une fois son mot de passe défini ou un compte Windows connu de l'ERP.");

        AccountStatus = nouveauStatut;
    }
}
