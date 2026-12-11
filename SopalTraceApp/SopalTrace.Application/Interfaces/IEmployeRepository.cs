using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Interfaces;

/// <summary>Annuaire des employés (table Employe, fournie par l'ERP) : lecture seule.</summary>
public interface IEmployeRepository
{
    /// <summary>null si le matricule est inconnu ou si l'employé n'est plus actif.</summary>
    Task<Employe?> GetActifAsync(string matricule);

    /// <summary>E-mails des employés actifs ayant ce rôle métier (voir CodesMetierErp).</summary>
    Task<List<string>> GetEmailsParRoleMetierAsync(string roleMetier);

    /// <summary>Boîte partagée : l'adresse est celle de plusieurs employés actifs.</summary>
    Task<bool> EstEmailPartageAsync(string email);
}
