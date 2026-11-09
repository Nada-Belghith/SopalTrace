using SopalTrace.Domain.Constants;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SopalTrace.Application.DTOs.Tracabilite;
using SopalTrace.Application.Helpers;
using SopalTrace.Application.Interfaces;
using SopalTrace.Application.Interfaces.Execution;
using SopalTrace.Application.Settings;
using SopalTrace.Domain.Entities;
using SopalTrace.Domain.Exceptions;

namespace SopalTrace.Application.Services
{
    /// <summary>
    /// Registre de traçabilité de l'OF : une ligne par changement de lots (corps, volant, lots des composants
    /// scannés par le magasinier), avec l'équipe, le poste et l'opérateur. Seule l'équipe en production saisit ;
    /// chaque équipe confirme ses lots avant sa fin de poste (le registre reste ouvert jusqu'à la clôture de
    /// l'OF). Une ligne erronée est annulée avec son motif, jamais supprimée.
    /// </summary>
    public class TracabiliteService : ITracabiliteService
    {
        private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Verrous = new();
        private readonly ITracabiliteRepository _tracabiliteRepository;
        private readonly IDemarragePosteRepository _demarrages;
        private readonly IMagasinRepository _magasin;
        private readonly IUserRepository _utilisateurs;
        private readonly IEmailService _email;
        private readonly AuthSettings _auth;
        private readonly ILogger<TracabiliteService> _logger;

        public TracabiliteService(ITracabiliteRepository tracabiliteRepository, IDemarragePosteRepository demarrages,
            IMagasinRepository magasin, IUserRepository utilisateurs, IEmailService email, AuthSettings auth, ILogger<TracabiliteService> logger)
        {
            _tracabiliteRepository = tracabiliteRepository;
            _demarrages = demarrages;
            _magasin = magasin;
            _utilisateurs = utilisateurs;
            _email = email;
            _auth = auth;
            _logger = logger;
        }

        public async Task<RegistreTracabiliteDto> GetRegistreTracabiliteAsync(Guid execControleOfId, string? posteCode = null)
        {
            var execOf = await ExecOfAsync(execControleOfId);
            // Chaque poste de l'OF a son registre : lignes, versions et confirmations du poste.
            var historique = await _tracabiliteRepository.GetHistoriqueAsync(execControleOfId, posteCode);
            var session = await _demarrages.GetSessionAsync(execControleOfId, posteCode);
            var confirmations = (await _tracabiliteRepository.GetConfirmationsAsync(execControleOfId))
                .Where(c => posteCode == null || c.PosteCode == posteCode).ToList();
            var motif = MotifLectureSeule(execOf, session, posteCode);
            var disponibles = await LotsDisponiblesAsync(execOf.NumeroOf);

            return new RegistreTracabiliteDto
            {
                EstTermine = execOf.Statut == StatutsExecution.Cloture,
                ComposantsDisponibles = disponibles.Values.ToList(),
                ArticlesNonScannes = await ArticlesNonScannesAsync(execOf.NumeroOf, disponibles),
                LignesHistorique = historique.Select(l =>
                {
                    var dto = VersDto(l);
                    dto.Validee = confirmations.Any(c => c.SessionId == l.SessionId && c.PosteCode == l.PosteCode);
                    return dto;
                }).ToList(),
                EquipeSaisie = session?.Equipe,
                PeutSaisir = motif == null,
                MotifLectureSeule = motif,
                EquipeAConfirme = session != null && confirmations.Any(c => c.SessionId == session.Id && (posteCode == null || c.PosteCode == posteCode)),
                Confirmations = confirmations.Select(c => new ConfirmationTracabiliteDto
                {
                    Equipe = c.Equipe, PosteCode = c.PosteCode, Date = c.DateTermine, MatriculeOperateur = c.MatriculeOperateur
                }).ToList()
            };
        }

