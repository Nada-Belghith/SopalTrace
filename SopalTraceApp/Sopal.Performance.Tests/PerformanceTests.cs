using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sopal.Performance.Tests;

public class HistogrammeTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0)]
    [InlineData(11, 1)]
    [InlineData(500, 5)]
    [InlineData(501, 6)]
    [InlineData(10000, 9)]
    [InlineData(60000, 10)]
    public void Palier_range_la_duree_sous_sa_borne_haute(long ms, int palier) => Assert.Equal(palier, Histogramme.Palier(ms));

    [Fact]
    public void Percentile_interpole_dans_le_palier()
    {
        var paliers = new long[Histogramme.NombrePaliers];
        paliers[3] = 100;                                         // 100 requêtes entre 50 et 100 ms
        Assert.Equal(75, Histogramme.Percentile(paliers, 0.50, 100));
        Assert.Equal(98, Histogramme.Percentile(paliers, 0.95, 100));
    }

    [Fact]
    public void Percentile_ne_depasse_pas_la_duree_maximale_vue()
    {
        var paliers = new long[Histogramme.NombrePaliers];
        paliers[10] = 10;                                         // au-delà de 10 s, maximum 12 s
        Assert.Equal(11980, Histogramme.Percentile(paliers, 0.99, 12000));
        Assert.Equal(12000, Histogramme.Percentile(paliers, 1, 12000));
        paliers[10] = 0;
        paliers[2] = 1;                                           // une requête de 30 ms
        Assert.Equal(30, Histogramme.Percentile(paliers, 0.99, 30));
    }

    [Fact]
    public void Sans_requete_ni_percentile_ni_apdex()
    {
        var vide = new long[Histogramme.NombrePaliers];
        Assert.Null(Histogramme.Percentile(vide, 0.95, 0));
        Assert.Null(Histogramme.Apdex(vide, 0));
    }

    [Fact]
    public void Apdex_satisfaisantes_tolerables_et_erreurs()
    {
        var paliers = new long[Histogramme.NombrePaliers];
        paliers[2] = 50;                                          // ≤ 500 ms : satisfaisantes
        paliers[6] = 50;                                          // 500 ms – 2 s : tolérables
        Assert.Equal(0.75, Histogramme.Apdex(paliers, 0));
        Assert.Equal(0.25, Histogramme.Apdex(paliers, 50));       // 50 erreurs rapides : frustrantes
        paliers[6] = 0;
        paliers[9] = 50;                                          // > 2 s : frustrantes
        Assert.Equal(0.5, Histogramme.Apdex(paliers, 0));
    }
}

public class CollecteurTests
{
    private sealed class Horloge(DateTimeOffset depart) : TimeProvider
    {
        public DateTimeOffset Maintenant { get; set; } = depart;
        public override DateTimeOffset GetUtcNow() => Maintenant;
    }

    private static readonly DateTimeOffset Depart = new(2026, 12, 14, 10, 0, 30, TimeSpan.Zero);

