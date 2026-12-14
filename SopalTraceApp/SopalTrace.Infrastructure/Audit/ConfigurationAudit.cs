using Sopal.Audit;
using Sopal.Performance;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Infrastructure.Audit;

/// <summary>
/// Réglages du journal pour SopalTrace. Toute nouvelle table est suivie d'elle-même ; ajouter ici son nom lisible, et ses
/// champs s'ils sont nouveaux.
/// </summary>
public static class ConfigurationAudit
{
    public static void Configurer(OptionsAudit o)
    {
        // Journaux, jetons, alertes et PDF produits par l'application ; Employe vient de l'ERP.
        o.Ignorer<JournalConnexion>().Ignorer<RefreshToken>().Ignorer<Alerte>().Ignorer<GeneratedDocument>().Ignorer<Employe>()
            // Tracés autrement, en une ligne lisible : RolesEtDroitsRepository, JournalConnexions, RefFormulaire.
            .Ignorer<AppRole>().Ignorer<RoleDroit>().Ignorer<PreassignedRole>().Ignorer<FormCodeChange>()
            // Planifiées automatiquement : seules leurs réponses et suppressions sont un acte.
            .IgnorerCreations<ExecPrelevementIntermediaire>()
            // Mesures de performance écrites chaque minute par l'application (module Sopal.Performance).
            .Ignorer<PerfRequete>().Ignorer<PerfSysteme>();

        o.Masquer("MotDePasseHash", "ActivationTokenHash", "CodeRecuperationHash", "TokenHash", "SecurityStamp", "ContentSha256");
        o.Techniques("CreePar", "CreeLe", "ModifiePar", "ModifieLe",
            "CreationOrder", "VersionGroupId", "EstEnRetard", "TempsPauseTotalMinutes", "FailedLoginCount", "LockoutEndsAt", "DateDerniereConnexion");

        o.Racine<DocumentEntete>(d => d.Nom)
            .Racine<RefFormulaire>(f => $"{f.CodeReference} (v{f.Version})")
            .Racine<ExecControleOf>(e => $"OF {e.NumeroOf}")
            .Racine<MagPreparationOf>(p => $"OF {p.NumeroOf}")
            .Racine<MagExpeditionBl>(b => $"BL {b.NumeroBl}")
            .Racine<UtilisateursApp>(u => u.Employe == null ? null : $"{u.Employe.Nom} ({u.Employe.Matricule})")
            .Racine<ExternalDocument>(d => d.FileName ?? d.OriginalFileName)
            .Racine<ReportTemplateVersion>(v => $"{v.Name} (v{v.VersionNumber})");

        o.RattacherPar("ExecControleDocumentStatutId", "ExecEchantillonnageId", "RegistreTracabiliteId", "ExecControleOfId", "ExecControleOfid",
            "PreparationOfid", "ExpeditionBlid",
            "EcheanceId", "LigneId", "LineId", "SectionId", "FamilleId", "EnteteId", "DocumentId",
            "ColumnDefinitionId", "FormulaireId", "FormId");

        o.ChampsOrdre.Add("OrdreAffiche");
        o.ChampsLibelle.InsertRange(0, new[] { "LibelleAffiche", "LabelAffiche", "LibelleSection", "LibelleDefaut", "NomEquipe", "CleColonne" });
        o.ChampsLibelle.AddRange(new[] { "Value", "TypeNormalise", "TrancheHoraire", "TypeDocument", "CodeArticle", "RoleVerif" });

        foreach (var (table, nom) in Tables) o.NomsTables[table] = nom;
        foreach (var (champ, nom) in Champs) o.NomsChamps[champ] = nom;
    }