        /// <summary>
        /// Nouvelle ligne de l'équipe en production : corps et volant obligatoires et reconnus, un lot scanné pour
        /// chaque composant préparé par le magasinier. La version augmente quand un lot change.
        /// </summary>
        public async Task<RegistreTracabiliteRowDto> AddLigneTracabiliteAsync(AddRegistreTracabiliteDto dto, string matriculeOperateur)
        {
            return await SousVerrouAsync(dto.ExecControleOfId, async () =>
            {
                var execOf = await ExecOfAsync(dto.ExecControleOfId);
                var session = await SessionSaisieAsync(execOf, dto.PosteCode);
                await VerifierPosteAsync(execOf, session, dto.PosteCode);
                // Registre validé par l'équipe sur ce poste : il est figé pour elle, plus de nouvelle ligne.
                if ((await _tracabiliteRepository.GetConfirmationsAsync(execOf.Id)).Any(c => c.SessionId == session.Id && c.PosteCode == dto.PosteCode))
                    throw new EtatExecutionInvalideException($"Le registre du poste {dto.PosteCode} est déjà validé par l'équipe {session.Equipe} : aucune ligne ne peut plus être ajoutée.");

                var corps = dto.Corps?.Trim();
                var volant = dto.Volant?.Trim();
                if (string.IsNullOrEmpty(corps) || string.IsNullOrEmpty(volant))
                    throw new RegleMetierException("Le lot du corps et le lot du volant sont obligatoires.");
                var article = execOf.NumeroOfNavigation.CodeArticle;
                await VerifierLotAsync(corps, NaturesArticle.Corps, "corps", article);
                await VerifierLotAsync(volant, NaturesArticle.Volant, "volant", article);

                var composants = ComposantsValides(dto.Composants, await LotsDisponiblesAsync(execOf.NumeroOf));

                // Version propre au registre du poste : elle augmente quand un lot change sur ce poste.
                var historique = await _tracabiliteRepository.GetHistoriqueAsync(execOf.Id, dto.PosteCode);
                var derniere = historique.Where(l => l.CancelledAt == null).MaxBy(l => l.DateHeure);
                var version = derniere == null ? 1 : derniere.Version + (MemesLots(derniere, corps, volant, composants) ? 0 : 1);

                var ligne = new ExecRegistreTracabilite
                {
                    Id = Guid.NewGuid(),
                    ExecControleOfId = execOf.Id,
                    DateHeure = DateTime.Now,
                    Version = version,
                    Corps = corps,
                    Volant = volant,
                    SessionId = session.Id,
                    Equipe = session.Equipe,
                    PosteCode = dto.PosteCode,
                    MatriculeOperateur = matriculeOperateur,
                    ExecRegistreTracabiliteComposants = composants.Select(c => new ExecRegistreTracabiliteComposant
                    {
                        Id = Guid.NewGuid(),
                        CodeArticle = c.CodeArticle,
                        DesignationComposant = c.Designation,
                        LotSelectionne = c.Lot
                    }).ToList()
                };
                _tracabiliteRepository.AddLigne(ligne);
                await _tracabiliteRepository.SaveChangesAsync();
                return VersDto(ligne);
            });
        }

