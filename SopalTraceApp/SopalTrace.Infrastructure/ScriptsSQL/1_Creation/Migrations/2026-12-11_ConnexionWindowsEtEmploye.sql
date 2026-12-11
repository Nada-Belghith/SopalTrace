-- =================================================================================
-- Migration 2026-12-11 : connexion Windows et table Employe.
--   Employe (remplace AUTILIS) : matricule, nom, compte Windows ('SOPAL\prenom.nom'), e-mail, rôle métier, actif.
--     Fournie par l'ERP (ODS), seulement lue par l'application.
--   AppRole.Id : clé primaire ; AppRole.Code reste unique (utilisé par le code et par ExternalDocumentType.UploadRole).
--   UtilisateursApp : EmployeId → Employe(Id), RoleId → AppRole(Id), mot de passe et état du compte. Les colonnes copiées de
--     l'annuaire (Matricule, NomComplet, Email, IntituleMetier) disparaissent.
--   PreassignedRole : EmployeId et RoleId.
--   Les colonnes de traçabilité (CreePar, MatriculeOperateur…) gardent le matricule : elles référencent Employe(Matricule).
-- Application arrêtée, base sauvegardée. Rejouable : sans effet si la table Employe existe. SQL Server 2016 SP1+.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

-- EXEC : une colonne créée ou supprimée ici n'est pas connue à la compilation du lot.
IF OBJECT_ID('dbo.Employe', 'U') IS NULL
BEGIN
    BEGIN TRANSACTION;

    -- ───────────── AppRole.Id et RoleId ─────────────
    IF COL_LENGTH('dbo.AppRole', 'Id') IS NULL
    BEGIN
        -- Clés étrangères vers AppRole, puis sa clé primaire (noms générés, différents selon les bases).
        DECLARE @role NVARCHAR(MAX) = N'';
        SELECT @role += N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';'
        FROM sys.foreign_keys WHERE referenced_object_id = OBJECT_ID('dbo.AppRole');
        SELECT @role += N'ALTER TABLE dbo.AppRole DROP CONSTRAINT ' + QUOTENAME(name) + N';'
        FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID('dbo.AppRole') AND type = 'PK';
        EXEC sys.sp_executesql @role;

        ALTER TABLE dbo.AppRole ADD Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppRole PRIMARY KEY;
        ALTER TABLE dbo.AppRole ADD CONSTRAINT UQ_AppRole_Code UNIQUE (Code);
        ALTER TABLE dbo.ExternalDocumentType ADD CONSTRAINT FK_ExternalDocumentType_UploadRole FOREIGN KEY (UploadRole) REFERENCES dbo.AppRole(Code);

        ALTER TABLE dbo.UtilisateursApp DROP CONSTRAINT CK_UtilisateursApp_RoleRequired;
        ALTER TABLE dbo.UtilisateursApp ADD RoleId INT NULL;
        ALTER TABLE dbo.PreassignedRole ADD RoleId INT NULL;
        EXEC (N'
        UPDATE u SET RoleId = r.Id FROM dbo.UtilisateursApp u JOIN dbo.AppRole r ON r.Code = u.RoleApp;
        UPDATE p SET RoleId = r.Id FROM dbo.PreassignedRole p JOIN dbo.AppRole r ON r.Code = p.RoleCode;
        ALTER TABLE dbo.UtilisateursApp DROP COLUMN RoleApp;
        ALTER TABLE dbo.PreassignedRole DROP COLUMN RoleCode;
        ALTER TABLE dbo.PreassignedRole ALTER COLUMN RoleId INT NOT NULL;');
        EXEC (N'
        ALTER TABLE dbo.UtilisateursApp ADD
            CONSTRAINT FK_UtilisateursApp_Role FOREIGN KEY (RoleId) REFERENCES dbo.AppRole(Id),
            CONSTRAINT CK_UtilisateursApp_RoleRequired CHECK (RoleId IS NOT NULL OR AccountStatus IN (''PENDING_APPROVAL'',''REJECTED''));
        ALTER TABLE dbo.PreassignedRole ADD CONSTRAINT FK_PreassignedRole_Role FOREIGN KEY (RoleId) REFERENCES dbo.AppRole(Id);');
    END;

    -- ───────────── Employe ─────────────
    CREATE TABLE dbo.Employe (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employe PRIMARY KEY,
        Matricule     VARCHAR(20)  NOT NULL CONSTRAINT UQ_Employe_Matricule UNIQUE,
        Nom           VARCHAR(100) NOT NULL,
        CompteWindows VARCHAR(256) NULL CONSTRAINT CK_Employe_CompteWindowsFormat CHECK (CompteWindows LIKE '_%\_%' AND CompteWindows NOT LIKE '%\%\%'),
        Email         VARCHAR(150) NULL,
        RoleMetier    VARCHAR(100) NULL,
        Actif         BIT          NOT NULL CONSTRAINT DF_Employe_Actif DEFAULT 1
    );
    CREATE UNIQUE INDEX UX_Employe_CompteWindows ON dbo.Employe(CompteWindows) WHERE CompteWindows IS NOT NULL;

    -- L'annuaire fait foi ; une adresse saisie par l'administrateur n'est reprise que si l'annuaire n'en a pas.
    -- Base de développement ayant déjà des comptes Windows dans UtilisateursApp : repris, avec leur domaine.
    DECLARE @compte NVARCHAR(200) = CASE WHEN COL_LENGTH('dbo.UtilisateursApp', 'CompteWindows') IS NULL THEN N'NULL'
        ELSE N'CASE WHEN u.CompteWindows LIKE ''%\%'' THEN u.CompteWindows ELSE ''SOPAL\'' + u.CompteWindows END' END;
    EXEC (N'
    INSERT INTO dbo.Employe (Matricule, Nom, CompteWindows, Email, RoleMetier, Actif)
    SELECT a.USR_0, a.INTUSR_0, ' + @compte + N', COALESCE(NULLIF(LTRIM(RTRIM(a.ADDEML_0)), ''''), u.Email), NULLIF(a.CODMET_0, ''''),
           CASE WHEN a.ENAFLG_0 = 2 THEN 1 ELSE 0 END
    FROM dbo.AUTILIS a LEFT JOIN dbo.UtilisateursApp u ON u.Matricule = a.USR_0
    ORDER BY a.USR_0;');

    -- ───────────── Clés étrangères vers AUTILIS ─────────────
    -- Noms générés, différents selon les bases : supprimées puis recréées à l'identique vers Employe(Matricule).
    DECLARE @supprimer NVARCHAR(MAX) = N'', @recreer NVARCHAR(MAX) = N'';
    SELECT @supprimer += N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(f.parent_object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(f.name) + N';',
           @recreer   += CASE WHEN f.parent_object_id IN (OBJECT_ID('dbo.UtilisateursApp'), OBJECT_ID('dbo.PreassignedRole')) THEN N''
                              ELSE N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(f.parent_object_id)) + N' WITH CHECK ADD CONSTRAINT ' + QUOTENAME(f.name)
                                   + N' FOREIGN KEY (' + QUOTENAME(COL_NAME(c.parent_object_id, c.parent_column_id)) + N') REFERENCES dbo.Employe(Matricule);' END
    FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id = f.object_id
    WHERE f.referenced_object_id = OBJECT_ID('dbo.AUTILIS');
    EXEC sys.sp_executesql @supprimer;
    EXEC sys.sp_executesql @recreer;

    -- ───────────── EmployeId ─────────────
    ALTER TABLE dbo.UtilisateursApp ADD EmployeId INT NULL;
    ALTER TABLE dbo.PreassignedRole ADD EmployeId INT NULL;
    EXEC (N'
    UPDATE u SET EmployeId = e.Id FROM dbo.UtilisateursApp u JOIN dbo.Employe e ON e.Matricule = u.Matricule;
    UPDATE p SET EmployeId = e.Id FROM dbo.PreassignedRole p JOIN dbo.Employe e ON e.Matricule = p.Matricule;');

    -- ───────────── Colonnes copiées de l'annuaire ─────────────
    -- Un compte actif a un mot de passe OU un compte Windows : la règle porte sur deux tables, l'application la contrôle.
    ALTER TABLE dbo.UtilisateursApp DROP CONSTRAINT IF EXISTS CK_UtilisateursApp_PasswordWhenActive;
    ALTER TABLE dbo.UtilisateursApp DROP CONSTRAINT IF EXISTS CK_UtilisateursApp_ConnexionWhenActive;
    ALTER TABLE dbo.UtilisateursApp DROP CONSTRAINT IF EXISTS CK_UtilisateursApp_CompteWindowsFormat;

    DECLARE @index NVARCHAR(MAX) = N'';
    SELECT @index += CASE WHEN i.is_primary_key = 1 OR i.is_unique_constraint = 1
                          THEN N'ALTER TABLE dbo.' + QUOTENAME(OBJECT_NAME(i.object_id)) + N' DROP CONSTRAINT ' + QUOTENAME(i.name) + N';'
                          ELSE N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.' + QUOTENAME(OBJECT_NAME(i.object_id)) + N';' END
    FROM sys.indexes i
    WHERE i.object_id IN (OBJECT_ID('dbo.UtilisateursApp'), OBJECT_ID('dbo.PreassignedRole'))
      AND EXISTS (SELECT 1 FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                  AND COL_NAME(ic.object_id, ic.column_id) IN ('Matricule', 'Email', 'CompteWindows'));
    EXEC sys.sp_executesql @index;

    DROP VIEW IF EXISTS dbo.V_AccesUtilisateurs;
    ALTER TABLE dbo.UtilisateursApp DROP COLUMN Matricule, NomComplet, Email, IntituleMetier;
    ALTER TABLE dbo.UtilisateursApp DROP COLUMN IF EXISTS CompteWindows;
    ALTER TABLE dbo.PreassignedRole DROP COLUMN Matricule;

    ALTER TABLE dbo.UtilisateursApp ALTER COLUMN EmployeId INT NOT NULL;
    ALTER TABLE dbo.PreassignedRole ALTER COLUMN EmployeId INT NOT NULL;
    EXEC (N'
    ALTER TABLE dbo.UtilisateursApp ADD
        CONSTRAINT UQ_UtilisateursApp_Employe UNIQUE (EmployeId),
        CONSTRAINT FK_UtilisateursApp_Employe FOREIGN KEY (EmployeId) REFERENCES dbo.Employe(Id);
    ALTER TABLE dbo.PreassignedRole ADD
        CONSTRAINT PK_PreassignedRole PRIMARY KEY (EmployeId),
        CONSTRAINT FK_PreassignedRole_Employe FOREIGN KEY (EmployeId) REFERENCES dbo.Employe(Id);');

    DROP TABLE dbo.AUTILIS;

    COMMIT TRANSACTION;
END
GO

-- ───────────── Vue de contrôle ─────────────
-- Lecture seule : chaque employé, son rôle dans SopalTrace et sa façon de se connecter.
CREATE OR ALTER VIEW dbo.V_AccesUtilisateurs AS
SELECT e.Matricule,
       e.Nom,
       e.CompteWindows,                 -- 'SOPAL\prenom.nom' ; NULL = pas de compte du domaine
       e.Email,
       e.RoleMetier,                    -- rôle dans Sopal (ERP) : information, ne donne aucun droit
       r.Code AS RoleSopalTrace,        -- NULL = aucun accès
       CASE WHEN e.Actif = 0 OR u.Id IS NULL OR u.AccountStatus <> 'ACTIVE' THEN 'AUCUNE'
            WHEN e.CompteWindows IS NULL THEN 'FORMULAIRE'
            WHEN r.Code = 'ADMIN'        THEN 'WINDOWS ET FORMULAIRE'
            ELSE 'WINDOWS' END AS Connexion,
       u.AccountStatus AS Statut,       -- NULL = pas de compte SopalTrace
       e.Actif,
       u.DateDerniereConnexion
FROM dbo.Employe e
LEFT JOIN dbo.UtilisateursApp u ON u.EmployeId = e.Id
LEFT JOIN dbo.AppRole r ON r.Id = u.RoleId;
GO
