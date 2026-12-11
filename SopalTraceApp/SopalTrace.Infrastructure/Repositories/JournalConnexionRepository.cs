using System;
using System.Threading.Tasks;
using Sopal.Audit;
using SopalTrace.Application.Interfaces;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Data;

namespace SopalTrace.Infrastructure.Repositories;

public class JournalConnexionRepository : IJournalConnexionRepository
{
    private readonly SopalTraceDbContext _context;
    private readonly IContexteAudit _contexte;

    public JournalConnexionRepository(SopalTraceDbContext context, IContexteAudit contexte)
    {
        _context = context;
        _contexte = contexte;
    }

    public async Task LogActionAsync(string matricule, string action, string details)
    {
        _context.JournalConnexions.Add(new JournalConnexion
        {
            Id = Guid.NewGuid(),
            // Longueurs des colonnes : un matricule saisi à l'inscription n'est pas garanti valide.
            Matricule = Couper(matricule, 20),
            Action = action,
            Details = Couper(details, 255),
            DateAction = DateTime.Now,
            AdresseIp = _contexte.AdresseIp
        });
        await _context.SaveChangesAsync();
    }

    private static string Couper(string? texte, int longueur)
        => string.IsNullOrEmpty(texte) || texte.Length <= longueur ? texte ?? string.Empty : texte[..longueur];
}
