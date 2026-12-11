-- =================================================================================
-- Migration 2026-12-12 : droits par rôle.
--   Module, Droit : liste des fonctions de l'application, fixée par le programme.
--   RoleDroit : droits cochés pour chaque rôle. Au départ, exactement les accès d'avant cette migration.
-- À passer AVANT de démarrer la nouvelle version de l'application, qui lit ces tables à chaque requête.
-- Base sauvegardée. Rejouable : sans effet si la table Droit existe (les choix de l'administrateur sont gardés).
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF OBJECT_ID('dbo.Droit', 'U') IS NULL
BEGIN
    BEGIN TRANSACTION;

    -- ───────────── Droits par rôle ─────────────
    -- Un droit = une fonction de l'application ; un module les regroupe à l'écran. Les codes sont ceux du programme
    -- (Domain/Constants/Droits.cs) : l'administrateur coche les droits d'un rôle (RoleDroit), il n'en crée pas.
    CREATE TABLE dbo.Module (
        Id      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Module PRIMARY KEY,   -- ordre d'affichage
        Code    VARCHAR(40)   NOT NULL CONSTRAINT UQ_Module_Code UNIQUE,
        Libelle NVARCHAR(100) NOT NULL
    );

    CREATE TABLE dbo.Droit (
        Id       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Droit PRIMARY KEY,   -- ordre d'affichage dans le module
        ModuleId INT           NOT NULL CONSTRAINT FK_Droit_Module REFERENCES dbo.Module(Id),
        Code     VARCHAR(60)   NOT NULL CONSTRAINT UQ_Droit_Code UNIQUE,
        Libelle  NVARCHAR(200) NOT NULL
    );

    CREATE TABLE dbo.RoleDroit (
        RoleId  INT NOT NULL CONSTRAINT FK_RoleDroit_Role  REFERENCES dbo.AppRole(Id),
        DroitId INT NOT NULL CONSTRAINT FK_RoleDroit_Droit REFERENCES dbo.Droit(Id),
        CONSTRAINT PK_RoleDroit PRIMARY KEY (RoleId, DroitId)
    );

    -- Droits par rôle. Au départ : exactement les accès d'avant la gestion des droits ; l'administrateur les modifie ensuite
    -- dans l'écran « Rôles et droits ».
    INSERT INTO dbo.Module (Code, Libelle) VALUES
    ('ADMINISTRATION', N'Administration'),
    ('TABLEAU_BORD', N'Tableau de bord'),
    ('FABRICATION', N'Plans de fabrication'),
    ('DOCUMENTS', N'Documents génériques'),
    ('FORMULAIRES', N'Formulaires et modèles Excel'),
    ('EXECUTION', N'Exécution des OF'),
    ('MAGASIN', N'Magasin'),
    ('TRACABILITE', N'Traçabilité qualité'),
    ('DOCUMENTS_EXTERNES', N'Documents externes');

    INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
    SELECT m.Id, d.Code, d.Libelle
    FROM (VALUES
        ( 1, 'ADMINISTRATION', 'ADMINISTRATION.UTILISATEURS', N'Gérer les utilisateurs et les demandes d''accès'),
        ( 2, 'ADMINISTRATION', 'ADMINISTRATION.DROITS', N'Gérer les droits des rôles'),
        ( 3, 'TABLEAU_BORD', 'TABLEAU_BORD.DOCUMENTS', N'Voir le tableau de bord des documents'),
        ( 4, 'FABRICATION', 'FABRICATION.GERER', N'Créer et modifier les modèles et les plans de fabrication'),
        ( 5, 'FABRICATION', 'FABRICATION.STATUT', N'Archiver, réactiver ou supprimer un plan de fabrication'),
        ( 6, 'FABRICATION', 'FABRICATION.ALERTES', N'Résoudre une alerte de plan manquant'),
        ( 7, 'DOCUMENTS', 'DOCUMENTS.CONSULTER', N'Consulter les documents génériques et les modèles'),
        ( 8, 'DOCUMENTS', 'DOCUMENTS.PLANS', N'Enregistrer les plans d''assemblage, de produit fini et de contrôle poste'),
        ( 9, 'DOCUMENTS', 'DOCUMENTS.MODIFIER', N'Modifier les autres documents, changer leur statut, importer un Excel'),
        (10, 'DOCUMENTS', 'DOCUMENTS.REFERENTIELS', N'Compléter les listes : périodicités, pièces de référence, structure des formulaires'),
        (11, 'FORMULAIRES', 'FORMULAIRES.GERER', N'Créer et renommer les formulaires, demander un modèle Excel'),
        (12, 'FORMULAIRES', 'FORMULAIRES.MODELES_EXCEL', N'Publier et rattacher les modèles Excel'),
        (13, 'EXECUTION', 'EXECUTION.OPERER', N'Exécuter les OF et remplir les contrôles'),
        (14, 'EXECUTION', 'EXECUTION.FORCER', N'Terminer un poste ou un OF même si des contrôles manquent'),
        (15, 'MAGASIN', 'MAGASIN.PREPARATION', N'Préparer la matière première'),
        (16, 'MAGASIN', 'MAGASIN.EXPEDITION', N'Expédier les produits finis'),
        (17, 'TRACABILITE', 'TRACABILITE.OF', N'Consulter le dossier complet d''un OF'),
        (18, 'TRACABILITE', 'TRACABILITE.DOCUMENTS_REMPLIS', N'Voir les documents remplis par les opérateurs'),
        (19, 'TRACABILITE', 'TRACABILITE.IMPRIMER', N'Voir, imprimer et télécharger les documents mis en forme'),
        (20, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.DEPOSER', N'Déposer les documents de son service'),
        (21, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.TOUS', N'Consulter les documents de tous les services'),
        (22, 'DOCUMENTS_EXTERNES', 'DOCUMENTS_EXTERNES.RELANCER', N'Relancer un service pour un document manquant')
    ) AS d (Ordre, Module, Code, Libelle)
    JOIN dbo.Module m ON m.Code = d.Module
    ORDER BY d.Ordre;

    INSERT INTO dbo.RoleDroit (RoleId, DroitId)
    SELECT r.Id, d.Id
    FROM (VALUES
        ('ADMIN', 'ADMINISTRATION.UTILISATEURS'),
        ('ADMIN', 'ADMINISTRATION.DROITS'),
        ('ADMIN', 'TABLEAU_BORD.DOCUMENTS'),
        ('ADMIN', 'FABRICATION.GERER'),
        ('ADMIN', 'FABRICATION.STATUT'),
        ('ADMIN', 'DOCUMENTS.CONSULTER'),
        ('ADMIN', 'DOCUMENTS.MODIFIER'),
        ('ADMIN', 'DOCUMENTS.REFERENTIELS'),
        ('ADMIN', 'FORMULAIRES.MODELES_EXCEL'),
        ('ADMIN', 'EXECUTION.OPERER'),
        ('ADMIN', 'EXECUTION.FORCER'),
        ('ADMIN', 'MAGASIN.PREPARATION'),
        ('ADMIN', 'MAGASIN.EXPEDITION'),
        ('ADMIN', 'TRACABILITE.DOCUMENTS_REMPLIS'),
        ('ADMIN', 'TRACABILITE.IMPRIMER'),

        ('RESPONSABLE_DI', 'TABLEAU_BORD.DOCUMENTS'),
        ('RESPONSABLE_DI', 'FABRICATION.GERER'),
        ('RESPONSABLE_DI', 'FABRICATION.STATUT'),
        ('RESPONSABLE_DI', 'FABRICATION.ALERTES'),
        ('RESPONSABLE_DI', 'DOCUMENTS.CONSULTER'),
        ('RESPONSABLE_DI', 'DOCUMENTS.REFERENTIELS'),
        ('RESPONSABLE_DI', 'TRACABILITE.IMPRIMER'),

        ('SUPERVISEUR_QUALITE', 'TABLEAU_BORD.DOCUMENTS'),
        ('SUPERVISEUR_QUALITE', 'FABRICATION.STATUT'),
        ('SUPERVISEUR_QUALITE', 'DOCUMENTS.CONSULTER'),
        ('SUPERVISEUR_QUALITE', 'DOCUMENTS.PLANS'),
        ('SUPERVISEUR_QUALITE', 'DOCUMENTS.MODIFIER'),
        ('SUPERVISEUR_QUALITE', 'DOCUMENTS.REFERENTIELS'),
        ('SUPERVISEUR_QUALITE', 'FORMULAIRES.GERER'),
        ('SUPERVISEUR_QUALITE', 'TRACABILITE.DOCUMENTS_REMPLIS'),
        ('SUPERVISEUR_QUALITE', 'TRACABILITE.IMPRIMER'),

        ('RESPONSABLE_QUALITE', 'DOCUMENTS.CONSULTER'),
        ('RESPONSABLE_QUALITE', 'DOCUMENTS.REFERENTIELS'),
        ('RESPONSABLE_QUALITE', 'TRACABILITE.OF'),
        ('RESPONSABLE_QUALITE', 'TRACABILITE.DOCUMENTS_REMPLIS'),
        ('RESPONSABLE_QUALITE', 'TRACABILITE.IMPRIMER'),
        ('RESPONSABLE_QUALITE', 'DOCUMENTS_EXTERNES.TOUS'),
        ('RESPONSABLE_QUALITE', 'DOCUMENTS_EXTERNES.RELANCER'),

        ('OPERATEUR', 'EXECUTION.OPERER'),

        ('MAGASINIER', 'MAGASIN.PREPARATION'),
        ('MAGASINIER', 'MAGASIN.EXPEDITION'),

        ('SERVICE_ACHATS', 'DOCUMENTS_EXTERNES.DEPOSER'),
        ('SERVICE_COMMERCIAL', 'DOCUMENTS_EXTERNES.DEPOSER'),
        ('SERVICE_QUALITE', 'DOCUMENTS_EXTERNES.DEPOSER'),
        ('SERVICE_DI', 'DOCUMENTS_EXTERNES.DEPOSER')
    ) AS a (RoleCode, DroitCode)
    JOIN dbo.AppRole r ON r.Code = a.RoleCode
    JOIN dbo.Droit d ON d.Code = a.DroitCode;

    -- EXEC : un déclencheur se crée seul dans son lot.
    EXEC (N'CREATE TRIGGER trg_no_del_Module ON dbo.Module INSTEAD OF DELETE AS BEGIN EXEC dbo.usp_RaiseDeleteError ''Module''; END;');
    EXEC (N'CREATE TRIGGER trg_no_del_Droit ON dbo.Droit INSTEAD OF DELETE AS BEGIN EXEC dbo.usp_RaiseDeleteError ''Droit''; END;');

    COMMIT TRANSACTION;
END
GO
