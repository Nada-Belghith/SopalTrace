namespace SopalTrace.Domain.Constants;

/// <summary>
/// Droits de l'application, rangés par module : consulter, créer, modifier, archiver et supprimer sont des droits séparés.
/// C'est la seule liste écrite dans le code ; la table Droit porte les mêmes codes (vérifié par un test) et RoleDroit dit
/// quels rôles les ont, au choix de l'administrateur.
/// <para>Nouveau droit : suivre docs/DROITS.md.</para>
/// </summary>
public static class Droits
{
    public static class Utilisateurs
    {
        public const string Consulter = "UTILISATEURS.CONSULTER";
        /// <summary>Donner un accès, approuver ou refuser une demande, pré-attribuer un rôle.</summary>
        public const string Creer = "UTILISATEURS.CREER";
        public const string Modifier = "UTILISATEURS.MODIFIER";
        /// <summary>Un compte n'est jamais effacé : il est désactivé.</summary>
        public const string Supprimer = "UTILISATEURS.SUPPRIMER";
    }

    public static class RolesEtDroits
    {
        public const string Consulter = "ROLES_DROITS.CONSULTER";
        public const string Creer = "ROLES_DROITS.CREER";
        public const string Modifier = "ROLES_DROITS.MODIFIER";
        public const string Supprimer = "ROLES_DROITS.SUPPRIMER";
    }

    public static class TableauBord
    {
        public const string Documents = "TABLEAU_BORD.DOCUMENTS";
    }

    public static class ModelesFabrication
    {
        public const string Consulter = "MODELES_FABRICATION.CONSULTER";
        public const string Creer = "MODELES_FABRICATION.CREER";
        public const string Modifier = "MODELES_FABRICATION.MODIFIER";
        public const string Archiver = "MODELES_FABRICATION.ARCHIVER";
    }

    public static class PlansFabrication
    {
        public const string Consulter = "PLANS_FABRICATION.CONSULTER";
        public const string Creer = "PLANS_FABRICATION.CREER";
        public const string Modifier = "PLANS_FABRICATION.MODIFIER";
        public const string Archiver = "PLANS_FABRICATION.ARCHIVER";
        public const string Supprimer = "PLANS_FABRICATION.SUPPRIMER";
        public const string Alertes = "PLANS_FABRICATION.ALERTES";
    }

    /// <summary>Lecture commune à tous les documents génériques ; l'écriture a ses droits par type (modules suivants).</summary>
    public static class Documents
    {
        public const string Consulter = "DOCUMENTS.CONSULTER";
    }

    /// <summary>Plans d'assemblage, de produit fini et de contrôle poste (DocumentController).</summary>
    public static class PlansControle
    {
        public const string Creer = "PLANS_CONTROLE.CREER";
        public const string Modifier = "PLANS_CONTROLE.MODIFIER";
        public const string Archiver = "PLANS_CONTROLE.ARCHIVER";
        public const string Supprimer = "PLANS_CONTROLE.SUPPRIMER";
    }

    public static class VerifMachine
    {
        public const string Creer = "VERIF_MACHINE.CREER";
        public const string Modifier = "VERIF_MACHINE.MODIFIER";
        public const string Archiver = "VERIF_MACHINE.ARCHIVER";
        public const string Supprimer = "VERIF_MACHINE.SUPPRIMER";
    }

    public static class Echantillonnage
    {
        public const string Creer = "ECHANTILLONNAGE.CREER";
        public const string Modifier = "ECHANTILLONNAGE.MODIFIER";
        public const string Archiver = "ECHANTILLONNAGE.ARCHIVER";
        public const string Supprimer = "ECHANTILLONNAGE.SUPPRIMER";
    }

    /// <summary>Structure (colonnes) des plans en cours de fabrication et des formulaires génériques.</summary>
    public static class Structures
    {
        public const string Consulter = "STRUCTURES.CONSULTER";
        public const string Modifier = "STRUCTURES.MODIFIER";
    }

    public static class Referentiels
    {
        public const string Creer = "REFERENTIELS.CREER";
    }

    public static class Formulaires
    {
        public const string Consulter = "FORMULAIRES.CONSULTER";
        public const string Creer = "FORMULAIRES.CREER";
        public const string Modifier = "FORMULAIRES.MODIFIER";
        public const string DemanderModele = "FORMULAIRES.DEMANDER_MODELE";
    }

    /// <summary>Un modèle publié n'est ni modifié ni supprimé : une nouvelle version le remplace.</summary>
    public static class ModelesExcel
    {
        public const string Consulter = "MODELES_EXCEL.CONSULTER";
        public const string Publier = "MODELES_EXCEL.PUBLIER";
    }

