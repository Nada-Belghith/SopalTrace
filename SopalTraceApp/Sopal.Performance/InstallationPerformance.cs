using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sopal.Performance;

/// <summary>Les trois branchements d'une application, voir README.md.</summary>
public static class InstallationPerformance
{
    public static IServiceCollection AddPerformance<TContexte>(this IServiceCollection services, Action<OptionsPerformance>? configurer = null)
        where TContexte : DbContext
    {
        var options = new OptionsPerformance();
        configurer?.Invoke(options);
        services.AddSingleton(options);
        services.AddSingleton(_ => new CollecteurPerformance());
        services.AddSingleton<EcriturePerformance<TContexte>>();
        services.AddHostedService<TacheEcriturePerformance<TContexte>>();
        services.AddScoped<IConsultationPerformance, ConsultationPerformance<TContexte>>();
        return services;
    }

    /// <summary>Tout premier middleware (après UseForwardedHeaders) : mesure aussi les erreurs rendues par les suivants.</summary>
    public static IApplicationBuilder UsePerformance(this IApplicationBuilder app) => app.UseMiddleware<SuiviRequetes>();

    /// <summary>Dans OnModelCreating. Les tables sont créées par Sql/Installer.sql.</summary>
    public static ModelBuilder AddPerformance(this ModelBuilder modele)
    {
        modele.Entity<PerfRequete>(e =>
        {
            e.ToTable("PerfRequete");
            e.HasKey(m => m.Id);
            e.Property(m => m.Minute).HasColumnType("datetime2(0)");
            e.Property(m => m.Methode).HasMaxLength(10).IsUnicode(false);
            e.Property(m => m.Route).HasMaxLength(300).IsUnicode(false);
            e.HasIndex(m => m.Minute);
        });
        modele.Entity<PerfSysteme>(e =>
        {
            e.ToTable("PerfSysteme");
            e.HasKey(m => m.Id);
            e.Property(m => m.Minute).HasColumnType("datetime2(0)");
            e.Property(m => m.Serveur).HasMaxLength(100).IsUnicode(false);
            e.HasIndex(m => m.Minute);
        });
        return modele;
    }
}
