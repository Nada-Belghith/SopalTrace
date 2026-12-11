using System;
using System.Collections.Generic;

namespace SopalTrace.Domain.Entities;

public partial class UtilisateursApp
{
    public Guid Id { get; set; }

    public int EmployeId { get; set; }

    public string? MotDePasseHash { get; set; }

    public int? RoleId { get; set; }

    public string AccountStatus { get; set; } = null!;

    public string? CodeRecuperationHash { get; set; }

    public DateTime? DateExpirationCode { get; set; }

    public int NombreTentativesCode { get; set; }

    public DateTime? DateCreation { get; set; }

    public DateTime? DateDerniereConnexion { get; set; }

    public string? ActivationTokenHash { get; set; }

    public DateTime? ActivationTokenExpiresAt { get; set; }

    public string? ReviewedBy { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? ReviewComment { get; set; }

    public int FailedLoginCount { get; set; }

    public DateTime? LockoutEndsAt { get; set; }

    public Guid SecurityStamp { get; set; }

    public virtual Employe Employe { get; set; } = null!;

    public virtual ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public virtual AppRole? Role { get; set; }
}
