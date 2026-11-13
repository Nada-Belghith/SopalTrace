-- =================================================================================
-- Migration 2026-11-08 : contrôle des réceptions au scan du magasin et demandes de scan de l'opérateur.
--   * Reception (copie Sage) : n° de réception = n° de lot d'un composant acheté, statut Q / A / AD / R.
--   * Mag_PreparationOF_Lot.StatutReception : statut de la réception au moment du scan.
--   * Mag_DemandeScan : articles de la nomenclature demandés au magasin par l'opérateur.
--   * NatureArticle.PlanGenerique retirée (colonne jamais utilisée).
-- Rejouable, rien n'est supprimé. Compatible SQL Server 2016.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO
USE SopalTraceDB;
GO

IF COL_LENGTH('dbo.Mag_PreparationOF_Lot', 'StatutReception') IS NULL
    ALTER TABLE dbo.Mag_PreparationOF_Lot ADD StatutReception VARCHAR(2) NULL;
GO

IF OBJECT_ID('dbo.Reception', 'U') IS NULL
CREATE TABLE dbo.Reception (
    NumeroReception VARCHAR(100) NOT NULL,
    CodeArticle     VARCHAR(30)  NOT NULL REFERENCES dbo.Article(CodeArticle),
    DateReception   DATETIME2(3) NULL,
    Quantite        DECIMAL(18,3) NULL,
    StatutControle  VARCHAR(2)   NOT NULL DEFAULT 'Q' CHECK (StatutControle IN ('Q','A','AD','R')),
    CONSTRAINT PK_Reception PRIMARY KEY (NumeroReception, CodeArticle)
);
GO

IF OBJECT_ID('dbo.Mag_DemandeScan', 'U') IS NULL
CREATE TABLE dbo.Mag_DemandeScan (
    Id                 UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
    NumeroOF           VARCHAR(30)  NOT NULL REFERENCES dbo.MFGHEAD_OrdreFabrication(NumeroOF),
    CodeArticle        VARCHAR(30)  NOT NULL REFERENCES dbo.Article(CodeArticle),
    PosteCode          VARCHAR(30)  NULL,
    MatriculeDemandeur VARCHAR(20)  NOT NULL REFERENCES dbo.AUTILIS(USR_0),
    DateDemande        DATETIME2(3) NOT NULL DEFAULT SYSDATETIME(),
    Statut             VARCHAR(20)  NOT NULL DEFAULT 'EN_ATTENTE' CHECK (Statut IN ('EN_ATTENTE','SERVIE')),
    DateServie         DATETIME2(3) NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_MagDemandeScan_EnAttente')
    CREATE UNIQUE INDEX UX_MagDemandeScan_EnAttente ON dbo.Mag_DemandeScan (NumeroOF, CodeArticle) WHERE Statut = 'EN_ATTENTE';
GO

-- NatureArticle.PlanGenerique : jamais utilisée (aucune nature « générique » n'a d'opération), retirée.
IF COL_LENGTH('dbo.NatureArticle', 'PlanGenerique') IS NOT NULL
BEGIN
    DECLARE @contrainte SYSNAME = (SELECT dc.name FROM sys.default_constraints dc
        JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
        WHERE dc.parent_object_id = OBJECT_ID('dbo.NatureArticle') AND c.name = 'PlanGenerique');
    IF @contrainte IS NOT NULL EXEC('ALTER TABLE dbo.NatureArticle DROP CONSTRAINT [' + @contrainte + ']');
    ALTER TABLE dbo.NatureArticle DROP COLUMN PlanGenerique;
END
GO

PRINT 'Migration réceptions et demandes magasin appliquée.';
GO