    private static readonly Dictionary<string, string> Tables = new()
    {
        ["ACCES"] = "Accès refusé", ["FICHIER"] = "Fichier téléchargé",
        ["AppRole"] = "Profil", ["RoleDroit"] = "Droits d'un profil", ["UtilisateursApp"] = "Utilisateur",
        ["Document_Entete"] = "Document", ["Document_Section"] = "Section", ["Document_Ligne"] = "Ligne", ["Document_Ligne_ExtraColonne"] = "Colonne ajoutée",
        ["DocumentLineImage"] = "Image de ligne", ["Document_VerifMachine_Famille"] = "Famille de corps", ["Document_VerifMachine_Echeance"] = "Échéance de vérification",
        ["Document_VerifMachine_MatricePiece"] = "Pièce de référence du plan", ["SamplingPlan"] = "Plan d'échantillonnage",
        ["Ref_Formulaire"] = "Formulaire", ["Ref_Formulaire_ColonneDef"] = "Colonne de formulaire", ["Ref_Formulaire_Equipe"] = "Équipe de formulaire",
        ["ColumnAllowedValue"] = "Valeur proposée",
        ["ReportTemplate"] = "Modèle Excel", ["ReportTemplateVersion"] = "Version de modèle Excel", ["ReportTemplateAssignment"] = "Rattachement de modèle",
        ["ReportTemplateRequest"] = "Demande de modèle", ["ReportTemplateInitialForm"] = "Formulaire d'origine du modèle",
        ["ExternalDocument"] = "Document externe", ["ExternalDocumentType"] = "Type de document externe",
        ["Exec_ControleOF"] = "Exécution d'OF", ["Exec_ControleDocumentStatut"] = "Document rempli", ["Exec_ControleLigne_Reponse"] = "Réponse de contrôle",
        ["Exec_ControleOf_Poste"] = "Poste de l'OF", ["Exec_ControleOf_Session"] = "Session de travail", ["Exec_SessionPost"] = "Poste d'une session",
        ["Exec_ControleTranche"] = "Tranche horaire", ["Exec_Echantillonnage"] = "Échantillonnage", ["Exec_PieceType"] = "Pièce type",
        ["Exec_Prelevement_Intermediaire"] = "Prélèvement", ["Exec_ProductionPeriod"] = "Période de production",
        ["Exec_RC_Poste_Bilan"] = "Bilan du poste", ["Exec_RC_Poste_Reponse"] = "Résultat du poste",
        ["ExecRegistreTracabilite"] = "Registre de traçabilité", ["ExecRegistreTracabiliteComposant"] = "Composant tracé",
        ["Exec_VerifMachine_Reponse"] = "Réponse de vérification machine",
        ["Mag_PreparationOF"] = "Préparation d'OF", ["Mag_PreparationOF_Lot"] = "Lot préparé", ["Mag_DemandeScan"] = "Demande au magasin",
        ["Mag_ExpeditionBL"] = "Expédition", ["Mag_ExpeditionBL_ScanOF"] = "OF expédié",
        ["Machine"] = "Machine", ["Instrument"] = "Instrument", ["MoyenControle"] = "Moyen de contrôle", ["PieceReference"] = "Pièce de référence",
        ["Periodicite"] = "Périodicité", ["PeriodiciteMachine"] = "Périodicité machine", ["RisqueDefaut"] = "Risque ou défaut",
        ["TypeCaracteristique"] = "Type de caractéristique", ["TypeControle"] = "Type de contrôle", ["TypeSection"] = "Type de section",
        ["Ref_Caracteristique"] = "Caractéristique", ["Ref_FamilleCorps"] = "Famille de corps (liste)", ["Ref_MoyenDetection"] = "Moyen de détection"
    };