    [Fact]
    public void La_minute_en_cours_reste_en_memoire_jusqu_a_sa_fin()
    {
        var horloge = new Horloge(Depart);
        var c = new CollecteurPerformance(horloge);
        c.Debut();
        Assert.Equal(1, c.RequetesEnCours);
        c.Fin("GET", "api/x", 200, 40, "u1");
        Assert.Equal(0, c.RequetesEnCours);
        Assert.Empty(c.Extraire(tout: false));

        horloge.Maintenant = Depart.AddMinutes(1);
        var lignes = c.Extraire(tout: false);
        var (cle, compteur) = Assert.Single(lignes);
        Assert.Equal(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc), cle.Minute);
        Assert.Equal(1, compteur.Nombre);
        Assert.Equal(1, compteur.Paliers[2]);
        Assert.Empty(c.Extraire(tout: true));
    }

    [Fact]
    public void Erreurs_et_minutes_remises_sont_fusionnees()
    {
        var c = new CollecteurPerformance(new Horloge(Depart));
        c.Debut(); c.Fin("GET", "api/x", 500, 100, null);
        c.Debut(); c.Fin("GET", "api/x", 404, 5, null);
        var lignes = c.Extraire(tout: true);
        c.Debut(); c.Fin("GET", "api/x", 200, 3000, null);
        c.Remettre(lignes);
        var (_, compteur) = Assert.Single(c.Extraire(tout: true));
        Assert.Equal((3, 1, 1, 3000, 3105L), (compteur.Nombre, compteur.Erreurs5xx, compteur.Erreurs4xx, compteur.DureeMaxMs, compteur.DureeTotaleMs));
    }

    [Fact]
    public void Utilisateurs_actifs_sur_quinze_minutes()
    {
        var horloge = new Horloge(Depart);
        var c = new CollecteurPerformance(horloge);
        c.Debut(); c.Fin("GET", "api/x", 200, 1, "u1");
        horloge.Maintenant = Depart.AddMinutes(10);
        c.Debut(); c.Fin("GET", "api/x", 200, 1, "u2");
        c.Debut(); c.Fin("GET", "api/x", 200, 1, "u2");
        Assert.Equal(2, c.UtilisateursActifs());
        horloge.Maintenant = Depart.AddMinutes(20);
        Assert.Equal(1, c.UtilisateursActifs());
    }
}

public class ConsultationTests
{
    private sealed class Contexte(DbContextOptions<Contexte> o) : DbContext(o)
    {
        protected override void OnModelCreating(ModelBuilder modele) => modele.AddPerformance();
    }

    [Fact]
    public async Task Mesures_enregistrees_puis_lues_par_le_tableau()
    {
        var services = new ServiceCollection().AddLogging();
        var nom = Guid.NewGuid().ToString();
        services.AddDbContext<Contexte>(o => o.UseInMemoryDatabase(nom));
        services.AddPerformance<Contexte>(o => o.Utilisateur = _ => "u1");
        await using var fournisseur = services.BuildServiceProvider();
        var collecteur = fournisseur.GetRequiredService<CollecteurPerformance>();
        for (var i = 0; i < 18; i++) { collecteur.Debut(); collecteur.Fin("GET", "api/lent", 200, 2500, "u1"); }
        for (var i = 0; i < 2; i++) { collecteur.Debut(); collecteur.Fin("POST", "api/rapide", 500, 20, "u1"); }
        await fournisseur.GetRequiredService<EcriturePerformance<Contexte>>().EnregistrerAsync(tout: true);

        using var portee = fournisseur.CreateScope();
        var tableau = await portee.ServiceProvider.GetRequiredService<IConsultationPerformance>().TableauAsync("1h");

        Assert.Equal(20, tableau.Indicateurs.Requetes);
        Assert.Equal(10, tableau.Indicateurs.TauxErreur.Valeur);
        Assert.Equal("alerte", tableau.Indicateurs.TauxErreur.Etat);
        Assert.Equal((2500.0, "attention"), (tableau.Indicateurs.P95Ms.Valeur, tableau.Indicateurs.P95Ms.Etat));  // borné par le maximum vu
        Assert.Equal(1, tableau.Indicateurs.UtilisateursActifs);
        Assert.Equal("api/lent", Assert.Single(tableau.PlusLentes).Route);
        Assert.Equal("api/rapide", Assert.Single(tableau.EnErreur).Route);
        Assert.Equal(2, tableau.PlusDemandees.Count);
        Assert.Equal(20, tableau.Serie.Sum(p => p.Requetes));
        Assert.Null(tableau.Base.DonneesMo);
    }

    [Fact]
    public async Task Periode_inconnue_refusee()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<Contexte>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddPerformance<Contexte>();
        await using var fournisseur = services.BuildServiceProvider();
        using var portee = fournisseur.CreateScope();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            portee.ServiceProvider.GetRequiredService<IConsultationPerformance>().TableauAsync("2h"));
    }

    [Theory]
    [InlineData(0.5, "ok")]
    [InlineData(1.0, "attention")]
    [InlineData(5.0, "alerte")]
    [InlineData(null, "")]
    public void Etat_selon_les_seuils(double? valeur, string etat) => Assert.Equal(etat, ConsultationPerformance<DbContext>.Etat(valeur, 1, 5));
}