        /// <summary>
        /// L'équipe qui tient le poste confirme ses lots sur ce poste : sans ligne de sa part pour le poste, la
        /// dernière ligne valide est reprise à son nom (mêmes lots). Sa tâche « registre de traçabilité » du poste est
        /// faite ; le registre reste ouvert.
        /// </summary>
        public async Task ConfirmerEquipeAsync(Guid execControleOfId, string posteCode, string matriculeOperateur, bool forcer = false)
        {
            await SousVerrouAsync(execControleOfId, async () =>
            {
                var execOf = await ExecOfAsync(execControleOfId);
                var session = await SessionSaisieAsync(execOf, posteCode);
                await VerifierPosteAsync(execOf, session, posteCode);
                if ((await _tracabiliteRepository.GetConfirmationsAsync(execOf.Id)).Any(c => c.SessionId == session.Id && c.PosteCode == posteCode)) return true;

                // Articles demandés au magasin pas encore scannés : l'opérateur attend, ou valide quand même.
                var enAttente = await _magasin.GetDemandesEnAttenteAsync(execOf.NumeroOf);
                if (enAttente.Count > 0 && !forcer)
                    throw new RegleMetierException(
                        $"Articles demandés au magasin pas encore scannés : {string.Join(", ", enAttente.Select(d => d.CodeArticle))}. Attendez le scan ou validez quand même.");

                var actives = (await _tracabiliteRepository.GetHistoriqueAsync(execOf.Id, posteCode)).Where(l => l.CancelledAt == null).ToList();
                var derniere = actives.MaxBy(l => l.DateHeure)
                    ?? throw new RegleMetierException($"Ajoutez d'abord la ligne des lots utilisés sur le poste {posteCode} (corps, volant, composants).");
                var maintenant = DateTime.Now;
                if (!actives.Any(l => l.SessionId == session.Id))
                {
                    _tracabiliteRepository.AddLigne(new ExecRegistreTracabilite
                    {
                        Id = Guid.NewGuid(),
                        ExecControleOfId = execOf.Id,
                        DateHeure = maintenant,
                        Version = derniere.Version,
                        Corps = derniere.Corps,
                        Volant = derniere.Volant,
                        SessionId = session.Id,
                        Equipe = session.Equipe,
                        PosteCode = posteCode,
                        MatriculeOperateur = matriculeOperateur,
                        ExecRegistreTracabiliteComposants = derniere.ExecRegistreTracabiliteComposants.Select(c => new ExecRegistreTracabiliteComposant
                        {
                            Id = Guid.NewGuid(), CodeArticle = c.CodeArticle, DesignationComposant = c.DesignationComposant, LotSelectionne = c.LotSelectionne
                        }).ToList()
                    });
                }

                _tracabiliteRepository.AddStatut(new ExecControleDocumentStatut
                {
                    Id = Guid.NewGuid(),
                    ExecControleOfId = execOf.Id,
                    PosteCode = posteCode,
                    TypeDocument = TypesDocumentExecution.RegistreTracabilite,
                    // Formulaire du registre (code, version, modèle dédié), fixé à la création de la fiche.
                    FormId = await _tracabiliteRepository.GetFormulaireRegistreAsync(),
                    SessionId = session.Id,
                    Equipe = session.Equipe,
                    EstTermine = true,
                    DateExecution = maintenant,
                    DateTermine = maintenant,
                    MatriculeOperateur = matriculeOperateur
                });
                await _tracabiliteRepository.SaveChangesAsync();
                return true;
            });
        }

        public async Task AnnulerLigneAsync(Guid ligneId, string raison, string matriculeOperateur)
        {
            var ligne = await _tracabiliteRepository.GetLigneAsync(ligneId)
                ?? throw new RessourceIntrouvableException("Ligne du registre introuvable.");
            await SousVerrouAsync(ligne.ExecControleOfId, async () =>
            {
                var execOf = await ExecOfAsync(ligne.ExecControleOfId);
                var session = await SessionSaisieAsync(execOf, ligne.PosteCode);
                if (ligne.CancelledAt != null) throw new RegleMetierException("Cette ligne est déjà annulée.");
                // Registre validé (celui de la ligne, ou celui de l'équipe en cours sur le poste) : figé, plus d'annulation.
                var confirmations = await _tracabiliteRepository.GetConfirmationsAsync(execOf.Id);
                if (confirmations.Any(c => c.PosteCode == ligne.PosteCode && (c.SessionId == ligne.SessionId || c.SessionId == session.Id)))
                    throw new EtatExecutionInvalideException($"Le registre du poste {ligne.PosteCode} est validé : ses lignes ne peuvent plus être annulées.");
                if (string.IsNullOrWhiteSpace(raison) || raison.Trim().Length < 3)
                    throw new RegleMetierException("Le motif de l'annulation est obligatoire.");

                ligne.CancelledAt = DateTime.Now;
                ligne.CancelledBy = matriculeOperateur;
                ligne.CancellationReason = raison.Trim();
                await _tracabiliteRepository.SaveChangesAsync();
                return true;
            });
        }

