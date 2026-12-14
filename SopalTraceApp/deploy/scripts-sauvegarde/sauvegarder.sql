-- =============================================================================
-- Sauvegarde de la base SopalTrace, vérifiée aussitôt écrite.
-- Lancé par sauvegarde.ps1 (Windows) ou sauvegarde.sh (Docker), jamais à la main en temps normal.
--
-- Réglages lus dans les variables d'environnement (un chemin « C:\... » passe mal par « sqlcmd -v ») :
--   SOPAL_BASE=SopalTraceDB  SOPAL_DOSSIER=D:\Sauvegardes  SOPAL_TYPE=COMPLETE   puis   sqlcmd -b -i sauvegarder.sql
--
--   TYPE = COMPLETE : toute la base (une fois par jour)
--          JOURNAL  : les modifications depuis la sauvegarde précédente (toutes les 15 minutes) ;
--                     sans objet si la base est en mode SIMPLE ; devient COMPLETE s'il n'y a encore aucune
--                     sauvegarde complète depuis le passage en mode FULL (sinon la chaîne serait inutilisable).
--   DOSSIER = dossier vu par SQL Server (dans Docker : /var/opt/mssql/backup).
-- Une erreur arrête le script avec un code de sortie non nul (-b) : la tâche planifiée apparaît en échec.
-- =============================================================================
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @base sysname = N'$(SOPAL_BASE)', @dossier nvarchar(260) = N'$(SOPAL_DOSSIER)', @type varchar(10) = UPPER('$(SOPAL_TYPE)');

IF DB_ID(@base) IS NULL
    THROW 50001, N'Base introuvable.', 1;
IF @type NOT IN ('COMPLETE', 'JOURNAL')
    THROW 50002, N'TYPE doit valoir COMPLETE ou JOURNAL.', 1;

IF @type = 'JOURNAL'
BEGIN
    IF (SELECT recovery_model_desc FROM sys.databases WHERE name = @base) = 'SIMPLE'
    BEGIN
        PRINT N'Base en mode SIMPLE : pas de sauvegarde du journal (seules les sauvegardes complètes comptent).';
        RETURN;
    END
    -- Les journaux ne servent qu'à la suite d'une sauvegarde complète DE CETTE BASE-CI. Complète à la place :
    --   - aucune sauvegarde complète depuis le passage en mode FULL (last_log_backup_lsn vide) ;
    --   - base restaurée depuis la dernière complète (autre identifiant ou autre branche d'historique) : sinon le test
    --     de restauration mélangerait les journaux de l'ancienne et de la nouvelle base.
    DECLARE @guid uniqueidentifier, @branche uniqueidentifier, @lsn numeric(25, 0);
    SELECT @guid = database_guid, @branche = recovery_fork_guid, @lsn = last_log_backup_lsn
    FROM sys.database_recovery_status WHERE database_id = DB_ID(@base);
    IF @lsn IS NULL OR NOT EXISTS (
        SELECT 1 FROM msdb.dbo.backupset s
        WHERE s.backup_set_id = (SELECT MAX(backup_set_id) FROM msdb.dbo.backupset
                                 WHERE database_name = @base AND type = 'D' AND is_copy_only = 0)
          AND s.database_guid = @guid AND s.last_recovery_fork_guid = @branche)
    BEGIN
        PRINT N'Pas de sauvegarde complète de la base actuelle (nouvelle installation ou base restaurée) : sauvegarde complète à la place.';
        SET @type = 'COMPLETE';
    END
END

DECLARE @separateur nchar(1) = CASE WHEN CHARINDEX(N'/', @dossier) > 0 THEN N'/' ELSE N'\' END;
IF RIGHT(@dossier, 1) NOT IN (N'/', N'\') SET @dossier += @separateur;

-- Nom horodaté : un fichier par sauvegarde, jamais écrasé ; l'ordre alphabétique est l'ordre chronologique.
DECLARE @fichier nvarchar(400) = @dossier + @base + N'_' + @type + N'_' + FORMAT(SYSDATETIME(), 'yyyyMMdd_HHmmss')
    + CASE @type WHEN 'COMPLETE' THEN N'.bak' ELSE N'.trn' END;
DECLARE @nom nvarchar(128) = @base + N' ' + @type + N' ' + FORMAT(SYSDATETIME(), 'yyyy-MM-dd HH:mm');

-- CHECKSUM : une page abîmée fait échouer la sauvegarde au lieu d'être copiée sans bruit.
-- Pas de COMPRESSION : non disponible avec SQL Server Express.
IF @type = 'COMPLETE'
    BACKUP DATABASE @base TO DISK = @fichier WITH CHECKSUM, INIT, NAME = @nom, STATS = 25;
ELSE
    BACKUP LOG @base TO DISK = @fichier WITH CHECKSUM, INIT, NAME = @nom;

-- Relecture complète du fichier : une sauvegarde qui ne se relit pas ne compte pas.
RESTORE VERIFYONLY FROM DISK = @fichier WITH CHECKSUM;

PRINT N'Sauvegarde vérifiée : ' + @fichier;
