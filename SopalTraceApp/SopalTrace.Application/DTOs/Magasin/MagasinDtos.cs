namespace SopalTrace.Application.DTOs.Magasin;

/// <summary>Contenu brut lu par la douchette (ou la caméra) ; le serveur le nettoie et le lit.</summary>
/// <param name="Contenu">Contenu brut de l'étiquette.</param>
/// <param name="ConfirmerNonControle">Le magasinier confirme le scan d'un lot dont la réception n'est pas encore contrôlée (Q).</param>
public record ScanRequest(string Contenu, bool ConfirmerNonControle = false);

public record OuvrirPreparationRequest(string NumeroOf);

/// <summary>Commentaire facultatif si des composants de la nomenclature n'ont pas été servis.</summary>
public record TerminerPreparationRequest(string? Motif);

public record OuvrirExpeditionRequest(string NumeroBl);

/// <summary>StatutReception : contrôle de la réception au scan (A, AD, Q) ; null hors composant acheté.</summary>
public record LotScanneDto(Guid Id, string NumeroLot, string? RapportControle, DateTime? DateScan, string? StatutReception = null);

/// <summary>
/// QuantiteRequise : besoin de la nomenclature, pour information (le scan ne relève que les n° de lot).
/// Servi : au moins un lot scanné.
/// DemandeParOperateur : un opérateur a demandé le scan de cet article (demande en attente).
/// </summary>
public record ComposantPreparationDto(
    string CodeArticle,
    string Designation,
    string? Nature,
    decimal QuantiteRequise,
    bool Servi,
    List<LotScanneDto> Lots,
    bool DemandeParOperateur = false);

/// <summary>
/// OF à préparer, avec sa nomenclature et, si elle existe, sa préparation (Id null sinon).
/// ScanSurDemande : préparation terminée mais des articles sont demandés par un opérateur, qui peuvent encore être scannés.
/// </summary>
public record PreparationDto(
    Guid? Id,
    string NumeroOf,
    string CodeArticle,
    string DesignationArticle,
    string? NatureArticle,
    decimal QuantitePrevue,
    string? Statut,
    string? Magasinier,
    DateTime? DateDebut,
    DateTime? DateFin,
    string? MotifIncomplet,
    int ComposantsServis,
    List<ComposantPreparationDto> Composants,
    bool ScanSurDemande = false);

/// <summary>Article demandé au magasin par un opérateur pour un OF.</summary>
public record DemandeScanDto(Guid Id, string NumeroOf, string CodeArticle, string Designation, string? PosteCode,
    string MatriculeDemandeur, DateTime DateDemande);

/// <summary>Résultat d'un scan : la préparation à jour et la ligne ajoutée (pour la mettre en évidence).</summary>
public record ScanPreparationDto(PreparationDto Preparation, string CodeArticle, LotScanneDto Lot);

public record OfExpedieDto(Guid Id, string NumeroOf, string CodeArticle, string Designation, decimal Quantite, DateTime? DateScan);

/// <summary>BL à expédier et, si elle existe, son expédition (Id null sinon).</summary>
public record ExpeditionDto(
    Guid? Id,
    string NumeroBl,
    string CodeClient,
    DateOnly DateExpedition,
    string StatutBl,
    string? Statut,
    string? Magasinier,
    DateTime? DateDebut,
    DateTime? DateFin,
    List<OfExpedieDto> Ofs);
