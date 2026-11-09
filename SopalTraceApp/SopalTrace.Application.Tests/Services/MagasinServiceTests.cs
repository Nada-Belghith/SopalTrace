using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Moq;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Services;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;
using SopalTrace.Domain.Exceptions;
using Xunit;

namespace SopalTrace.Application.Tests.Services
{
    public class MagasinServiceTests
    {
        private const string NumeroOf = "OF001";
        private const string Magasinier = "33333";

        private readonly Mock<IMagasinRepository> _repository = new();
        private readonly Mock<ICurrentUserService> _currentUser = new();
        private readonly MagasinService _service;
        private readonly MfgheadOrdreFabrication _of;
        private readonly MagPreparationOf _preparation;

        public MagasinServiceTests()
        {
            _service = new MagasinService(_repository.Object, _currentUser.Object);
            _currentUser.Setup(c => c.MatriculeRequis).Returns(Magasinier);

            _of = new MfgheadOrdreFabrication
            {
                NumeroOf = NumeroOf, CodeArticle = "PF1", QuantitePrevue = 100,
                MfgmatBesoinOfs = new List<MfgmatBesoinOf>
                {
                    new() { NumeroOf = NumeroOf, CodeArticle = "CORPS-1", QuantiteRequise = 100 },
                    new() { NumeroOf = NumeroOf, CodeArticle = "JOINT-1", QuantiteRequise = 200 }
                }
            };
            _preparation = new MagPreparationOf { Id = Guid.NewGuid(), NumeroOf = NumeroOf, Statut = StatutsPreparationMagasin.EnCours, MatriculeMagasinier = Magasinier };
            _repository.Setup(r => r.GetOfAvecNomenclatureAsync(NumeroOf)).ReturnsAsync(_of);
            _repository.Setup(r => r.GetPreparationAsync(_preparation.Id)).ReturnsAsync(_preparation);
            _repository.Setup(r => r.GetDemandesEnAttenteAsync(It.IsAny<string?>())).ReturnsAsync(() => _demandes.Where(d => d.Statut == StatutsDemandeScan.EnAttente).ToList());
        }

        private readonly List<MagDemandeScan> _demandes = new();

        /// <summary>Ajoute à l'OF un composant acheté (son lot est contrôlé contre les réceptions Sage).</summary>
        private void AjouterComposantAchete(string code) =>
            _of.MfgmatBesoinOfs.Add(new() { NumeroOf = NumeroOf, CodeArticle = code, QuantiteRequise = 10,
                CodeArticleNavigation = new Article { CodeArticle = code, Designation = code, TypeArticle = "COMPOSANT", NatureArticleCode = "JOINT" } });

        private void Reception(string numero, string code, string statut) =>
            _repository.Setup(r => r.GetReceptionAsync(numero, code)).ReturnsAsync(new Reception { NumeroReception = numero, CodeArticle = code, StatutControle = statut });

        // ───────────── Contrôle des réceptions ─────────────

        [Fact]
        public async Task Scan_ComposantAchete_SansReception_Refuse()
        {
            AjouterComposantAchete("GOUP-1");
            var ex = await Assert.ThrowsAsync<RegleMetierException>(() => _service.ScannerComposantAsync(_preparation.Id, "GOUP-1;R999;QC1"));
            Assert.Contains("aucune réception", ex.Message);
            Assert.Empty(_preparation.MagPreparationOfLots);
        }

        [Fact]
        public async Task Scan_ReceptionRefusee_Refuse()
        {
            AjouterComposantAchete("GOUP-1");
            Reception("R1", "GOUP-1", StatutsReception.Refusee);
            var ex = await Assert.ThrowsAsync<RegleMetierException>(() => _service.ScannerComposantAsync(_preparation.Id, "GOUP-1;R1;QC1"));
            Assert.Contains("refusée", ex.Message);
        }

        [Theory]
        [InlineData("A")]
        [InlineData("AD")]
        public async Task Scan_ReceptionAcceptee_EnregistreLeStatut(string statut)
        {
            AjouterComposantAchete("GOUP-1");
            Reception("R1", "GOUP-1", statut);
            var resultat = await _service.ScannerComposantAsync(_preparation.Id, "GOUP-1;R1;QC1");
            Assert.Equal(statut, resultat.Lot.StatutReception);
        }