        /// <summary>
        /// L'opérateur demande au magasin de scanner des composants de la nomenclature encore absents : une demande par
        /// article (une demande déjà en attente n'est pas dupliquée), e-mail aux magasiniers avec le lien vers l'OF.
        /// Rien n'est bloqué : le registre reste utilisable en attendant.
        /// </summary>
        public async Task<List<ArticleNonScanneDto>> DemanderScanAsync(Guid execControleOfId, DemandeScanRequestDto dto, string matriculeOperateur)
        {
            var execOf = await ExecOfAsync(execControleOfId);
            if (execOf.Statut == StatutsExecution.Cloture)
                throw new EtatExecutionInvalideException("OF clôturé : plus de demande au magasin.");
            if (!execOf.ExecControleOfPostes.Any(p => p.PosteCode == dto.PosteCode))
                throw new RegleMetierException($"Le poste {dto.PosteCode} n'est pas affecté à cet OF.");
            // Registre validé par l'équipe en cours sur ce poste : figé, plus de demande au magasin.
            var session = await _demarrages.GetSessionAsync(execOf.Id, dto.PosteCode);
            if (session != null && (await _tracabiliteRepository.GetConfirmationsAsync(execOf.Id)).Any(c => c.SessionId == session.Id && c.PosteCode == dto.PosteCode))
                throw new EtatExecutionInvalideException($"Le registre du poste {dto.PosteCode} est validé par l'équipe {session.Equipe} : plus de demande au magasin.");

            var nonScannes = await ArticlesNonScannesAsync(execOf.NumeroOf, await LotsDisponiblesAsync(execOf.NumeroOf));
            var codes = dto.CodesArticles.Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (codes.Count == 0) throw new RegleMetierException("Choisissez au moins un article à demander au magasin.");

            var nouveaux = new List<ArticleNonScanneDto>();
            foreach (var code in codes)
            {
                var article = nonScannes.FirstOrDefault(a => string.Equals(a.CodeArticle, code, StringComparison.OrdinalIgnoreCase))
                    ?? throw new RegleMetierException($"L'article {code} n'est pas un composant à scanner pour cet OF (hors nomenclature ou déjà scanné).");
                if (article.Demande) continue;
                _magasin.AjouterDemande(new MagDemandeScan
                {
                    Id = Guid.NewGuid(),
                    NumeroOf = execOf.NumeroOf,
                    CodeArticle = article.CodeArticle,
                    PosteCode = dto.PosteCode,
                    MatriculeDemandeur = matriculeOperateur,
                    DateDemande = DateTime.Now,
                    Statut = StatutsDemandeScan.EnAttente
                });
                nouveaux.Add(article);
            }
            await _magasin.SaveChangesAsync();

            if (nouveaux.Count > 0)
                await NotifierMagasiniersAsync(execOf.NumeroOf, nouveaux, matriculeOperateur, dto.PosteCode);
            return await ArticlesNonScannesAsync(execOf.NumeroOf, await LotsDisponiblesAsync(execOf.NumeroOf));
        }

        /// <summary>L'e-mail n'est qu'un rappel (la demande est dans l'application) : un envoi en échec ne bloque rien.</summary>
        private async Task NotifierMagasiniersAsync(string numeroOf, List<ArticleNonScanneDto> articles, string matricule, string posteCode)
        {
            var lien = $"{_auth.FrontendBaseUrl.TrimEnd('/')}/magasinier/scan-of?of={Uri.EscapeDataString(numeroOf)}";
            var libelles = articles.Select(a => $"{a.CodeArticle} — {a.Designation}").ToList();
            foreach (var email in await _utilisateurs.GetEmailsByRoleAsync(RolesApp.Magasinier))
            {
                try { await _email.SendDemandeScanEmailAsync(email, numeroOf, libelles, matricule, posteCode, lien); }
                catch (Exception ex) { _logger.LogWarning(ex, "Demande de scan de l'OF {NumeroOf} : e-mail non envoyé à {Email}.", numeroOf, email); }
            }
        }

        public async Task<bool> ValidateLotAsync(Guid execControleOfId, string typeArticle, string numeroLot)
        {
            if (string.IsNullOrWhiteSpace(numeroLot)) return false;
            var execOf = await ExecOfAsync(execControleOfId);
            return await _tracabiliteRepository.IsLotValideAsync(numeroLot.Trim(), typeArticle, execOf.NumeroOfNavigation.CodeArticle);
        }

        public async Task<List<string>> SearchLotsAsync(Guid execControleOfId, string typeArticle, string query)
        {
            var execOf = await ExecOfAsync(execControleOfId);
            return await _tracabiliteRepository.SearchLotsAsync(typeArticle, execOf.NumeroOfNavigation.CodeArticle, query);
        }

        // ── Règles ──────────────────────────────────────────────

        private sealed record ComposantSaisi(string CodeArticle, string Designation, string Lot);

