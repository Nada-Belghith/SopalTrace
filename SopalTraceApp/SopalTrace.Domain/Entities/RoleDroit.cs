namespace SopalTrace.Domain.Entities;

/// <summary>Droit coché pour un rôle.</summary>
public partial class RoleDroit
{
    public int RoleId { get; set; }

    public int DroitId { get; set; }

    public virtual AppRole Role { get; set; } = null!;

    public virtual Droit Droit { get; set; } = null!;
}
