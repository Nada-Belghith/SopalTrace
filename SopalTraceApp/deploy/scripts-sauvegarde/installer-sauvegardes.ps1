# Installe les sauvegardes automatiques de SopalTrace sur un serveur Windows (hébergement IIS).
# SQL Server Express n'a pas d'Agent SQL : ce sont des tâches du Planificateur de tâches Windows qui lancent sauvegarde.ps1.
#
# À lancer UNE FOIS, dans PowerShell « Exécuter en tant qu'administrateur », par un compte administrateur de SQL Server :
#   .\installer-sauvegardes.ps1 -Dossier 'D:\Sauvegardes\SopalTrace' -CopieVers '\\serveur-fichiers\Sauvegardes\SopalTrace'
#
# Ce que fait le script (rejouable : relancé, il remet les mêmes réglages) :
#   1. crée le dossier des sauvegardes et y donne l'écriture au compte du service SQL Server ;
#   2. donne au compte des tâches (SYSTEM) les seuls droits SQL utiles : propriétaire de la base SopalTrace (sauvegarde,
#      et, dans la copie de test qui en hérite, contrôle puis suppression), créer la copie, lire l'historique des sauvegardes ;
#   3. passe la base en mode de récupération FULL : sans cela, on ne peut revenir qu'à la dernière sauvegarde complète ;
#   4. crée trois tâches : sauvegarde complète chaque nuit, journal toutes les 15 minutes, test de restauration chaque dimanche ;
#   5. lance une sauvegarde complète puis un test de restauration tout de suite, avec le compte des tâches :
#      un droit manquant se voit dès l'installation.
param(
    [string]$Instance = 'localhost\SQLEXPRESS',
    [string]$Base = 'SopalTraceDB',
    [string]$Dossier = 'D:\Sauvegardes\SopalTrace',
    # Partage réseau ou autre disque. Les tâches tournent sous SYSTEM : sur un partage, donner l'écriture au compte
    # ordinateur du serveur (DOMAINE\NOMSERVEUR$).
    [string]$CopieVers = '',
    [int]$JoursConservation = 14,
    [string]$HeureComplete = '01:00',
    [int]$MinutesJournal = 15,
    # Compte SQL de l'API (celui de la chaîne de connexion) : reçoit la lecture de l'historique des sauvegardes, pour
    # que /api/health signale une sauvegarde en retard. Vide = ne rien donner (l'API utilise déjà un compte administrateur).
    [string]$CompteApplication = ''
)
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
# Nom du compte SYSTEM dans la langue de Windows (« AUTORITE NT\Système » sur un serveur en français).
$compteTaches = ([Security.Principal.SecurityIdentifier]'S-1-5-18').Translate([Security.Principal.NTAccount]).Value

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Lancer PowerShell en tant qu''administrateur.' }
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { throw 'sqlcmd introuvable : installer les outils en ligne de commande de SQL Server.' }

function Invoke-Sql([string]$Requete) {
    $ErrorActionPreference = 'Continue'  # sinon Windows PowerShell 5.1 s'arrête si sqlcmd écrit sur stderr ; échec lu au code retour
    $sortie = & sqlcmd -S $Instance -E -C -b -I -h -1 -W -Q "SET NOCOUNT ON; $Requete" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "SQL Server a refusé : $($sortie | Out-String)" }
    return ($sortie | Out-String).Trim()
}

Write-Host '== 1. Dossier des sauvegardes'
New-Item -ItemType Directory -Force -Path $Dossier | Out-Null
$compteService = Invoke-Sql "SELECT service_account FROM sys.dm_server_services WHERE servicename LIKE 'SQL Server (%'"
& icacls $Dossier /grant "${compteService}:(OI)(CI)M" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Impossible de donner l'écriture sur $Dossier à $compteService." }
Write-Host "   $Dossier (écriture pour $compteService)"
if ($CopieVers -and -not (Test-Path $CopieVers)) { Write-Warning "Copie hors serveur injoignable pour l'instant : $CopieVers" }

