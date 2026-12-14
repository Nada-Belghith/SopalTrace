# Met à jour SopalTrace sous IIS à partir d'un nouveau paquet compilé (sopaltrace-iis-<version>.zip).
# Dans Windows PowerShell « Exécuter en tant qu'administrateur », depuis le dossier iis\ du NOUVEAU paquet décompressé :
#   .\mettre-a-jour-iis.ps1 -DossierSauvegardes 'D:\Sauvegardes\SopalTrace'
#
# Dans l'ordre :
#   1. sauvegarde complète de la base (vérifiée) ;
#   2. API mise hors ligne proprement (page « mise à jour en cours ») ;
#   3. migrations SQL du paquet (rejouables : celles déjà passées ne changent rien) ;
#   4. nouvelle version copiée ; l'ancienne est gardée dans api.precedente et web.precedente ;
#      gardés aussi : appsettings.Production.json (secrets), journaux, web.config de la connexion Windows ;
#   5. redémarrage et vérification. Si l'API ne répond pas, l'ancienne version est remise automatiquement.
param(
    [string]$Racine = 'C:\SopalTrace',
    [string]$ServeurSql = 'localhost\SQLEXPRESS',
    [string]$Base = 'SopalTraceDB',
    [string]$DossierSauvegardes = '',
    # Sans sauvegarde avant la mise à jour : déconseillé, seulement si une sauvegarde vient d'être faite autrement.
    [switch]$SansSauvegarde,
    [int]$PortApi = 5000,
    [int]$PortFront = 80
)
$ErrorActionPreference = 'Stop'
$paquet = Split-Path $PSScriptRoot -Parent
$appcmd = Join-Path $env:windir 'system32\inetsrv\appcmd.exe'
$poolApi = 'SopalTrace-Api'
$dossierApi = Join-Path $Racine 'api'; $dossierWeb = Join-Path $Racine 'web'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Write-Etape([string]$Texte) { Write-Host "== $Texte" -ForegroundColor Cyan }

# Windows PowerShell 5.1 arrête le script dès qu'un programme écrit sur sa sortie d'erreur redirigée : l'échec d'un
# programme se lit à son code retour ($LASTEXITCODE), sa sortie d'erreur est gardée comme texte pour les messages.
function Invoke-Programme {
    $ErrorActionPreference = 'Continue'
    # Tableau même avec un seul argument : une chaîne seule serait mal transmise par @arguments.
    $programme = $args[0]; $arguments = @($args | Select-Object -Skip 1)
    & $programme @arguments 2>&1 | ForEach-Object { "$_" }
}

function Copy-Dossier([string]$Source, [string]$Cible, [string[]]$Garder = @()) {
    # /MIR : la cible devient identique à la source, sauf les fichiers et dossiers gardés (ni copiés ni supprimés).
    $options = @('/MIR', '/R:3', '/W:5', '/NP', '/NFL', '/NDL', '/NJH', '/NJS')
    $fichiers = @($Garder | Where-Object { $_ -like '*.*' }); $dossiers = @($Garder | Where-Object { $_ -notlike '*.*' })
    if ($fichiers.Count) { $options += '/XF'; $options += $fichiers }
    if ($dossiers.Count) { $options += '/XD'; $options += $dossiers }
    Invoke-Programme robocopy $Source $Cible @options | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copie de $Source vers $Cible impossible (robocopy $LASTEXITCODE)." }
}

function Test-Api {
    for ($i = 0; $i -lt 60; $i++) {
        try { return (Invoke-WebRequest "http://localhost:$PortApi/api/health" -UseBasicParsing -TimeoutSec 10).Content }
        catch { Start-Sleep -Seconds 2 }
    }
    return $null
}

function Start-Api([string]$HorsLigne) {
    Remove-Item -LiteralPath $HorsLigne -ErrorAction SilentlyContinue
    Invoke-Programme $appcmd start apppool "/apppool.name:$poolApi" | Out-Null
}

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Lancer Windows PowerShell en tant qu''administrateur.' }
if (-not (Test-Path (Join-Path $dossierApi 'SopalTrace.Api.dll'))) { throw "Aucune installation dans $Racine : utiliser installer-iis.ps1." }
foreach ($d in 'api', 'web', 'sql') { if (-not (Test-Path (Join-Path $paquet $d))) { throw "Paquet incomplet : dossier $d introuvable dans $paquet." } }
if (-not $SansSauvegarde -and -not $DossierSauvegardes) { throw 'Indiquer -DossierSauvegardes (sauvegarde avant mise à jour), ou -SansSauvegarde.' }

# ───────────── 1. Sauvegarde ─────────────
if (-not $SansSauvegarde) {
    Write-Etape '1. Sauvegarde complète de la base'
    $script = Join-Path $paquet 'scripts-sauvegarde\sauvegarde.ps1'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $script -Type Complete -Instance $ServeurSql -Base $Base -Dossier $DossierSauvegardes
    if ($LASTEXITCODE -ne 0) { throw "Sauvegarde impossible : mise à jour annulée, rien n'a été modifié (voir $DossierSauvegardes\journal-sauvegardes.txt)." }
}

