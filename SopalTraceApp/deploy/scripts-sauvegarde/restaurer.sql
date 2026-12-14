-- =============================================================================
-- Restaure la base SopalTrace dans une AUTRE base, à partir des sauvegardes enregistrées par SQL Server :
-- dernière sauvegarde complète, puis tous les journaux qui la suivent. Ne remplace jamais une base existante.
--
-- Réglages lus dans les variables d'environnement SOPAL_BASE, SOPAL_CIBLE, SOPAL_JUSQUA et SOPAL_SUPPRIMER.
-- Test de restauration (automatique, chaque semaine) : la copie est contrôlée puis supprimée.
--   SOPAL_CIBLE=SopalTraceDB_TestRestauration  SOPAL_JUSQUA=MAINTENANT  SOPAL_SUPPRIMER=1
-- Vraie restauration (incident) : la copie est gardée ; voir INSTALLATION.md, « Restaurer la base ».
--   SOPAL_CIBLE=SopalTraceDB_Restauree  SOPAL_JUSQUA=2026-12-14 10:30  SOPAL_SUPPRIMER=0
--
--   JUSQUA : MAINTENANT = état le plus récent ; sinon date et heure du serveur SQL (juste avant une erreur de manipulation).
-- La première erreur arrête tout, avec un code de sortie non nul (sqlcmd -b).
-- =============================================================================
SET NOCOUNT ON;

DECLARE @base sysname = N'$(SOPAL_BASE)', @cible sysname = N'$(SOPAL_CIBLE)', @supprimer bit = $(SOPAL_SUPPRIMER),
        -- datetime : STOPAT refuse une variable datetime2.
        @jusqua datetime = CONVERT(datetime, NULLIF(N'$(SOPAL_JUSQUA)', N'MAINTENANT'), 120),
        @sql nvarchar(max);

