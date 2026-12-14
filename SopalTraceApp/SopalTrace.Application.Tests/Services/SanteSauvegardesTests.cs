using SopalTrace.Infrastructure.Services;
using Xunit;

namespace SopalTrace.Application.Tests.Services;

/// <summary>Règle de /api/health pour les sauvegardes (âges en minutes, null = jamais).</summary>
public class SanteSauvegardesTests
{
    [Fact]
    public void Sauvegardes_a_jour()
    {
        var (sain, message) = SanteSauvegardes.Evaluer("FULL", ageComplete: 5 * 60, ageJournal: 10, ageTest: 3 * 1440);
        Assert.True(sain);
        Assert.Contains("à jour", message);
    }

    [Theory]
    [InlineData(null, "aucune sauvegarde complète")]
    [InlineData(SanteSauvegardes.MinutesMaxComplete + 1, "dernière sauvegarde complète il y a 26 h")]
    public void Complete_absente_ou_trop_ancienne(int? ageComplete, string attendu)
    {
        var (sain, message) = SanteSauvegardes.Evaluer("FULL", ageComplete, 10, 60);
        Assert.False(sain);
        Assert.Contains(attendu, message);
    }

    [Fact]
    public void Complete_juste_a_la_limite_reste_saine() =>
        Assert.True(SanteSauvegardes.Evaluer("FULL", SanteSauvegardes.MinutesMaxComplete, 10, 60).Sain);

    [Theory]
    [InlineData(null, "aucune sauvegarde du journal")]
    [InlineData(61, "journal il y a 61 min")]
    public void Journal_en_retard_en_mode_FULL(int? ageJournal, string attendu)
    {
        var (sain, message) = SanteSauvegardes.Evaluer("FULL", 60, ageJournal, 60);
        Assert.False(sain);
        Assert.Contains(attendu, message);
    }

    [Fact]
    public void Mode_SIMPLE_signale_meme_avec_une_complete_recente()
    {
        var (sain, message) = SanteSauvegardes.Evaluer("SIMPLE", 60, null, 60);
        Assert.False(sain);
        Assert.Contains("mode SIMPLE", message);
        Assert.DoesNotContain("journal il y a", message);
    }

    [Theory]
    [InlineData(null, "aucun test de restauration")]
    [InlineData(9 * 1440, "dernier test de restauration il y a 9 jours")]
    public void Test_de_restauration_absent_ou_trop_ancien(int? ageTest, string attendu)
    {
        var (sain, message) = SanteSauvegardes.Evaluer("FULL", 60, 10, ageTest);
        Assert.False(sain);
        Assert.Contains(attendu, message);
    }

    [Fact]
    public void Plusieurs_retards_dans_un_seul_message()
    {
        var (_, message) = SanteSauvegardes.Evaluer("FULL", null, null, null);
        Assert.Equal("Sauvegardes : aucune sauvegarde complète ; aucune sauvegarde du journal ; aucun test de restauration.", message);
    }
}
