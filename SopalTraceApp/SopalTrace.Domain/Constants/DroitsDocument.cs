namespace SopalTrace.Domain.Constants;

/// <summary>Droits d'écriture d'un type de document : seul endroit qui relie un type à ses droits.</summary>
public sealed record DroitsDocument(string Creer, string Modifier, string Archiver, string? Supprimer)
{
    private static readonly DroitsDocument ModeleFabrication = new(Droits.ModelesFabrication.Creer, Droits.ModelesFabrication.Modifier,
        Droits.ModelesFabrication.Archiver, null);
    private static readonly DroitsDocument PlanFabrication = new(Droits.PlansFabrication.Creer, Droits.PlansFabrication.Modifier,
        Droits.PlansFabrication.Archiver, Droits.PlansFabrication.Supprimer);
    private static readonly DroitsDocument VerifMachine = new(Droits.VerifMachine.Creer, Droits.VerifMachine.Modifier,
        Droits.VerifMachine.Archiver, Droits.VerifMachine.Supprimer);
    private static readonly DroitsDocument Echantillonnage = new(Droits.Echantillonnage.Creer, Droits.Echantillonnage.Modifier,
        Droits.Echantillonnage.Archiver, Droits.Echantillonnage.Supprimer);
    private static readonly DroitsDocument PlanControle = new(Droits.PlansControle.Creer, Droits.PlansControle.Modifier,
        Droits.PlansControle.Archiver, Droits.PlansControle.Supprimer);

    /// <param name="typeDocumentCode">Voir <see cref="TypesDocument"/>.</param>
    public static DroitsDocument De(string typeDocumentCode) => typeDocumentCode switch
    {
        TypesDocument.ModeleFabrication => ModeleFabrication,
        TypesDocument.PlanFabrication => PlanFabrication,
        TypesDocument.VerifMachine => VerifMachine,
        TypesDocument.PlanEchantillonnage => Echantillonnage,
        _ => PlanControle
    };

    /// <summary>
    /// Enregistrer : un brouillon appartient encore à la création ; ensuite, c'est une modification. Un seul droit suffit.
    /// </summary>
    public IReadOnlyList<string> PourEnregistrer(string? statutActuel) =>
        statutActuel == StatutsPlan.Brouillon ? new[] { Creer, Modifier } : new[] { Modifier };

    /// <summary>Changer le statut : activer un brouillon termine sa création ; sinon, c'est archiver ou réactiver.</summary>
    public IReadOnlyList<string> PourStatut(string? statutActuel, string statut) =>
        statutActuel == StatutsPlan.Brouillon && statut == StatutsPlan.Actif ? new[] { Creer, Modifier } : new[] { Archiver };
}