Write-Host '== 2. Droits SQL du compte des tâches'
$b = $Base.Replace(']', ']]')
Invoke-Sql @"
USE master;
IF SUSER_ID(N'$compteTaches') IS NULL CREATE LOGIN [$compteTaches] FROM WINDOWS;
-- Créer (restaurer) la copie de test, et relire une sauvegarde (RESTORE VERIFYONLY) ; pas de rôle serveur plus large.
GRANT CREATE ANY DATABASE TO [$compteTaches];
USE [$b];
IF USER_ID(N'$compteTaches') IS NULL CREATE USER [$compteTaches] FOR LOGIN [$compteTaches];
-- Propriétaire de cette base seulement : la copie de test reprend ses utilisateurs, le compte des tâches peut donc y lire
-- les tables (contrôle), lancer DBCC CHECKDB et la supprimer. Aucun droit sur les autres bases.
ALTER ROLE db_owner ADD MEMBER [$compteTaches];
USE msdb;
IF USER_ID(N'$compteTaches') IS NULL CREATE USER [$compteTaches] FOR LOGIN [$compteTaches];
GRANT SELECT ON dbo.backupset TO [$compteTaches];
GRANT SELECT ON dbo.backupmediafamily TO [$compteTaches];
GRANT SELECT ON dbo.backupfile TO [$compteTaches];
"@ | Out-Null
if ($CompteApplication) {
    $a = $CompteApplication.Replace(']', ']]')
    Invoke-Sql "USE msdb; IF USER_ID(N'$a') IS NULL CREATE USER [$a] FOR LOGIN [$a]; GRANT SELECT ON dbo.backupset TO [$a]; GRANT SELECT ON dbo.restorehistory TO [$a];" | Out-Null
    Write-Host "   lecture de l'historique des sauvegardes pour $CompteApplication"
}

Write-Host '== 3. Mode de récupération FULL'
Invoke-Sql "IF (SELECT recovery_model_desc FROM sys.databases WHERE name = N'$($Base.Replace("'", "''"))') <> 'FULL' ALTER DATABASE [$b] SET RECOVERY FULL;" | Out-Null
Write-Host "   $Base peut être restaurée à la minute près (journal toutes les $MinutesJournal minutes)"

Write-Host '== 4. Tâches planifiées'
function Register-Tache([string]$Nom, [string]$Type, $Declencheur) {
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$ici\sauvegarde.ps1`" -Type $Type -Instance `"$Instance`" -Base `"$Base`" " +
                 "-Dossier `"$Dossier`" -JoursConservation $JoursConservation"
    if ($CopieVers) { $arguments += " -CopieVers `"$CopieVers`"" }
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments -WorkingDirectory $ici
    $reglages = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Hours 3)
    $principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest
    Register-ScheduledTask -TaskPath '\SopalTrace\' -TaskName $Nom -Action $action -Trigger $Declencheur -Settings $reglages `
        -Principal $principal -Description "SopalTrace : $Nom ($Base). Journal : $Dossier\journal-sauvegardes.txt" -Force | Out-Null
    Write-Host "   \SopalTrace\$Nom"
}
Register-Tache 'Sauvegarde complète' 'Complete' (New-ScheduledTaskTrigger -Daily -At $HeureComplete)
$journal = New-ScheduledTaskTrigger -Once -At (Get-Date).Date -RepetitionInterval (New-TimeSpan -Minutes $MinutesJournal)
Register-Tache 'Sauvegarde du journal' 'Journal' $journal
Register-Tache 'Test de restauration' 'TestRestauration' (New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At '03:00')

Write-Host '== 5. Première sauvegarde complète et premier test de restauration (compte des tâches)'
foreach ($tache in 'Sauvegarde complète', 'Test de restauration') {
    Start-ScheduledTask -TaskPath '\SopalTrace\' -TaskName $tache
    do { Start-Sleep -Seconds 3 } while ((Get-ScheduledTask -TaskPath '\SopalTrace\' -TaskName $tache).State -eq 'Running')
    $resultat = (Get-ScheduledTaskInfo -TaskPath '\SopalTrace\' -TaskName $tache).LastTaskResult
    Get-Content (Join-Path $Dossier 'journal-sauvegardes.txt') -Tail 1 -Encoding UTF8
    if ($resultat -ne 0) { throw "« $tache » a échoué (code $resultat) : voir le journal ci-dessus." }
}
Write-Host 'Sauvegardes automatiques installées.' -ForegroundColor Green