    private static readonly Dictionary<string, string> Champs = new()
    {
        ["Nom"] = "Nom", ["Name"] = "Nom", ["Designation"] = "Désignation", ["Libelle"] = "Libellé", ["Label"] = "Libellé", ["Code"] = "Code",
        ["Statut"] = "Statut", ["Status"] = "Statut", ["Version"] = "Version", ["VersionNumber"] = "Version", ["CommentaireVersion"] = "Motif de la version",
        ["Remarques"] = "Remarques", ["LegendeMoyens"] = "Légende", ["Observations"] = "Observations", ["Instruction"] = "Instruction", ["Notes"] = "Notes",
        ["Portee"] = "Portée", ["TypeDocumentCode"] = "Type de document", ["TypeDocument"] = "Type de document", ["DocumentSourceId"] = "Copié de",
        ["CodeArticleSageVersionne"] = "Article", ["CodeArticle"] = "Article", ["ArticleCode"] = "Article", ["OperationCode"] = "Opération",
        ["PosteCode"] = "Poste", ["MachineCode"] = "Machine", ["NatureArticleCode"] = "Nature d'article", ["FamilleProduitFiniCode"] = "Famille de produit fini",
        ["TypeRobinetCode"] = "Type de robinet", ["FormulaireId"] = "Formulaire", ["FormId"] = "Formulaire", ["CodeReference"] = "Code du formulaire",
        ["Role"] = "Usage du formulaire", ["RoleVerif"] = "Rôle de la pièce",
        ["EnteteId"] = "Document", ["DocumentId"] = "Document", ["SectionId"] = "Section", ["LigneId"] = "Ligne", ["LineId"] = "Ligne", ["OrdreAffiche"] = "Ordre", ["DisplayOrder"] = "Ordre",
        ["LibelleSection"] = "Titre de la section", ["TypeSectionId"] = "Type de section", ["PeriodiciteId"] = "Périodicité", ["NqaId"] = "NQA",
        ["LibelleAffiche"] = "Caractéristique affichée", ["CaracteristiqueId"] = "Caractéristique", ["TypeCaracteristiqueId"] = "Type de caractéristique",
        ["TypeControleId"] = "Type de contrôle", ["MoyenControleId"] = "Moyen de contrôle", ["MoyenTexteLibre"] = "Moyen de contrôle (texte)",
        ["InstrumentCode"] = "Instrument", ["LimiteSpecTexte"] = "Limite de spécification", ["EstCritique"] = "Critique", ["RisqueDefautId"] = "Risque ou défaut",
        ["TypeLigne"] = "Type de ligne", ["CleColonne"] = "Colonne", ["ValeurColonne"] = "Valeur", ["LabelAffiche"] = "Titre de la colonne", ["TypeValeur"] = "Type de valeur",
        ["InsertAfter"] = "Placée après", ["TargetTable"] = "Tableau", ["Actif"] = "Actif", ["Active"] = "Actif", ["Value"] = "Valeur",
        ["TeamCode"] = "Équipe", ["NomEquipe"] = "Nom de l'équipe", ["Equipe"] = "Équipe", ["HeureDebut"] = "Début", ["HeureFin"] = "Fin",
        ["RefFamilleCorpsId"] = "Famille de corps", ["RefMoyenDetectionId"] = "Moyen de détection", ["PeriodiciteMachineId"] = "Périodicité", ["PieceRefId"] = "Pièce de référence",
        ["NumeroOf"] = "Numéro d'OF", ["NumeroBl"] = "Numéro de BL", ["DateDebut"] = "Début", ["DateFin"] = "Fin", ["SuspendedAt"] = "Suspendu le",
        ["MatriculeOperateur"] = "Opérateur", ["MatriculeMagasinier"] = "Magasinier", ["Resultat"] = "Résultat", ["HeureReponse"] = "Heure de réponse",
        ["EstRepondu"] = "Répondu", ["EstTermine"] = "Terminé", ["DateTermine"] = "Terminé le", ["TrancheHoraire"] = "Tranche horaire", ["DateSaisie"] = "Saisi le",
        ["IncompleteReason"] = "Motif (incomplet)",
        ["AccountStatus"] = "État du compte", ["RoleId"] = "Profil", ["EmployeId"] = "Employé",
        ["nom"] = "Nom", ["ancienNom"] = "Ancien nom", ["droits"] = "Droits", ["ajoutes"] = "Droits ajoutés", ["retires"] = "Droits retirés", ["motif"] = "Motif",
        ["TypeCode"] = "Type", ["FileName"] = "Fichier", ["OriginalFileName"] = "Fichier d'origine", ["UploadedBy"] = "Déposé par", ["UploadedAt"] = "Déposé le",
        ["ReplacesDocumentId"] = "Remplace", ["ReplacementReason"] = "Motif du remplacement", ["SupersededAt"] = "Remplacé le", ["DocumentKey"] = "Clé du document",
        ["DeliveryNoteNumber"] = "Numéro de BL", ["ManufacturingOrderNumber"] = "Numéro d'OF", ["SupplierOrderNumber"] = "Commande fournisseur",
        ["SalesOrderNumber"] = "Commande client", ["CustomerOrderReference"] = "Référence client", ["ControlReportNumber"] = "Numéro de rapport",
        ["Comment"] = "Commentaire", ["Reason"] = "Motif", ["Origin"] = "Origine", ["PublishedBy"] = "Publié par", ["PublishedAt"] = "Publié le",
        ["AssignedBy"] = "Attribué par", ["AssignedAt"] = "Attribué le", ["RequestedBy"] = "Demandé par", ["RequestedAt"] = "Demandé le",
        ["HandledBy"] = "Traité par", ["HandledAt"] = "Traité le", ["ReportTemplateCode"] = "Modèle Excel", ["ReportTemplateVersionId"] = "Modèle Excel"
    };
}