    public static class Execution
    {
        public const string Operer = "EXECUTION.OPERER";
        /// <summary>Supervision : terminer un poste ou un OF sans que les contrôles de fin soient vérifiés.</summary>
        public const string Forcer = "EXECUTION.FORCER";
    }

    public static class Magasin
    {
        public const string Preparation = "MAGASIN.PREPARATION";
        public const string Expedition = "MAGASIN.EXPEDITION";
    }

    public static class Tracabilite
    {
        public const string DossierOf = "TRACABILITE.OF";
        public const string DocumentsRemplis = "TRACABILITE.DOCUMENTS_REMPLIS";
        public const string Imprimer = "TRACABILITE.IMPRIMER";
    }

    public static class DocumentsExternes
    {
        /// <summary>Types déposés : ceux du service (ExternalDocumentType.UploadRole), ou tous avec <see cref="Tous"/>.</summary>
        public const string Deposer = "DOCUMENTS_EXTERNES.DEPOSER";
        public const string Tous = "DOCUMENTS_EXTERNES.TOUS";
        public const string Relancer = "DOCUMENTS_EXTERNES.RELANCER";
    }

    /// <summary>Modifications et connexions. Personne ne modifie un journal : consulter est le seul droit.</summary>
    public static class Journaux
    {
        public const string Consulter = "JOURNAUX.CONSULTER";
    }

    /// <summary>Indicateurs de performance de l'application (module Sopal.Performance). Lecture seule.</summary>
    public static class Performance
    {
        public const string Consulter = "PERFORMANCE.CONSULTER";
    }

    /// <summary>Dans l'ordre d'affichage à l'écran « Profils et droits ».</summary>
    public static readonly IReadOnlyList<string> Tous = new[]
    {
        Utilisateurs.Consulter, Utilisateurs.Creer, Utilisateurs.Modifier, Utilisateurs.Supprimer,
        RolesEtDroits.Consulter, RolesEtDroits.Creer, RolesEtDroits.Modifier, RolesEtDroits.Supprimer,
        TableauBord.Documents,
        ModelesFabrication.Consulter, ModelesFabrication.Creer, ModelesFabrication.Modifier, ModelesFabrication.Archiver,
        PlansFabrication.Consulter, PlansFabrication.Creer, PlansFabrication.Modifier, PlansFabrication.Archiver,
        PlansFabrication.Supprimer, PlansFabrication.Alertes,
        Documents.Consulter,
        PlansControle.Creer, PlansControle.Modifier, PlansControle.Archiver, PlansControle.Supprimer,
        VerifMachine.Creer, VerifMachine.Modifier, VerifMachine.Archiver, VerifMachine.Supprimer,
        Echantillonnage.Creer, Echantillonnage.Modifier, Echantillonnage.Archiver, Echantillonnage.Supprimer,
        Structures.Consulter, Structures.Modifier,
        Referentiels.Creer,
        Formulaires.Consulter, Formulaires.Creer, Formulaires.Modifier, Formulaires.DemanderModele,
        ModelesExcel.Consulter, ModelesExcel.Publier,
        Execution.Operer, Execution.Forcer,
        Magasin.Preparation, Magasin.Expedition,
        Tracabilite.DossierOf, Tracabilite.DocumentsRemplis, Tracabilite.Imprimer,
        DocumentsExternes.Deposer, DocumentsExternes.Tous, DocumentsExternes.Relancer,
        Journaux.Consulter,
        Performance.Consulter
    };

    /// <summary>
    /// Droits sur les comptes et les profils, protégés par IProtectionAcces : il reste toujours quelqu'un qui les a tous, et
    /// on ne les donne ni ne les retire sans les avoir.
    /// </summary>
    public static readonly IReadOnlyList<string> GestionDesAcces = new[]
    {
        Utilisateurs.Consulter, Utilisateurs.Creer, Utilisateurs.Modifier, Utilisateurs.Supprimer,
        RolesEtDroits.Consulter, RolesEtDroits.Creer, RolesEtDroits.Modifier, RolesEtDroits.Supprimer
    };

    /// <summary>
    /// Droit de consultation sans lequel celui-ci ne sert à rien (on ne modifie pas ce qu'on ne voit pas) ; null s'il n'en
    /// dépend pas. C'est celui du même module, ou celui des documents génériques pour leurs types.
    /// </summary>
    public static string? ConsultationDe(string droit)
    {
        var module = droit[..droit.IndexOf('.')];
        var consultation = module is "PLANS_CONTROLE" or "VERIF_MACHINE" or "ECHANTILLONNAGE" ? Documents.Consulter : $"{module}.CONSULTER";
        return droit != consultation && Tous.Contains(consultation) ? consultation : null;
    }
}