BEGIN TRY
    IF @cible = @base
        THROW 50010, N'La copie doit porter un autre nom que la base en service.', 1;
    IF DB_ID(@cible) IS NOT NULL
    BEGIN
        -- Reste d'un test interrompu : seul un test (copie supprimée à la fin) a le droit de la remplacer.
        IF @supprimer = 1 AND @cible LIKE N'%[_]TestRestauration'
        BEGIN
            SET @sql = CASE WHEN DATABASEPROPERTYEX(@cible, 'Status') = 'ONLINE'
                            THEN N'ALTER DATABASE ' + QUOTENAME(@cible) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; ' ELSE N'' END
                     + N'DROP DATABASE ' + QUOTENAME(@cible) + N';';
            EXEC (@sql);
        END
        ELSE
            THROW 50011, N'Une base porte déjà le nom de la copie : choisir un autre nom (aucune base n''est remplacée).', 1;
    END

    -- 1. Dernière sauvegarde complète terminée avant l'heure demandée.
    DECLARE @complete int, @fichier nvarchar(260), @dernierLsn numeric(25, 0), @fin datetime, @guid uniqueidentifier, @branche uniqueidentifier;
    SELECT TOP (1) @complete = s.backup_set_id, @fichier = m.physical_device_name, @dernierLsn = s.last_lsn, @fin = s.backup_finish_date,
           @guid = s.database_guid, @branche = s.last_recovery_fork_guid
    FROM msdb.dbo.backupset s
    JOIN msdb.dbo.backupmediafamily m ON m.media_set_id = s.media_set_id
    WHERE s.database_name = @base AND s.type = 'D' AND s.is_copy_only = 0
      AND (@jusqua IS NULL OR s.backup_finish_date <= @jusqua)
    ORDER BY s.backup_finish_date DESC;

    IF @complete IS NULL
        THROW 50012, N'Aucune sauvegarde complète enregistrée pour cette base (avant l''heure demandée).', 1;
    PRINT N'Sauvegarde complète : ' + @fichier + N' (' + CONVERT(nvarchar(19), @fin, 120) + N')';

    -- Fichiers de la copie : dossiers par défaut de l'instance, noms préfixés par la copie (jamais ceux de la base en service).
    DECLARE @donnees nvarchar(260) = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(260)),
            @journaux nvarchar(260) = CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(260)),
            @deplacements nvarchar(max);
    SELECT @deplacements = STRING_AGG(CAST(N'MOVE N''' + REPLACE(f.logical_name, N'''', N'''''') + N''' TO N'''
            + CASE f.file_type WHEN 'L' THEN @journaux ELSE @donnees END
            + REPLACE(@cible + N'_' + f.logical_name, N'''', N'''''')
            + CASE f.file_type WHEN 'L' THEN N'.ldf' ELSE N'.mdf' END + N'''' AS nvarchar(max)), N', ')
    FROM msdb.dbo.backupfile f
    WHERE f.backup_set_id = @complete;

    SET @sql = N'RESTORE DATABASE ' + QUOTENAME(@cible) + N' FROM DISK = @f WITH NORECOVERY, CHECKSUM, ' + @deplacements + N';';
    EXEC sp_executesql @sql, N'@f nvarchar(260)', @f = @fichier;

    -- 2. Journaux qui suivent, dans l'ordre et sans trou ; le dernier s'arrête à l'heure demandée. Seulement ceux de la même
    --    base et de la même branche d'historique : après une restauration, l'ancienne base a laissé ses propres journaux.
    DECLARE @journal nvarchar(260), @premierLsn numeric(25, 0), @finLsn numeric(25, 0), @finJournal datetime,
            @nbJournaux int = 0, @etat datetime = @fin;
    DECLARE journaux CURSOR LOCAL FAST_FORWARD FOR
        SELECT m.physical_device_name, s.first_lsn, s.last_lsn, s.backup_finish_date
        FROM msdb.dbo.backupset s
        JOIN msdb.dbo.backupmediafamily m ON m.media_set_id = s.media_set_id
        WHERE s.database_name = @base AND s.type = 'L' AND s.last_lsn > @dernierLsn
          AND s.database_guid = @guid AND s.last_recovery_fork_guid = @branche
        ORDER BY s.first_lsn;
    OPEN journaux;
    FETCH NEXT FROM journaux INTO @journal, @premierLsn, @finLsn, @finJournal;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        IF @premierLsn > @dernierLsn
            THROW 50013, N'Chaîne des journaux interrompue (une sauvegarde du journal manque) : restauration impossible au-delà.', 1;
        IF @jusqua IS NULL OR @finJournal < @jusqua
        BEGIN
            RESTORE LOG @cible FROM DISK = @journal WITH NORECOVERY, CHECKSUM;
            SET @etat = @finJournal;
        END
        ELSE
        BEGIN
            RESTORE LOG @cible FROM DISK = @journal WITH NORECOVERY, CHECKSUM, STOPAT = @jusqua;
            SET @etat = @jusqua;
        END
        SET @nbJournaux += 1;
        SET @dernierLsn = @finLsn;
        IF @jusqua IS NOT NULL AND @finJournal >= @jusqua BREAK;
        FETCH NEXT FROM journaux INTO @journal, @premierLsn, @finLsn, @finJournal;
    END
    CLOSE journaux;
    DEALLOCATE journaux;

    RESTORE DATABASE @cible WITH RECOVERY;
    PRINT N'Journaux appliqués : ' + CAST(@nbJournaux AS nvarchar(10)) + N' ; état de la base au ' + CONVERT(nvarchar(19), @etat, 120);
    IF @jusqua IS NOT NULL AND @etat < @jusqua
        PRINT N'Attention : aucune sauvegarde ne va jusqu''à l''heure demandée ; la copie s''arrête à la dernière sauvegarde.';

    -- 3. Contrôle de la copie : intégrité physique et logique, puis quelques chiffres à comparer avec la base en service.
    SET @sql = N'DBCC CHECKDB (' + QUOTENAME(@cible) + N') WITH NO_INFOMSGS;';
    EXEC (@sql);

    DECLARE @employes int, @lignesAudit int;
    SET @sql = N'SELECT @e = (SELECT COUNT(*) FROM ' + QUOTENAME(@cible) + N'.dbo.Employe), '
        + N'@a = (SELECT COUNT(*) FROM ' + QUOTENAME(@cible) + N'.dbo.AuditLog);';
    EXEC sp_executesql @sql, N'@e int OUTPUT, @a int OUTPUT', @e = @employes OUTPUT, @a = @lignesAudit OUTPUT;
    PRINT N'Contrôle de la copie réussi : ' + CAST(@employes AS nvarchar(10)) + N' employés, '
        + CAST(@lignesAudit AS nvarchar(10)) + N' lignes d''audit.';

    IF @supprimer = 1
    BEGIN
        SET @sql = N'ALTER DATABASE ' + QUOTENAME(@cible) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@cible) + N';';
        EXEC (@sql);
        PRINT N'Test de restauration réussi : copie supprimée.';
    END
    ELSE
        PRINT N'Restauration réussie dans la base ' + @cible + N'.';
END TRY
BEGIN CATCH
    IF CURSOR_STATUS('local', 'journaux') >= -1 DEALLOCATE journaux;
    -- Un test ne laisse pas de copie à moitié restaurée ; une vraie restauration la garde, pour l'examiner.
    IF @supprimer = 1 AND DB_ID(@cible) IS NOT NULL AND @cible <> @base AND ERROR_NUMBER() NOT IN (50010, 50011)
    BEGIN
        SET @sql = CASE WHEN DATABASEPROPERTYEX(@cible, 'Status') = 'ONLINE'
                        THEN N'ALTER DATABASE ' + QUOTENAME(@cible) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; ' ELSE N'' END
                 + N'DROP DATABASE ' + QUOTENAME(@cible) + N';';
        EXEC (@sql);
    END;
    THROW;
END CATCH