        [Fact]
        public async Task Scan_ReceptionNonControlee_DemandeConfirmation()
        {
            AjouterComposantAchete("GOUP-1");
            Reception("R1", "GOUP-1", StatutsReception.NonControlee);
            await Assert.ThrowsAsync<ReceptionNonControleeException>(() => _service.ScannerComposantAsync(_preparation.Id, "GOUP-1;R1;QC1"));
            Assert.Empty(_preparation.MagPreparationOfLots);

            var resultat = await _service.ScannerComposantAsync(_preparation.Id, "GOUP-1;R1;QC1", confirmerNonControle: true);
            Assert.Equal("Q", resultat.Lot.StatutReception);
        }

        [Fact]
        public async Task Scan_SemiFabrique_PasDeControleDeReception()
        {
            _of.MfgmatBesoinOfs.Add(new() { NumeroOf = NumeroOf, CodeArticle = "PISTON-1", QuantiteRequise = 10,
                CodeArticleNavigation = new Article { CodeArticle = "PISTON-1", TypeArticle = "COMPOSANT", NatureArticleCode = NaturesArticle.Piston } });
            var resultat = await _service.ScannerComposantAsync(_preparation.Id, "PISTON-1;25091034;QC1");
            Assert.Null(resultat.Lot.StatutReception);
        }

        // ───────────── Demandes de l'opérateur ─────────────

