# Sauvegarde de la base SopalTrace sur un serveur Windows (IIS), lancée par les tâches planifiées
# qu'installe installer-sauvegardes.ps1. Peut aussi se lancer à la main, par exemple avant une mise à jour :
#
#   .\sauvegarde.ps1 -Type Complete            toute la base
#   .\sauvegarde.ps1 -Type Journal             les modifications depuis la sauvegarde précédente
#   .\sauvegarde.ps1 -Type TestRestauration    restaure la dernière sauvegarde dans une copie, la contrôle, puis la supprime
#
# Chaque passage est écrit dans journal-sauvegardes.txt (dans le dossier des sauvegardes). En cas d'échec, le code de
# sortie vaut 1 : le Planificateur de tâches affiche la tâche en erreur, et /api/health passe en « Degraded ».
param(
    [Parameter(Mandatory)][ValidateSet('Complete', 'Journal', 'TestRestauration')][string]$Type,
    [string]$Instance = 'localhost\SQLEXPRESS',
    [string]$Base = 'SopalTraceDB',
    [string]$Dossier = 'D:\Sauvegardes\SopalTrace',
    # Copie hors du serveur (partage réseau, autre disque) : sans elle, une panne du serveur emporte aussi les sauvegardes.
    [string]$CopieVers = '',
    [int]$JoursConservation = 14
)
$ErrorActionPreference = 'Stop'
$journal = Join-Path $Dossier 'journal-sauvegardes.txt'

function Write-Journal([string]$Message) {
    $ligne = '{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}' -f (Get-Date), $Type, $Message
    Add-Content -Path $journal -Value $ligne -Encoding utf8
    Write-Host $ligne
}

function Invoke-Script([string]$Script, [hashtable]$Reglages) {
    # Réglages passés par variables d'environnement : « sqlcmd -v » coupe les chemins « C:\... » au deux-points.
    foreach ($r in $Reglages.GetEnumerator()) { Set-Item "env:SOPAL_$($r.Key)" $r.Value }
    # -b : une erreur SQL donne un code de sortie non nul. -E : compte Windows qui exécute la tâche.
    $ErrorActionPreference = 'Continue'  # sinon Windows PowerShell 5.1 s'arrête si sqlcmd écrit sur stderr ; échec lu au code retour
    $sortie = & sqlcmd -S $Instance -E -C -b -I -f 65001 -i (Join-Path $PSScriptRoot $Script) 2>&1
    # Lignes de progression de SQL Server retirées : le journal garde les messages des scripts et les erreurs.
    $texte = ($sortie | Where-Object { "$_" -notmatch '^(Processed \d+ pages|(BACKUP|RESTORE) .*successfully processed|\d+ percent processed|The backup set on file \d+ is valid)' } | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd a échoué ($LASTEXITCODE) : $texte" }
    return $texte
}

try {
    if (-not (Test-Path $Dossier)) { throw "Dossier des sauvegardes introuvable : $Dossier" }

    if ($Type -eq 'TestRestauration') {
        $resultat = Invoke-Script 'restaurer.sql' @{ BASE = $Base; CIBLE = "${Base}_TestRestauration"; JUSQUA = 'MAINTENANT'; SUPPRIMER = '1' }
        Write-Journal ("OK " + ($resultat -replace '\s*\r?\n\s*', ' | '))
        exit 0
    }

    $resultat = Invoke-Script 'sauvegarder.sql' @{ BASE = $Base; DOSSIER = $Dossier; TYPE = $Type.ToUpper() }
    Write-Journal ("OK " + (($resultat -split "`n" | Select-Object -Last 1).Trim()))

    if ($CopieVers) {
        # Copie des seuls fichiers nouveaux ; codes 0 à 7 = réussite pour robocopy.
        & robocopy $Dossier $CopieVers *.bak *.trn /XO /R:2 /W:30 /NP /NFL /NDL /NJH /NJS | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "Copie vers $CopieVers impossible (robocopy $LASTEXITCODE)." }
    }

    # Nettoyage seulement après une sauvegarde (et sa copie) réussie : il reste toujours une sauvegarde récente.
    $limite = (Get-Date).AddDays(-$JoursConservation)
    foreach ($emplacement in @($Dossier, $CopieVers) | Where-Object { $_ }) {
        Get-ChildItem $emplacement -File | Where-Object { $_.Extension -in '.bak', '.trn' -and $_.LastWriteTime -lt $limite } |
            ForEach-Object { Remove-Item $_.FullName; Write-Journal "Supprimé (plus de $JoursConservation jours) : $($_.FullName)" }
    }
    exit 0
}
catch {
    $message = "ÉCHEC $($_.Exception.Message)"
    try { Write-Journal $message } catch { Write-Host $message }
    exit 1
}
