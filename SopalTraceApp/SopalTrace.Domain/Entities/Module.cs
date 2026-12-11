namespace SopalTrace.Domain.Entities;

/// <summary>Groupe de droits, pour l'affichage.</summary>
public partial class Module
{
    public int Id { get; set; }

    public string Code { get; set; } = null!;

    public string Libelle { get; set; } = null!;

    public virtual ICollection<Droit> Droits { get; set; } = new List<Droit>();
}
