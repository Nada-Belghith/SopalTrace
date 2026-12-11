-- =================================================================================
-- Migration 2026-12-13 : un droit par action (consulter, créer, modifier, archiver, supprimer).
--   Chaque ancien droit devient les droits détaillés qui donnent le même accès : les choix déjà faits par
--   l'administrateur sont gardés. Le rôle ADMIN reçoit en plus tous les droits.
-- Après 2026-12-12_DroitsParRole.sql. Application arrêtée, base sauvegardée, puis démarrer la nouvelle version.
-- Rejouable : sans effet si les droits sont déjà détaillés.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Droit WHERE Code = 'UTILISATEURS.CONSULTER')
BEGIN
    BEGIN TRANSACTION;

    SELECT x.RoleId, d.Code INTO #Coches FROM dbo.RoleDroit x JOIN dbo.Droit d ON d.Id = x.DroitId;

    -- Les listes sont recréées entières : leurs identifiants donnent l'ordre d'affichage.
    DELETE FROM dbo.RoleDroit;
    DISABLE TRIGGER trg_no_del_Droit ON dbo.Droit;
    DISABLE TRIGGER trg_no_del_Module ON dbo.Module;
    DELETE FROM dbo.Droit;
    DELETE FROM dbo.Module;
    ENABLE TRIGGER trg_no_del_Droit ON dbo.Droit;
    ENABLE TRIGGER trg_no_del_Module ON dbo.Module;
    DBCC CHECKIDENT ('dbo.Droit', RESEED, 0) WITH NO_INFOMSGS;
    DBCC CHECKIDENT ('dbo.Module', RESEED, 0) WITH NO_INFOMSGS;

    INSERT INTO dbo.Module (Code, Libelle) VALUES
    ('UTILISATEURS', N'Utilisateurs'),
    ('ROLES_DROITS', N'Rôles et droits'),
    ('TABLEAU_BORD', N'Tableau de bord'),
    ('MODELES_FABRICATION', N'Modèles de fabrication'),
    ('PLANS_FABRICATION', N'Plans de fabrication par article'),
    ('DOCUMENTS', N'Documents génériques'),
    ('PLANS_CONTROLE', N'Plans d''assemblage, produit fini et contrôle poste'),
    ('VERIF_MACHINE', N'Vérification machine'),
    ('ECHANTILLONNAGE', N'Échantillonnage'),
    ('STRUCTURES', N'Structure des plans en cours de fabrication'),
    ('REFERENTIELS', N'Listes de référence'),
    ('FORMULAIRES', N'Formulaires'),
    ('MODELES_EXCEL', N'Modèles Excel'),
    ('EXECUTION', N'Exécution des OF'),
    ('MAGASIN', N'Magasin'),
    ('TRACABILITE', N'Traçabilité qualité'),
    ('DOCUMENTS_EXTERNES', N'Documents externes');

    INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
    SELECT m.Id, d.Code, d.Libelle
    FROM (VALUES
        ( 1, 'UTILISATEURS', 'UTILISATEURS.CONSULTER', N'Consulter'),
        ( 2, 'UTILISATEURS', 'UTILISATEURS.CREER', N'Créer : donner un accès, approuver ou refuser une demande'),
        ( 3, 'UTILISATEURS', 'UTILISATEURS.MODIFIER', N'Modifier : rôle, déverrouillage, sessions'),
        ( 4, 'UTILISATEURS', 'UTILISATEURS.SUPPRIMER', N'Supprimer l''accès : désactiver ou réactiver un compte'),
        ( 5, 'ROLES_DROITS', 'ROLES_DROITS.CONSULTER', N'Consulter'),
        ( 6, 'ROLES_DROITS', 'ROLES_DROITS.MODIFIER', N'Modifier'),
        ( 7, 'TABLEAU_BORD', 'TABLEAU_BORD.DOCUMENTS', N'Consulter le tableau de bord des documents'),
        ( 8, 'MODELES_FABRICATION', 'MODELES_FABRICATION.CONSULTER', N'Consulter'),
        ( 9, 'MODELES_FABRICATION', 'MODELES_FABRICATION.CREER', N'Créer'),
        (10, 'MODELES_FABRICATION', 'MODELES_FABRICATION.MODIFIER', N'Modifier'),
        (11, 'MODELES_FABRICATION', 'MODELES_FABRICATION.ARCHIVER', N'Archiver ou réactiver'),
        (12, 'PLANS_FABRICATION', 'PLANS_FABRICATION.CONSULTER', N'Consulter'),
        (13, 'PLANS_FABRICATION', 'PLANS_FABRICATION.CREER', N'Créer'),
        (14, 'PLANS_FABRICATION', 'PLANS_FABRICATION.MODIFIER', N'Modifier'),
        (15, 'PLANS_FABRICATION', 'PLANS_FABRICATION.ARCHIVER', N'Archiver ou réactiver'),
        (16, 'PLANS_FABRICATION', 'PLANS_FABRICATION.SUPPRIMER', N'Supprimer un brouillon'),
        (17, 'PLANS_FABRICATION', 'PLANS_FABRICATION.ALERTES', N'Résoudre une alerte de plan manquant'),
        (18, 'DOCUMENTS', 'DOCUMENTS.CONSULTER', N'Consulter (tous les types ci-dessous)'),
        (19, 'PLANS_CONTROLE', 'PLANS_CONTROLE.CREER', N'Créer'),
        (20, 'PLANS_CONTROLE', 'PLANS_CONTROLE.MODIFIER', N'Modifier'),
        (21, 'PLANS_CONTROLE', 'PLANS_CONTROLE.ARCHIVER', N'Archiver ou réactiver'),
        (22, 'PLANS_CONTROLE', 'PLANS_CONTROLE.SUPPRIMER', N'Supprimer un brouillon'),
        (23, 'VERIF_MACHINE', 'VERIF_MACHINE.CREER', N'Créer'),
        (24, 'VERIF_MACHINE', 'VERIF_MACHINE.MODIFIER', N'Modifier'),
        (25, 'VERIF_MACHINE', 'VERIF_MACHINE.ARCHIVER', N'Archiver ou réactiver'),
        (26, 'VERIF_MACHINE', 'VERIF_MACHINE.SUPPRIMER', N'Supprimer un brouillon'),
        (27, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.CREER', N'Créer'),
        (28, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.MODIFIER', N'Modifier'),
        (29, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.ARCHIVER', N'Archiver ou réactiver'),
        (30, 'ECHANTILLONNAGE', 'ECHANTILLONNAGE.SUPPRIMER', N'Supprimer un brouillon'),
        (31, 'STRUCTURES', 'STRUCTURES.CONSULTER', N'Consulter'),
        (32, 'STRUCTURES', 'STRUCTURES.MODIFIER', N'Modifier'),
        (33, 'REFERENTIELS', 'REFERENTIELS.CREER', N'Créer une périodicité ou une pièce de référence'),
        (34, 'FORMULAIRES', 'FORMULAIRES.CONSULTER', N'Consulter'),
        (35, 'FORMULAIRES', 'FORMULAIRES.CREER', N'Créer'),
        (36, 'FORMULAIRES', 'FORMULAIRES.MODIFIER', N'Modifier le code'),
        (37, 'FORMULAIRES', 'FORMULAIRES.DEMANDER_MODELE', N'Demander un modèle Excel'),
        (38, 'MODELES_EXCEL', 'MODELES_EXCEL.CONSULTER', N'Consulter'),
        (39, 'MODELES_EXCEL', 'MODELES_EXCEL.PUBLIER', N'Publier et rattacher un modèle'),
        (40, 'EXECUTION', 'EXECUTION.OPERER', N'Exécuter les OF et remplir les contrôles'),
        (41, 'EXECUTION', 'EXECUTION.FORCER', N'Terminer un poste ou un OF même si des contrôles manquent'),
        (42, 'MAGASIN', 'MAGASIN.PREPARATION', N'Préparer la matière première'),
        (43, 'MAGASIN', 'MAGASIN.EXPEDITION', N'Expédier les produits finis'),
        (44, 'TRACABILITE', 'TRACABILITE.OF', N'Consulter le dossier complet d''un OF'),
        (45, 'TRACABILITE', 'TRACABILITE.DOCUMENTS_REMPLIS', N'Consulter les documents remplis par les opérateurs'),
        (46, 'TRACABILITE', 'TRACABILITE.IMPRIMER', N'Voir, imprimer et télécharger les documents mis en forme'),
        (47, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.DEPOSER', N'Déposer et consulter les documents de son service'),
        (48, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.TOUS', N'Étendre à tous les services'),
        (49, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.RELANCER', N'Relancer un service pour un document manquant')
    ) AS d (Ordre, Module, Code, Libelle)
    JOIN dbo.Module m ON m.Code = d.Module
    ORDER BY d.Ordre;

    INSERT INTO dbo.RoleDroit (RoleId, DroitId)
    SELECT DISTINCT c.RoleId, d.Id
    FROM (VALUES
        ('ADMINISTRATION.UTILISATEURS', 'UTILISATEURS.CONSULTER'),
        ('ADMINISTRATION.UTILISATEURS', 'UTILISATEURS.CREER'),
        ('ADMINISTRATION.UTILISATEURS', 'UTILISATEURS.MODIFIER'),
        ('ADMINISTRATION.UTILISATEURS', 'UTILISATEURS.SUPPRIMER'),
        ('ADMINISTRATION.DROITS', 'ROLES_DROITS.CONSULTER'),
        ('ADMINISTRATION.DROITS', 'ROLES_DROITS.MODIFIER'),
        ('FABRICATION.GERER', 'MODELES_FABRICATION.CONSULTER'),
        ('FABRICATION.GERER', 'MODELES_FABRICATION.CREER'),
        ('FABRICATION.GERER', 'MODELES_FABRICATION.MODIFIER'),
        ('FABRICATION.GERER', 'PLANS_FABRICATION.CONSULTER'),
        ('FABRICATION.GERER', 'PLANS_FABRICATION.CREER'),
        ('FABRICATION.GERER', 'PLANS_FABRICATION.MODIFIER'),
        ('FABRICATION.STATUT', 'MODELES_FABRICATION.ARCHIVER'),
        ('FABRICATION.STATUT', 'PLANS_FABRICATION.ARCHIVER'),
        ('FABRICATION.STATUT', 'PLANS_FABRICATION.SUPPRIMER'),
        ('FABRICATION.ALERTES', 'PLANS_FABRICATION.ALERTES'),
        ('DOCUMENTS.PLANS', 'PLANS_CONTROLE.CREER'),
        ('DOCUMENTS.PLANS', 'PLANS_CONTROLE.MODIFIER'),
        ('DOCUMENTS.MODIFIER', 'PLANS_CONTROLE.ARCHIVER'),
        ('DOCUMENTS.MODIFIER', 'PLANS_CONTROLE.SUPPRIMER'),
        ('DOCUMENTS.MODIFIER', 'VERIF_MACHINE.CREER'),
        ('DOCUMENTS.MODIFIER', 'VERIF_MACHINE.MODIFIER'),
        ('DOCUMENTS.MODIFIER', 'VERIF_MACHINE.ARCHIVER'),
        ('DOCUMENTS.MODIFIER', 'VERIF_MACHINE.SUPPRIMER'),
        ('DOCUMENTS.MODIFIER', 'ECHANTILLONNAGE.CREER'),
        ('DOCUMENTS.MODIFIER', 'ECHANTILLONNAGE.MODIFIER'),
        ('DOCUMENTS.MODIFIER', 'ECHANTILLONNAGE.ARCHIVER'),
        ('DOCUMENTS.MODIFIER', 'ECHANTILLONNAGE.SUPPRIMER'),
        ('DOCUMENTS.MODIFIER', 'STRUCTURES.CONSULTER'),
        ('DOCUMENTS.MODIFIER', 'STRUCTURES.MODIFIER'),
        ('DOCUMENTS.REFERENTIELS', 'REFERENTIELS.CREER'),
        ('FORMULAIRES.GERER', 'FORMULAIRES.CONSULTER'),
        ('FORMULAIRES.GERER', 'FORMULAIRES.CREER'),
        ('FORMULAIRES.GERER', 'FORMULAIRES.MODIFIER'),
        ('FORMULAIRES.GERER', 'FORMULAIRES.DEMANDER_MODELE'),
        ('FORMULAIRES.MODELES_EXCEL', 'MODELES_EXCEL.CONSULTER'),
        ('FORMULAIRES.MODELES_EXCEL', 'MODELES_EXCEL.PUBLIER'),
        ('TABLEAU_BORD.DOCUMENTS', 'TABLEAU_BORD.DOCUMENTS'),
        ('DOCUMENTS.CONSULTER', 'DOCUMENTS.CONSULTER'),
        ('EXECUTION.OPERER', 'EXECUTION.OPERER'),
        ('EXECUTION.FORCER', 'EXECUTION.FORCER'),
        ('MAGASIN.PREPARATION', 'MAGASIN.PREPARATION'),
        ('MAGASIN.EXPEDITION', 'MAGASIN.EXPEDITION'),
        ('TRACABILITE.OF', 'TRACABILITE.OF'),
        ('TRACABILITE.DOCUMENTS_REMPLIS', 'TRACABILITE.DOCUMENTS_REMPLIS'),
        ('TRACABILITE.IMPRIMER', 'TRACABILITE.IMPRIMER'),
        ('DOCUMENTS_EXTERNES.DEPOSER', 'DOCUMENTS_EXTERNES.DEPOSER'),
        ('DOCUMENTS_EXTERNES.TOUS', 'DOCUMENTS_EXTERNES.TOUS'),
        ('DOCUMENTS_EXTERNES.RELANCER', 'DOCUMENTS_EXTERNES.RELANCER')
    ) AS t (Ancien, Nouveau)
    JOIN #Coches c ON c.Code = t.Ancien
    JOIN dbo.Droit d ON d.Code = t.Nouveau;

    INSERT INTO dbo.RoleDroit (RoleId, DroitId)
    SELECT r.Id, d.Id FROM dbo.AppRole r CROSS JOIN dbo.Droit d
    WHERE r.Code = 'ADMIN' AND NOT EXISTS (SELECT 1 FROM dbo.RoleDroit x WHERE x.RoleId = r.Id AND x.DroitId = d.Id);

    DROP TABLE #Coches;
    COMMIT TRANSACTION;
END
GO
