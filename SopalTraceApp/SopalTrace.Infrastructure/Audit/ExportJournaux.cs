using ClosedXML.Excel;
using Sopal.Audit;
using SopalTrace.Application.DTOs.Administration;
using SopalTrace.Application.Interfaces;

namespace SopalTrace.Infrastructure.Audit;

/// <summary>Classeurs Excel de l'écran « Journaux ».</summary>
public sealed class ExportJournaux(IConsultationAudit audit, IUserAdministrationRepository utilisateurs)
{
    /// <summary>Au-delà, seules les lignes les plus récentes sont exportées : le classeur le dit.</summary>
    public const int LignesMaximum = 20_000;

    private static readonly Dictionary<string, string> Actions = new()
    {
        [ActionsAudit.Creation] = "Création", [ActionsAudit.Modification] = "Modification", [ActionsAudit.Suppression] = "Suppression",
        [ActionsAudit.Refus] = "Accès refusé", [ActionsAudit.Export] = "Téléchargement"
    };

    public async Task<byte[]> ModificationsAsync(RechercheAudit recherche)
    {
        var lignes = await audit.ExporterAsync(recherche, LignesMaximum);
        return Classeur("Modifications",
            ["Date", "Matricule", "Utilisateur", "Objet", "Nom", "Élément", "Action", "Champ", "Avant", "Après", "Fonction", "Adresse IP"],
            lignes.SelectMany(l => (l.Ligne.Champs.Count > 0 ? l.Ligne.Champs : [new ChampAudit("", null, null)]).Select(c => new object?[]
            {
                l.Operation.Date, l.Operation.UtilisateurId, l.Operation.Utilisateur, l.Operation.Objet, l.Operation.Nom,
                $"{l.Ligne.Objet} {l.Ligne.Nom}".Trim(), Actions.GetValueOrDefault(l.Ligne.Action, l.Ligne.Action), c.Champ, c.Avant, c.Apres,
                l.Operation.Fonction, l.Operation.AdresseIp
            })), lignes.Count == LignesMaximum);
    }

    public async Task<byte[]> ConnexionsAsync(ConnectionLogCriteria criteres)
    {
        (criteres.Page, criteres.PageSize) = (1, LignesMaximum);
        var page = await utilisateurs.GetConnectionLogAsync(criteres);
        return Classeur("Connexions", ["Date", "Matricule", "Utilisateur", "Événement", "Détails", "Adresse IP"],
            page.Items.Select(l => new object?[] { l.Date, l.Matricule, l.FullName, l.Action, l.Details, l.IpAddress }), page.Total > LignesMaximum);
    }

    private static byte[] Classeur(string nom, string[] titres, IEnumerable<object?[]> lignes, bool incomplet)
    {
        using var classeur = new XLWorkbook();
        var feuille = classeur.AddWorksheet(nom);
        for (var c = 0; c < titres.Length; c++) feuille.Cell(1, c + 1).Value = titres[c];
        var numero = 1;
        foreach (var ligne in lignes)
        {
            numero++;
            for (var c = 0; c < ligne.Length; c++)
                // Texte écrit comme valeur, jamais comme formule : une saisie commençant par « = » reste du texte.
                feuille.Cell(numero, c + 1).Value = ligne[c] switch { null => Blank.Value, DateTime d => d, var v => Couper(v.ToString()!) };
        }
        feuille.Column(1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm:ss";
        feuille.Row(1).Style.Font.Bold = true;
        feuille.SheetView.FreezeRows(1);
        feuille.RangeUsed()!.SetAutoFilter();
        feuille.Columns().AdjustToContents(1, Math.Min(numero, 200), 8, 60);
        if (incomplet) feuille.Cell(numero + 2, 1).Value = $"Limité aux {LignesMaximum} lignes les plus récentes : réduisez la période.";
        using var flux = new MemoryStream();
        classeur.SaveAs(flux);
        return flux.ToArray();
    }

    /// <summary>Limite d'Excel : 32 767 caractères par cellule.</summary>
    private static string Couper(string texte) => texte.Length <= 32_000 ? texte : texte[..32_000] + "…";
}
