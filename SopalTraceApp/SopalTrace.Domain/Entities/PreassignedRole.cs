using System;
using System.Collections.Generic;

namespace SopalTrace.Domain.Entities;

public partial class PreassignedRole
{
    public int EmployeId { get; set; }

    public int RoleId { get; set; }

    public string AssignedBy { get; set; } = null!;

    public DateTime AssignedAt { get; set; }

    public virtual Employe Employe { get; set; } = null!;

    public virtual AppRole Role { get; set; } = null!;
}
