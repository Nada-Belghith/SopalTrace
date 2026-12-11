using Moq;
using Xunit;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SopalTrace.Application.Helpers;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Services;
using SopalTrace.Application.Settings;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Infrastructure.Services.Security;
using System;
using System.Threading.Tasks;

namespace SopalTrace.Application.Tests.Services
{
    public class AuthWindowsServiceTests
    {
        private const string Matricule = "55555";

        private readonly Mock<IUserRepository> _users = new();
        private readonly Mock<IJournalConnexionRepository> _journal = new();
        private readonly AuthWindowsSettings _settings = new() { Active = true, Domaines = new[] { "SOPAL", "SOPAL.LOCAL" } };
        private readonly AuthWindowsService _service;

        public AuthWindowsServiceTests()
        {
            _service = new AuthWindowsService(_users.Object, _journal.Object, new MemoireAccesWindows(new MemoryCache(new MemoryCacheOptions())), _settings,
                new Mock<ILogger<AuthWindowsService>>().Object);
        }

        private UtilisateursApp Compte(string statut = AccountStates.Active)
        {
            var user = new UtilisateursApp
            {
                Employe = new Employe { Matricule = Matricule, Nom = "Opérateur", Email = "op@sopal.tn", CompteWindows = @"SOPAL\jdupont", Actif = true },
                Id = Guid.NewGuid(), MotDePasseHash = "hash",
                Role = Helpers.RolesTest.De(RolesApp.Operateur), AccountStatus = statut, SecurityStamp = Guid.NewGuid()
            };
            _users.Setup(r => r.GetUserByCompteWindowsAsync(@"SOPAL\jdupont")).ReturnsAsync(user);
            _users.Setup(r => r.GetByIdAsync(user.Id)).ReturnsAsync(user);
            return user;
        }

