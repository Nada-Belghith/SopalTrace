using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using SopalTrace.Application.Interfaces;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SopalTrace.Infrastructure.Data.Interceptors;

/// <summary>
/// Avant chaque enregistrement :
/// - attribue un identifiant GUID séquentiel aux nouvelles entités (index non fragmentés) ;
/// - renseigne l'auteur (matricule) et la date de création / modification.
/// Le journal des modifications est tenu par le module Sopal.Audit, après lui.
/// </summary>
public class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private static readonly SequentialGuidValueGenerator GenerateurGuid = new();

    private readonly ICurrentUserService _currentUserService;

    public AuditableEntityInterceptor(ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        PreparerEnregistrement(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        PreparerEnregistrement(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void PreparerEnregistrement(DbContext? context)
    {
        if (context == null) return;

        context.ChangeTracker.DetectChanges();
        var entrees = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        var matricule = _currentUserService.Matricule;
        var maintenant = DateTime.Now;

        foreach (var entree in entrees)
        {
            if (entree.State == EntityState.Added)
            {
                AttribuerIdentifiant(entree);
                Renseigner(entree, "CreePar", matricule);
                Renseigner(entree, "CreeLe", maintenant);
            }
            else if (entree.State == EntityState.Modified)
            {
                Renseigner(entree, "ModifiePar", matricule);
                Renseigner(entree, "ModifieLe", maintenant);
            }
        }
    }

    private static void AttribuerIdentifiant(EntityEntry entree)
    {
        var cle = entree.Metadata.FindPrimaryKey();
        if (cle?.Properties.Count != 1 || cle.Properties[0].ClrType != typeof(Guid)) return;

        var propriete = entree.Property(cle.Properties[0].Name);
        if (propriete.CurrentValue is Guid id && id == Guid.Empty)
            propriete.CurrentValue = GenerateurGuid.Next(entree);
    }

    /// <summary>Renseigne une colonne d'auteur ou de date si elle existe ; un auteur absent laisse la valeur fournie par le code.</summary>
    private static void Renseigner(EntityEntry entree, string nom, object? valeur)
    {
        if (valeur == null) return;
        var propriete = entree.Properties.FirstOrDefault(p => p.Metadata.Name == nom);
        if (propriete != null) propriete.CurrentValue = valeur;
    }
}