# ───────────── 2. API hors ligne ─────────────
Write-Etape '2. API hors ligne'
$horsLigne = Join-Path $dossierApi 'app_offline.htm'
[IO.File]::WriteAllText($horsLigne, '<!DOCTYPE html><meta charset="utf-8"><title>SopalTrace</title><p>Mise à jour de SopalTrace en cours, merci de patienter quelques minutes.</p>', $utf8)
Start-Sleep -Seconds 5
Invoke-Programme $appcmd stop apppool "/apppool.name:$poolApi" | Out-Null
Start-Sleep -Seconds 3

# ───────────── 3. Migrations ─────────────
Write-Etape '3. Migrations de la base'
$migrations = @(Get-ChildItem (Join-Path $paquet 'sql\Migrations') -Filter *.sql -ErrorAction SilentlyContinue | Sort-Object Name)
$temp = Join-Path $env:TEMP "sopaltrace-migrations-$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    foreach ($m in $migrations) {
        $cible = Join-Path $temp $m.Name
        [IO.File]::WriteAllText($cible, ([IO.File]::ReadAllText($m.FullName) -replace '\bSopalTraceDB\b', $Base), $utf8)
        $sortie = Invoke-Programme sqlcmd -S $ServeurSql -E -C -b -I -f 65001 -i $cible
        if ($LASTEXITCODE -ne 0) {
            Start-Api $horsLigne
            throw "Migration $($m.Name) en échec : l'ancienne version est remise en ligne, sans changement de fichiers. $($sortie | Out-String)"
        }
        Write-Host "   $($m.Name)"
    }
} finally { Remove-Item -LiteralPath $temp -Recurse -Force }

# ───────────── 4. Nouvelle version ─────────────
Write-Etape '4. Fichiers'
# Sans appsettings.Production.json : la copie ne garderait pas ses droits restreints (secrets lisibles par tous).
Copy-Dossier $dossierApi (Join-Path $Racine 'api.precedente') @('logs', 'appsettings.Production.json', 'app_offline.htm')
Copy-Dossier $dossierWeb (Join-Path $Racine 'web.precedente')

# web.config de l'API : celui de la connexion Windows est repris du paquet, avec le même protocole (Kerberos ou NTLM local).
$ancienConfig = [IO.File]::ReadAllText((Join-Path $dossierApi 'web.config'))
Copy-Dossier (Join-Path $paquet 'api') $dossierApi @('appsettings.Production.json', 'app_offline.htm', 'logs')
if ($ancienConfig -match 'useAppPoolCredentials') {
    $nouveau = [IO.File]::ReadAllText((Join-Path $paquet 'iis\api.web.config'))
    if ($ancienConfig -notmatch 'Negotiate:Kerberos') { $nouveau = $nouveau.Replace('Negotiate:Kerberos', 'Negotiate') }
    [IO.File]::WriteAllText((Join-Path $dossierApi 'web.config'), $nouveau, $utf8)
}

# web.config du front : régénéré depuis le paquet, vers le même port d'API qu'avant.
$ancienFront = [IO.File]::ReadAllText((Join-Path $dossierWeb 'web.config'))
$port = if ($ancienFront -match 'http://localhost:(\d+)/') { $Matches[1] } else { "$PortApi" }
Copy-Dossier (Join-Path $paquet 'web') $dossierWeb @('web.config')
$front = [IO.File]::ReadAllText((Join-Path $paquet 'iis\front.web.config')).Replace('http://localhost:5000/', "http://localhost:$port/")
[IO.File]::WriteAllText((Join-Path $dossierWeb 'web.config'), $front, $utf8)

# Scripts au même endroit : les tâches planifiées des sauvegardes continuent de les trouver.
foreach ($d in 'scripts-sauvegarde', 'sql', 'iis') {
    if (Test-Path (Join-Path $paquet $d)) { Copy-Dossier (Join-Path $paquet $d) (Join-Path $Racine $d) }
}

# ───────────── 5. Redémarrage et vérification ─────────────
Write-Etape '5. Redémarrage'
Start-Api $horsLigne
$sante = Test-Api
if (-not $sante) {
    Write-Warning "La nouvelle version ne répond pas : remise de la version précédente."
    [IO.File]::WriteAllText($horsLigne, 'Retour à la version précédente', $utf8)
    Invoke-Programme $appcmd stop apppool "/apppool.name:$poolApi" | Out-Null
    Start-Sleep -Seconds 3
    Copy-Dossier (Join-Path $Racine 'api.precedente') $dossierApi @('appsettings.Production.json', 'app_offline.htm', 'logs')
    Copy-Dossier (Join-Path $Racine 'web.precedente') $dossierWeb
    Start-Api $horsLigne
    $retour = Test-Api
    throw ("Mise à jour annulée : version précédente remise ($(if ($retour) { 'elle répond' } else { 'elle ne répond pas non plus' })). " +
        "La base garde les migrations (prévues pour rester compatibles). Voir l'Observateur d'événements et $dossierApi\logs.")
}
Write-Host "   API : $sante"
try { Invoke-WebRequest "http://localhost:$PortFront/api/health" -UseBasicParsing -TimeoutSec 10 | Out-Null; Write-Host '   front et relais /api : OK' }
catch { Write-Warning "Le site du front ne répond pas sur le port $PortFront : $($_.Exception.Message)" }
Write-Host 'SopalTrace est à jour.' -ForegroundColor Green
