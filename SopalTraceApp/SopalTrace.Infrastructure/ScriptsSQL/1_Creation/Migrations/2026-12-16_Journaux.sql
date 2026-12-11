-- =================================================================================
-- Migration 2026-12-16 : journal des modifications complet (module Sopal.Audit) et écran « Journaux ».
--   - AuditLog : opération, fonction, document concerné, adresse IP ; plus de lien vers Employe (l'historique reste entier
--     même si un employé quitte l'annuaire) ; accès refusés et téléchargements.
--   - JournalConnexions : adresse IP.
--   - Droit « Journaux » : donné au profil SUPERADMIN s'il existe, sinon à ADMIN.
-- Les lignes déjà écrites sont gardées telles quelles.
-- Après 2026-12-15_LibellesProfil.sql. Application arrêtée, base sauvegardée, puis démarrer la nouvelle version. Rejouable.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

BEGIN TRANSACTION;

DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'ALTER TABLE dbo.AuditLog DROP CONSTRAINT ' + QUOTENAME(name) + N';'
FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.AuditLog');
SELECT @sql += N'ALTER TABLE dbo.AuditLog DROP CONSTRAINT ' + QUOTENAME(name) + N';'
FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('dbo.AuditLog') AND definition LIKE '%Action]=%';
EXEC sys.sp_executesql @sql;

IF COL_LENGTH('dbo.AuditLog', 'UserId') IS NULL
BEGIN
    EXEC sys.sp_rename 'dbo.AuditLog.UserMatricule', 'UserId', 'COLUMN';
    ALTER TABLE dbo.AuditLog ALTER COLUMN UserId VARCHAR(100) NULL;
END;
IF COL_LENGTH('dbo.AuditLog', 'OperationId') IS NULL
    ALTER TABLE dbo.AuditLog ADD
        OperationId UNIQUEIDENTIFIER NULL,
        Operation   VARCHAR(150)  NULL,
        EntityLabel NVARCHAR(300) NULL,
        RootTable   VARCHAR(128)  NULL,
        RootId      VARCHAR(100)  NULL,
        RootLabel   NVARCHAR(300) NULL,
        IpAddress   VARCHAR(45)   NULL;
ALTER TABLE dbo.AuditLog ADD CONSTRAINT CK_AuditLog_Action CHECK (Action IN ('INSERT', 'UPDATE', 'DELETE', 'REFUS', 'EXPORT'));

IF COL_LENGTH('dbo.JournalConnexions', 'AdresseIp') IS NULL
    ALTER TABLE dbo.JournalConnexions ADD AdresseIp VARCHAR(45) NULL;

COMMIT TRANSACTION;
GO

IF INDEXPROPERTY(OBJECT_ID('dbo.AuditLog'), 'IX_AuditLog_Operation', 'IndexID') IS NULL CREATE INDEX IX_AuditLog_Operation ON dbo.AuditLog (OperationId, Id);
IF INDEXPROPERTY(OBJECT_ID('dbo.AuditLog'), 'IX_AuditLog_Root', 'IndexID') IS NULL CREATE INDEX IX_AuditLog_Root ON dbo.AuditLog (RootTable, RootId, Id);
IF INDEXPROPERTY(OBJECT_ID('dbo.AuditLog'), 'IX_AuditLog_User', 'IndexID') IS NULL CREATE INDEX IX_AuditLog_User ON dbo.AuditLog (UserId, Id);
IF INDEXPROPERTY(OBJECT_ID('dbo.AuditLog'), 'IX_AuditLog_Date', 'IndexID') IS NULL CREATE INDEX IX_AuditLog_Date ON dbo.AuditLog (OccurredAt);
GO

BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Module WHERE Code = 'JOURNAUX')
INSERT INTO dbo.Module (Code, Libelle) VALUES
('JOURNAUX', N'Journaux');

DECLARE @nouveau BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.Droit WHERE Code = 'JOURNAUX.CONSULTER') THEN 0 ELSE 1 END;

INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
SELECT m.Id, d.Code, d.Libelle
FROM (VALUES
    (1, 'JOURNAUX', 'JOURNAUX.CONSULTER', N'Consulter et exporter les modifications et les connexions')
) AS d (Ordre, Module, Code, Libelle)
JOIN dbo.Module m ON m.Code = d.Module
WHERE NOT EXISTS (SELECT 1 FROM dbo.Droit x WHERE x.Code = d.Code);

-- Rejouée, la migration ne redonne pas un droit retiré depuis à l'écran (@nouveau).
INSERT INTO dbo.RoleDroit (RoleId, DroitId)
SELECT r.Id, d.Id
FROM (VALUES
    ('ADMIN', 'JOURNAUX.CONSULTER')
) AS a (RoleCode, DroitCode)
JOIN dbo.Droit d ON d.Code = a.DroitCode
JOIN dbo.AppRole r ON r.Code = CASE WHEN EXISTS (SELECT 1 FROM dbo.AppRole s WHERE s.Code = 'SUPERADMIN' AND s.Active = 1) THEN 'SUPERADMIN' ELSE a.RoleCode END
WHERE @nouveau = 1;

COMMIT TRANSACTION;
GO