        /// <summary>
        /// Corps ou volant : OF d'usinage d'un article de cette nature présent dans la nomenclature du produit fini
        /// (jamais un article hors nomenclature, même si elle est incomplète).
        /// </summary>
        private async Task VerifierLotAsync(string lot, string nature, string libelle, string article)
        {
            if (await _tracabiliteRepository.IsLotValideAsync(lot, nature, article)) return;
            if (!await _tracabiliteRepository.NomenclatureContientAsync(nature, article))
                throw new RegleMetierException(
                    $"La nomenclature de l'article {article} ne contient aucun {libelle} : aucun lot de {libelle} ne peut être accepté. Signalez-le au responsable (nomenclature ERP).");
            throw new RegleMetierException(
                $"Le lot de {libelle} « {lot} » n'est pas reconnu pour l'article {article} : il doit être un OF d'usinage d'un {libelle} de sa nomenclature.");
        }

        private async Task<ExecControleOf> ExecOfAsync(Guid execControleOfId) =>
            await _tracabiliteRepository.GetExecOfAsync(execControleOfId)
            ?? throw new RessourceIntrouvableException("Exécution OF introuvable.");

        private static string? MotifLectureSeule(ExecControleOf execOf, ExecControleOfSession? session, string? posteCode) =>
            execOf.Statut == StatutsExecution.Cloture ? "OF clôturé : le registre est en lecture seule."
            : session == null ? (posteCode == null
                ? "Ouvrez le registre depuis le poste de votre équipe pour saisir."
                : $"Aucune équipe ne tient le poste {posteCode} : démarrez-le pour saisir.")
            : session.Statut != StatutsSession.EnCours ? $"L'équipe {session.Equipe} est en pause : reprenez la production pour saisir."
            : null;

        /// <summary>Équipe en production qui tient le poste (seule à pouvoir saisir pour ce poste).</summary>
        private async Task<ExecControleOfSession> SessionSaisieAsync(ExecControleOf execOf, string? posteCode)
        {
            var session = string.IsNullOrEmpty(posteCode) ? null : await _demarrages.GetSessionAsync(execOf.Id, posteCode);
            var motif = MotifLectureSeule(execOf, session, posteCode);
            if (motif != null) throw new EtatExecutionInvalideException(motif);
            return session!;
        }

        /// <summary>Poste de l'OF démarré par l'équipe en production (elle n'enregistre des lots que pour ses postes).</summary>
        private async Task VerifierPosteAsync(ExecControleOf execOf, ExecControleOfSession session, string posteCode)
        {
            if (!execOf.ExecControleOfPostes.Any(p => p.PosteCode == posteCode))
                throw new RegleMetierException($"Le poste {posteCode} n'est pas affecté à cet OF.");
            if (!await _demarrages.EstEnCoursAsync(session.Id, posteCode))
                throw new EtatExecutionInvalideException(ExecPlanAssemblageService.MessagePosteNonDemarre(posteCode, session.Equipe));
        }

        /// <summary>Composants servis par le magasin sans aucun lot scanné, avec leur demande éventuelle.</summary>
        private async Task<List<ArticleNonScanneDto>> ArticlesNonScannesAsync(string numeroOf, Dictionary<string, ComposantDisponibleDto> disponibles)
        {
            var demandes = await _magasin.GetDemandesEnAttenteAsync(numeroOf);
            return (await _tracabiliteRepository.GetBesoinsAsync(numeroOf))
                .Where(b => SuiviLots.ServiParMagasin(b.CodeArticleNavigation) && !disponibles.ContainsKey(b.CodeArticle))
                .OrderBy(b => b.CodeArticle)
                .Select(b =>
                {
                    var demande = demandes.FirstOrDefault(d => d.CodeArticle == b.CodeArticle);
                    return new ArticleNonScanneDto
                    {
                        CodeArticle = b.CodeArticle,
                        Designation = b.CodeArticleNavigation?.Designation ?? b.CodeArticle,
                        Demande = demande != null,
                        DateDemande = demande?.DateDemande
                    };
                })
                .ToList();
        }

