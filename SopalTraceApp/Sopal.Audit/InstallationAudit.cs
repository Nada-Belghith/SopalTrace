using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sopal.Audit;

/// <summary>Les quatre branchements d'une application, voir README.md.</summary>
public static class InstallationAudit
{
    public static IServiceCollection AddAudit<TContexte, TAnnuaire>(this IServiceCollection services, Action<OptionsAudit> configurer)
        where TContexte : DbContext where TAnnuaire : class, IAnnuaireAudit
    {
        var options = new OptionsAudit();
        configurer(options);
        services.AddHttpContextAccessor();
        services.AddSingleton(options);
        services.AddScoped<IContexteAudit, ContexteAuditHttp>();
        services.AddScoped<IntercepteurAudit>();
        services.AddScoped<IAnnuaireAudit, TAnnuaire>();
        services.AddScoped<IConsultationAudit, ConsultationAudit<TContexte>>();
        services.AddScoped<IJournalAudit, JournalAudit<TContexte>>();
        return services;
    }

    /// <summary>Dans AddDbContext, après les autres intercepteurs : l'audit voit les valeurs définitives.</summary>
    public static DbContextOptionsBuilder AddAudit(this DbContextOptionsBuilder bd, IServiceProvider services) =>
        bd.AddInterceptors(services.GetRequiredService<IntercepteurAudit>());

    /// <summary>Après UseAuthentication, avant UseAuthorization : accès refusés et fichiers téléchargés.</summary>
    public static IApplicationBuilder UseAudit(this IApplicationBuilder app) => app.UseMiddleware<SuiviRequetes>();

    /// <summary>Dans OnModelCreating. La table est créée par Sql/Installer.sql.</summary>
    public static ModelBuilder AddAudit(this ModelBuilder modele, string table = "AuditLog")
    {
        modele.Entity<AuditLog>(e =>
        {
            // SQL Server : sans cela, l'INSERT … OUTPUT d'EF est refusé sur une table qui a un trigger.
            e.ToTable(table, t => t.HasTrigger("TR_AuditLog_AppendOnly"));
            e.HasKey(a => a.Id);
            e.Property(a => a.Operation).HasMaxLength(150).IsUnicode(false);
            e.Property(a => a.TableName).HasMaxLength(128).IsUnicode(false);
            e.Property(a => a.EntityId).HasMaxLength(100).IsUnicode(false);
            e.Property(a => a.EntityLabel).HasMaxLength(300);
            e.Property(a => a.RootTable).HasMaxLength(128).IsUnicode(false);
            e.Property(a => a.RootId).HasMaxLength(100).IsUnicode(false);
            e.Property(a => a.RootLabel).HasMaxLength(300);
            e.Property(a => a.Action).HasMaxLength(10).IsUnicode(false);
            e.Property(a => a.UserId).HasMaxLength(100).IsUnicode(false);
            e.Property(a => a.IpAddress).HasMaxLength(45).IsUnicode(false);
            e.Property(a => a.OccurredAt).HasPrecision(3);
        });
        return modele;
    }
}
