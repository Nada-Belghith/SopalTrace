-- =================================================================================
-- Migration 2026-12-17 : indicateurs de performance (module Sopal.Performance) et écran « Performance ».
--   - PerfRequete : requêtes par route et par minute (nombre, erreurs, durées) ; PerfSysteme : état du serveur par minute.
--     L'application les remplit chaque minute et efface les mesures de plus de 90 jours.
--   - Droit « Performance » : donné au profil SUPERADMIN s'il existe, sinon à ADMIN.
-- Après 2026-12-16_Journaux.sql. Application arrêtée, base sauvegardée, puis démarrer la nouvelle version. Rejouable.
-- =================================================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
SET NOCOUNT ON;
GO
USE SopalTraceDB;
GO

IF OBJECT_ID('dbo.PerfRequete') IS NULL
BEGIN
    CREATE TABLE dbo.PerfRequete (
        Id            BIGINT IDENTITY(1,1) PRIMARY KEY,
        Minute        DATETIME2(0) NOT NULL,
        Methode       VARCHAR(10)  NOT NULL,
        Route         VARCHAR(300) NOT NULL,
        Nombre        INT    NOT NULL,
        Erreurs5xx    INT    NOT NULL,
        Erreurs4xx    INT    NOT NULL,
        DureeTotaleMs BIGINT NOT NULL,
        DureeMaxMs    INT    NOT NULL,
        H00 INT NOT NULL, H01 INT NOT NULL, H02 INT NOT NULL, H03 INT NOT NULL, H04 INT NOT NULL, H05 INT NOT NULL,
        H06 INT NOT NULL, H07 INT NOT NULL, H08 INT NOT NULL, H09 INT NOT NULL, H10 INT NOT NULL
    );
    CREATE INDEX IX_PerfRequete_Minute ON dbo.PerfRequete (Minute);
END;
IF OBJECT_ID('dbo.PerfSysteme') IS NULL
BEGIN
    CREATE TABLE dbo.PerfSysteme (
        Id              BIGINT IDENTITY(1,1) PRIMARY KEY,
        Minute          DATETIME2(0) NOT NULL,
        Serveur         VARCHAR(100) NOT NULL,
        CpuPourcent     FLOAT NOT NULL,
        MemoireMo       INT   NOT NULL,
        TasGcMo         INT   NOT NULL,
        Threads         INT   NOT NULL,
        FileAttente     INT   NOT NULL,
        RequetesEnCours INT   NOT NULL
    );
    CREATE INDEX IX_PerfSysteme_Minute ON dbo.PerfSysteme (Minute);
END;
GO

BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Module WHERE Code = 'PERFORMANCE')
INSERT INTO dbo.Module (Code, Libelle) VALUES
('PERFORMANCE', N'Performance');

DECLARE @nouveau BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.Droit WHERE Code = 'PERFORMANCE.CONSULTER') THEN 0 ELSE 1 END;

INSERT INTO dbo.Droit (ModuleId, Code, Libelle)
SELECT m.Id, d.Code, d.Libelle
FROM (VALUES
    (1, 'PERFORMANCE', 'PERFORMANCE.CONSULTER', N'Consulter les indicateurs de performance de l''application')
) AS d (Ordre, Module, Code, Libelle)
JOIN dbo.Module m ON m.Code = d.Module
WHERE NOT EXISTS (SELECT 1 FROM dbo.Droit x WHERE x.Code = d.Code);

-- Rejouée, la migration ne redonne pas un droit retiré depuis à l'écran (@nouveau).
INSERT INTO dbo.RoleDroit (RoleId, DroitId)
SELECT r.Id, d.Id
FROM (VALUES
    ('ADMIN', 'PERFORMANCE.CONSULTER')
) AS a (RoleCode, DroitCode)
JOIN dbo.Droit d ON d.Code = a.DroitCode
JOIN dbo.AppRole r ON r.Code = CASE WHEN EXISTS (SELECT 1 FROM dbo.AppRole s WHERE s.Code = 'SUPERADMIN' AND s.Active = 1) THEN 'SUPERADMIN' ELSE a.RoleCode END
WHERE @nouveau = 1;

COMMIT TRANSACTION;
GO