        /// <summary>Lots scannés par le magasinier pour l'OF, par article de composant.</summary>
        private async Task<Dictionary<string, ComposantDisponibleDto>> LotsDisponiblesAsync(string numeroOf)
        {
            var lots = new Dictionary<string, ComposantDisponibleDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var lot in (await _tracabiliteRepository.GetPreparationsMagasinAsync(numeroOf)).SelectMany(p => p.MagPreparationOfLots))
            {
                if (!lots.TryGetValue(lot.CodeArticle, out var composant))
                    lots[lot.CodeArticle] = composant = new ComposantDisponibleDto
                    {
                        CodeArticle = lot.CodeArticle,
                        DesignationComposant = lot.CodeArticleNavigation?.Designation ?? lot.CodeArticle
                    };
                if (!string.IsNullOrEmpty(lot.NumeroLotScanne) && !composant.LotsDisponibles.Contains(lot.NumeroLotScanne))
                    composant.LotsDisponibles.Add(lot.NumeroLotScanne);
            }
            return lots;
        }

        /// <summary>Un lot scanné pour chaque composant préparé, repéré par son code article ; rien d'autre.</summary>
        private static List<ComposantSaisi> ComposantsValides(List<ComposantSelectionneDto> saisis, Dictionary<string, ComposantDisponibleDto> disponibles)
        {
            var parArticle = new Dictionary<string, ComposantSelectionneDto>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in saisis)
            {
                if (string.IsNullOrWhiteSpace(c.CodeArticle))
                    throw new RegleMetierException($"Composant « {c.DesignationComposant} » sans code article.");
                if (!disponibles.ContainsKey(c.CodeArticle))
                    throw new RegleMetierException($"Le composant {c.CodeArticle} n'a pas été préparé par le magasin pour cet OF.");
                if (!parArticle.TryAdd(c.CodeArticle, c))
                    throw new RegleMetierException($"Le composant {c.CodeArticle} est saisi deux fois.");
            }

            return disponibles.Values.Where(d => d.LotsDisponibles.Count > 0).Select(d =>
            {
                var lot = parArticle.GetValueOrDefault(d.CodeArticle)?.LotSelectionne?.Trim();
                if (string.IsNullOrEmpty(lot))
                    throw new RegleMetierException($"Choisissez le lot utilisé pour le composant {d.DesignationComposant}.");
                if (!d.LotsDisponibles.Contains(lot))
                    throw new RegleMetierException($"Le lot « {lot} » n'a pas été scanné par le magasin pour le composant {d.DesignationComposant}.");
                return new ComposantSaisi(d.CodeArticle, d.DesignationComposant, lot);
            }).ToList();
        }

        private static bool MemesLots(ExecRegistreTracabilite ligne, string corps, string volant, List<ComposantSaisi> composants)
        {
            if (ligne.Corps != corps || ligne.Volant != volant) return false;
            var precedents = ligne.ExecRegistreTracabiliteComposants
                .Where(c => c.CodeArticle != null)
                .GroupBy(c => c.CodeArticle!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().LotSelectionne, StringComparer.OrdinalIgnoreCase);
            return precedents.Count == composants.Count &&
                   composants.All(c => precedents.TryGetValue(c.CodeArticle, out var lot) && lot == c.Lot);
        }

        private static RegistreTracabiliteRowDto VersDto(ExecRegistreTracabilite l) => new()
        {
            Id = l.Id,
            DateHeure = l.DateHeure,
            Version = l.Version,
            Corps = l.Corps,
            Volant = l.Volant,
            Equipe = l.Equipe,
            PosteCode = l.PosteCode,
            MatriculeOperateur = l.MatriculeOperateur,
            Annulee = l.CancelledAt != null,
            AnnuleeLe = l.CancelledAt,
            AnnuleePar = l.CancelledBy,
            MotifAnnulation = l.CancellationReason,
            Composants = l.ExecRegistreTracabiliteComposants.Select(c => new ComposantSelectionneDto
            {
                CodeArticle = c.CodeArticle,
                DesignationComposant = c.DesignationComposant,
                LotSelectionne = c.LotSelectionne
            }).ToList()
        };

        private static async Task<T> SousVerrouAsync<T>(Guid execControleOfId, Func<Task<T>> action)
        {
            var verrou = Verrous.GetOrAdd(execControleOfId, _ => new SemaphoreSlim(1, 1));
            await verrou.WaitAsync();
            try { return await action(); }
            finally { verrou.Release(); }
        }
    }
}