        [Theory]
        [InlineData(@"SOPAL\JDupont")]          // IIS
        [InlineData("jdupont@SOPAL.LOCAL")]     // Kestrel sous Linux (principal Kerberos)
        public async Task Kerberos_CompteAssocie_DonneLeProfil_SansOuvrirDeSession(string nom)
        {
            var user = Compte();

            var resultat = await _service.VerifierAsync(nom, "Kerberos");

            Assert.Equal(StatutConnexionWindows.Reussie, resultat.Statut);
            Assert.Equal(new ProfilWindows(user.Id, Matricule, "Opérateur", RolesApp.Operateur, @"SOPAL\jdupont"), resultat.Profil);
            Assert.NotNull(user.DateDerniereConnexion);
            _users.Verify(r => r.AddRefreshTokenAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
            _journal.Verify(j => j.LogActionAsync(Matricule, "CONNEXION_WINDOWS", It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task Ntlm_EstRefuse_SansChercherLeCompte()
        {
            Compte();

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "NTLM");

            Assert.Equal(StatutConnexionWindows.ProtocoleRefuse, resultat.Statut);
            _users.Verify(r => r.GetUserByCompteWindowsAsync(It.IsAny<string>()), Times.Never);
            _users.Verify(r => r.AddRefreshTokenAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
        }

        [Fact]
        public async Task Ntlm_AccepteSeulementSiAutoriseExplicitement()
        {
            _settings.AutoriserNtlm = true;
            Compte();

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "NTLM");

            Assert.Equal(StatutConnexionWindows.Reussie, resultat.Statut);
        }

        [Theory]
        [InlineData(@"AUTRE\jdupont")]
        [InlineData("jdupont")]                 // domaine inconnu : refusé
        [InlineData("")]
        public async Task DomaineNonAutorise_EstRefuse(string nom)
        {
            Compte();

            var resultat = await _service.VerifierAsync(nom, "Kerberos");

            Assert.Equal(StatutConnexionWindows.DomaineNonAutorise, resultat.Statut);
            Assert.Null(resultat.Profil);
        }

        [Fact]
        public async Task CompteNonAssocie_EstRefuse()
        {
            var resultat = await _service.VerifierAsync(@"SOPAL\inconnu", "Kerberos");

            Assert.Equal(StatutConnexionWindows.CompteNonAssocie, resultat.Statut);
            Assert.Equal(@"SOPAL\inconnu", resultat.CompteWindows);
        }

        [Fact]
        public async Task RequetesSuivantes_ProfilEnMemoire_UneSeuleLectureEtUneSeuleLigneDeJournal()
        {
            Compte();

            for (var i = 0; i < 5; i++) await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");
            // Le protocole reste contrôlé même quand le profil est en mémoire.
            var ntlm = await _service.VerifierAsync(@"SOPAL\jdupont", "NTLM");

            Assert.Equal(StatutConnexionWindows.ProtocoleRefuse, ntlm.Statut);
            _users.Verify(r => r.GetUserByCompteWindowsAsync(It.IsAny<string>()), Times.Once);
            _journal.Verify(j => j.LogActionAsync(Matricule, "CONNEXION_WINDOWS", It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task Refus_JournaliseUneFois_MaisJamaisGardeEnMemoire()
        {
            await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");
            await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");
            _journal.Verify(j => j.LogActionAsync("jdupont", "CONNEXION_WINDOWS_ECHEC", It.IsAny<string>()), Times.Once);

            Compte();   // l'administrateur vient de donner l'accès : il s'ouvre aussitôt
            Assert.Equal(StatutConnexionWindows.Reussie, (await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos")).Statut);
        }

        [Theory]
        [InlineData(AccountStates.Disabled)]
        [InlineData(AccountStates.PendingApproval)]
        [InlineData(AccountStates.Rejected)]
        public async Task CompteNonActif_EstRefuse(string statut)
        {
            Compte(statut);

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");

            Assert.Equal(StatutConnexionWindows.CompteDesactive, resultat.Statut);
        }

        [Fact]
        public async Task EmployeInactifDansErp_EstRefuse()
        {
            Compte().Employe.Actif = false;

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");

            Assert.Equal(StatutConnexionWindows.CompteDesactive, resultat.Statut);
        }

        [Fact]
        public async Task CompteInvite_DevenuCompteWindows_EstActive_LienSansObjet()
        {
            var user = Compte(AccountStates.Invited);
            user.MotDePasseHash = null;
            user.ActivationTokenHash = "empreinte";

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");

            Assert.Equal(StatutConnexionWindows.Reussie, resultat.Statut);
            Assert.Equal(AccountStates.Active, user.AccountStatus);
            Assert.Null(user.ActivationTokenHash);
        }

        [Fact]
        public async Task VerrouillageApresEchecsDeMotDePasse_NEmpechePasKerberos()
        {
            var user = Compte();
            user.LockoutEndsAt = DateTime.Now.AddMinutes(10);

            var resultat = await _service.VerifierAsync(@"SOPAL\jdupont", "Kerberos");

            Assert.Equal(StatutConnexionWindows.Reussie, resultat.Statut);
        }
    }

    public class MemoireAccesWindowsTests
    {
        [Fact]
        public void RequetesSimultanees_UneSeuleNouvelleSession_EtUnSeulRefusJournalise()
        {
            for (var essai = 0; essai < 200; essai++)
            {
                var memoire = new MemoireAccesWindows(new MemoryCache(new MemoryCacheOptions()));
                int sessions = 0, refus = 0;
                Parallel.For(0, 16, _ =>
                {
                    if (memoire.EstNouvelleSession(@"SOPAL\x")) System.Threading.Interlocked.Increment(ref sessions);
                    if (memoire.DoitJournaliserRefus("motif")) System.Threading.Interlocked.Increment(ref refus);
                });
                Assert.Equal((1, 1), (sessions, refus));
            }
        }
    }

    public class IdentiteWindowsTests
    {
        [Theory]
        [InlineData(@"SOPAL\JDupont", "SOPAL", "jdupont")]
        [InlineData("JDupont@sopal.local", "sopal.local", "jdupont")]
        [InlineData(" jdupont ", null, "jdupont")]
        public void Analyser_NormaliseLeCompte(string nom, string? domaine, string compte)
        {
            var identite = IdentiteWindows.Analyser(nom);

            Assert.NotNull(identite);
            Assert.Equal(domaine, identite!.Domaine);
            Assert.Equal(compte, identite.Compte);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(@"SOPAL\")]
        [InlineData("jean dupont")]
        [InlineData(@"SOPAL\a\b")]
        public void Analyser_RefuseUnNomMalForme(string? nom) => Assert.Null(IdentiteWindows.Analyser(nom));
    }
}
