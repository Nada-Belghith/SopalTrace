namespace SopalTrace.Domain.Entities;

/// <summary>Fonction de l'application ; Code : voir <see cref="Constants.Droits"/>.</summary>
public partial class Droit
{
    public int Id { get; set; }

    public int ModuleId { get; set; }

    public string Code { get; set; } = null!;

    public string Libelle { get; set; } = null!;

    public virtual Module Module { get; set; } = null!;

    public virtual ICollection<RoleDroit> RoleDroits { get; set; } = new List<RoleDroit>();
}
