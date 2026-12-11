-- =================================================================================
-- Migration 2026-12-14 : droits de créer et de supprimer un rôle (écran « Rôles et droits »), donnés à l'administrateur.
-- Après 2026-12-13_DroitsParAction.sql. Application arrêtée, base sauvegardée, puis démarrer la nouvelle version.
-- Rejouable.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

BEGIN TRANSACTION;

INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
SELECT m.Id, d.Code, d.Libelle
FROM (VALUES
    (1, 'ROLES_DROITS', 'ROLES_DROITS.CREER', N'Créer'),
    (2, 'ROLES_DROITS', 'ROLES_DROITS.SUPPRIMER', N'Supprimer')
) AS d (Ordre, Module, Code, Libelle)
JOIN dbo.Module m ON m.Code = d.Module
WHERE NOT EXISTS (SELECT 1 FROM dbo.Droit x WHERE x.Code = d.Code)
ORDER BY d.Ordre;

INSERT INTO dbo.RoleDroit (RoleId, DroitId)
SELECT r.Id, d.Id
FROM (VALUES
    ('ADMIN', 'ROLES_DROITS.CREER'),
    ('ADMIN', 'ROLES_DROITS.SUPPRIMER')
) AS a (RoleCode, DroitCode)
JOIN dbo.AppRole r ON r.Code = a.RoleCode
JOIN dbo.Droit d ON d.Code = a.DroitCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.RoleDroit x WHERE x.RoleId = r.Id AND x.DroitId = d.Id);

COMMIT TRANSACTION;
GO