        [Fact]
        public async Task Scan_PreparationTerminee_ArticleDemande_AccepteEtDemandeServie()
        {
            _preparation.Statut = StatutsPreparationMagasin.Termine;
            var demande = new MagDemandeScan { Id = Guid.NewGuid(), NumeroOf = NumeroOf, CodeArticle = "JOINT-1", Statut = StatutsDemandeScan.EnAttente, MatriculeDemandeur = "55555" };
            _demandes.Add(demande);
            Assert.True((await _service.GetOfAsync(NumeroOf)).Composants.First(c => c.CodeArticle == "JOINT-1").DemandeParOperateur);

            await Assert.ThrowsAsync<EtatExecutionInvalideException>(() => _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1"));
            await _service.ScannerComposantAsync(_preparation.Id, "JOINT-1;L1;QC1");

            Assert.Equal(StatutsDemandeScan.Servie, demande.Statut);
            Assert.NotNull(demande.DateServie);
        }

        [Fact]
        public async Task Scan_PremierLotDuComposant_CompleteLeRegistre()
        {
            await _service.ScannerComposantAsync(_preparation.Id, "JOINT-1;L1;QC1");
            _repository.Verify(r => r.CompleterRegistreAsync(NumeroOf, "JOINT-1", "JOINT-1", "L1"), Times.Once);

            _repository.Setup(r => r.ComposantDejaScanneAsync(NumeroOf, "JOINT-1")).ReturnsAsync(true);
            await _service.ScannerComposantAsync(_preparation.Id, "JOINT-1;L2;QC1");
            _repository.Verify(r => r.CompleterRegistreAsync(NumeroOf, "JOINT-1", It.IsAny<string>(), "L2"), Times.Never);
        }

        // ───────────── Préparation ─────────────

        [Fact]
        public async Task Ouvrir_SansPreparation_CreeAvecLeMagasinierDuJeton()
        {
            MagPreparationOf? creee = null;
            _repository.Setup(r => r.AjouterPreparation(It.IsAny<MagPreparationOf>())).Callback<MagPreparationOf>(p => creee = p);

            var dto = await _service.OuvrirPreparationAsync(NumeroOf);

            Assert.Equal((Magasinier, StatutsPreparationMagasin.EnCours), (creee!.MatriculeMagasinier, creee.Statut));
            Assert.Equal(2, dto.Composants.Count);
        }

        [Fact]
        public async Task SemiFinisSaufPiston_PasServisParLeMagasin()
        {
            _of.MfgmatBesoinOfs.Add(new() { NumeroOf = NumeroOf, CodeArticle = "SF-CORPS", QuantiteRequise = 100,
                CodeArticleNavigation = new Article { CodeArticle = "SF-CORPS", TypeArticle = "SF", NatureArticleCode = "CORPS" } });
            _of.MfgmatBesoinOfs.Add(new() { NumeroOf = NumeroOf, CodeArticle = "SF-PISTON", QuantiteRequise = 100,
                CodeArticleNavigation = new Article { CodeArticle = "SF-PISTON", TypeArticle = "SF", NatureArticleCode = "PISTON" } });

            var dto = await _service.OuvrirPreparationAsync(NumeroOf);

            Assert.Equal(new[] { "CORPS-1", "JOINT-1", "SF-PISTON" }, dto.Composants.Select(c => c.CodeArticle).ToArray());
            await Assert.ThrowsAsync<RegleMetierException>(() => _service.ScannerComposantAsync(_preparation.Id, "SF-CORPS;L1;QC1"));

            foreach (var code in new[] { "CORPS-1", "JOINT-1", "SF-PISTON" })
                await _service.ScannerComposantAsync(_preparation.Id, $"cd:{code}/lot:L1/rpt:QC1");
            var termine = await _service.TerminerPreparationAsync(_preparation.Id, null);
            Assert.Null(termine.MotifIncomplet);
        }

        [Fact]
        public async Task Ouvrir_PreparationExistante_LaReprend()
        {
            _repository.Setup(r => r.GetPreparationActiveAsync(NumeroOf)).ReturnsAsync(_preparation);

            var dto = await _service.OuvrirPreparationAsync(NumeroOf);

            Assert.Equal(_preparation.Id, dto.Id);
            _repository.Verify(r => r.AjouterPreparation(It.IsAny<MagPreparationOf>()), Times.Never);
        }

        [Fact]
        public async Task Scan_ArticleDeLaNomenclature_EnregistreLotEtRapport_ComposantServi()
        {
            var resultat = await _service.ScannerComposantAsync(_preparation.Id, "cd:corps-1/lot:L1/rpt:QC1");

            var lot = Assert.Single(_preparation.MagPreparationOfLots);
            Assert.Equal(("CORPS-1", "L1", "QC1"), (lot.CodeArticle, lot.NumeroLotScanne, lot.QualityControlReport));
            Assert.Null(lot.Quantite);
            Assert.Equal("cd:corps-1/lot:L1/rpt:QC1", lot.ScannedContent);
            // Un lot scanné suffit : la quantité n'est pas suivie.
            Assert.Equal(1, resultat.Preparation.ComposantsServis);
            Assert.True(resultat.Preparation.Composants.First(c => c.CodeArticle == "CORPS-1").Servi);
        }

        [Fact]
        public async Task Scan_ArticleHorsNomenclature_Refuse()
        {
            await Assert.ThrowsAsync<RegleMetierException>(() => _service.ScannerComposantAsync(_preparation.Id, "VIS-9;L1;QC1"));
            Assert.Empty(_preparation.MagPreparationOfLots);
        }

        [Fact]
        public async Task Scan_MemeLotDeuxFois_409()
        {
            await _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1");

            await Assert.ThrowsAsync<ScanEnDoubleException>(() => _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;l1;QC1"));
            Assert.Single(_preparation.MagPreparationOfLots);
        }

        [Fact]
        public async Task Scan_PreparationTerminee_Refuse()
        {
            _preparation.Statut = StatutsPreparationMagasin.Termine;
            await Assert.ThrowsAsync<EtatExecutionInvalideException>(() => _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1"));
        }

        [Fact]
        public async Task Terminer_ComposantManquantSansCommentaire_Termine()
        {
            await _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1");

            // Le commentaire est facultatif : la préparation se termine sans lui.
            await _service.TerminerPreparationAsync(_preparation.Id, " ");
            Assert.Equal(StatutsPreparationMagasin.Termine, _preparation.Statut);
            Assert.Null(_preparation.IncompleteReason);
        }

        [Fact]
        public async Task Terminer_ComposantManquantAvecMotif_TermineEtGardeLeMotif()
        {
            await _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1");

            await _service.TerminerPreparationAsync(_preparation.Id, "Joints en rupture, livrés demain");

            Assert.Equal(StatutsPreparationMagasin.Termine, _preparation.Statut);
            Assert.Equal("Joints en rupture, livrés demain", _preparation.IncompleteReason);
        }

        [Fact]
        public async Task Terminer_Complet_SansMotif()
        {
            await _service.ScannerComposantAsync(_preparation.Id, "cd:CORPS-1/lot:L1/rpt:QC1");
            await _service.ScannerComposantAsync(_preparation.Id, "cd:JOINT-1/lot:L2/rpt:QC1");
            await _service.ScannerComposantAsync(_preparation.Id, "cd:JOINT-1/lot:L3/rpt:QC1");

            await _service.TerminerPreparationAsync(_preparation.Id, "inutile");

            Assert.Equal(StatutsPreparationMagasin.Termine, _preparation.Statut);
            Assert.Null(_preparation.IncompleteReason);
        }

        [Fact]
        public async Task RetirerLot_SupprimeLeScan()
        {
            var scan = await _service.ScannerComposantAsync(_preparation.Id, "CORPS-1;L1;QC1");

            var dto = await _service.RetirerLotAsync(_preparation.Id, scan.Lot.Id);

            Assert.Equal(0, dto.ComposantsServis);
            _repository.Verify(r => r.SupprimerLot(It.IsAny<MagPreparationOfLot>()), Times.Once);
        }

        // ───────────── Expédition ─────────────

        private MagExpeditionBl Expedition()
        {
            var expedition = new MagExpeditionBl { Id = Guid.NewGuid(), NumeroBl = "BL1", Statut = StatutsExpeditionMagasin.EnCours, MatriculeMagasinier = Magasinier };
            _repository.Setup(r => r.GetExpeditionAsync(expedition.Id)).ReturnsAsync(expedition);
            _repository.Setup(r => r.GetBlAsync("BL1")).ReturnsAsync(new Sdelivery { NumeroBl = "BL1", CodeClient = "C1", StatutBl = "OUVERT" });
            return expedition;
        }

        [Fact]
        public async Task ScanOf_ProductionNonTerminee_Refuse()
        {
            var expedition = Expedition();
            _repository.Setup(r => r.ProductionTermineeAsync(NumeroOf)).ReturnsAsync(false);

            await Assert.ThrowsAsync<RegleMetierException>(() => _service.ScannerOfAsync(expedition.Id, NumeroOf));
            _repository.Verify(r => r.AjouterOfExpedie(It.IsAny<MagExpeditionBlScanOf>()), Times.Never);
        }

        [Fact]
        public async Task ScanOf_DejaSurCeBl_409()
        {
            var expedition = Expedition();
            expedition.MagExpeditionBlScanOfs.Add(new MagExpeditionBlScanOf { Id = Guid.NewGuid(), NumeroOfscanne = NumeroOf });

            await Assert.ThrowsAsync<ScanEnDoubleException>(() => _service.ScannerOfAsync(expedition.Id, NumeroOf));
            _repository.Verify(r => r.AjouterOfExpedie(It.IsAny<MagExpeditionBlScanOf>()), Times.Never);
        }

        [Fact]
        public async Task ScanOf_Termine_Ajoute()
        {
            var expedition = Expedition();
            _repository.Setup(r => r.ProductionTermineeAsync(NumeroOf)).ReturnsAsync(true);

            await _service.ScannerOfAsync(expedition.Id, "of:" + NumeroOf);

            _repository.Verify(r => r.AjouterOfExpedie(It.Is<MagExpeditionBlScanOf>(s => s.NumeroOfscanne == NumeroOf && s.ExpeditionBlid == expedition.Id)), Times.Once);
        }

        [Fact]
        public async Task TerminerExpedition_SansOf_Refuse()
        {
            var expedition = Expedition();
            await Assert.ThrowsAsync<RegleMetierException>(() => _service.TerminerExpeditionAsync(expedition.Id));
        }
    }
}
