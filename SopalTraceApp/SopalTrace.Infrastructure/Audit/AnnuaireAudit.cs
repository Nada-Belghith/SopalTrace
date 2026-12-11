using Microsoft.EntityFrameworkCore;
using Sopal.Audit;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Audit;

/// <summary>Noms des employés, et des fonctions : une fonction est un droit, nommé comme dans « Profils et droits ».</summary>
public sealed class AnnuaireAudit(SopalTraceDbContext bd) : IAnnuaireAudit
{
    private IReadOnlyDictionary<string, string>? _fonctions;

    public async Task<IReadOnlyDictionary<string, string>> UtilisateursAsync(IReadOnlyCollection<string> ids) =>
        await bd.Employes.AsNoTracking().Where(e => ids.Contains(e.Matricule)).ToDictionaryAsync(e => e.Matricule, e => e.Nom);

    public async Task<IReadOnlyList<string>> ChercherUtilisateursAsync(string texte) =>
        await bd.Employes.AsNoTracking().Where(e => e.Matricule == texte || e.Nom.Contains(texte)).Select(e => e.Matricule).Take(500).ToListAsync();

    public async Task<IReadOnlyDictionary<string, string>> FonctionsAsync()
    {
        if (_fonctions != null) return _fonctions;
        var droits = await bd.Droits.AsNoTracking().Select(d => new { d.Code, d.Libelle, Module = d.Module.Libelle })
            .ToDictionaryAsync(d => d.Code, d => $"{d.Module} : {d.Libelle}");
        droits["TACHE_AUTOMATIQUE"] = "Tâche automatique";
        return _fonctions = droits;
    }
}
