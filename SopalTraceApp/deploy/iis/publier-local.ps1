# Publie l'API et le front sur l'IIS LOCAL du poste, connexion Windows comprise.
#
#   .\publier-local.ps1             NTLM autorisé, pour travailler sur http://localhost:8080 (jamais sur un vrai serveur)
#   .\publier-local.ps1 -Kerberos   Kerberos seul, réglages du vrai serveur : à ouvrir depuis un AUTRE PC du domaine
#   Une seule fois avant : déverrouiller deux sections d'IIS (INSTALLATION.md, « Hébergement sous IIS », étape 1).
#
# Le mot de passe SQL, la clé JWT et les autres réglages de appsettings.Production.json sont conservés.
param(
    [string]$Racine = 'C:\SopalTrace',
    [string]$AdresseApi = 'http://localhost:5000',
    [switch]$Kerberos
)
$ErrorActionPreference = 'Stop'
$api = Join-Path $Racine 'api'
$web = Join-Path $Racine 'web'
$depot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$front = Join-Path $depot 'SopalTraceWeb'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Invoke-Commande([scriptblock]$Commande, [string]$Erreur) {
    & $Commande
    if ($LASTEXITCODE -ne 0) { throw $Erreur }
}

$reglages = Join-Path $api 'appsettings.Production.json'
if (-not (Test-Path $reglages)) { throw "Introuvable : $reglages (base de données et clé JWT de l'API)." }

# Le front est compilé d'abord : s'il échoue, le site en place n'est pas touché.
Write-Host '== Front'
# NTLM ne traverse pas bien le relais du site du front : en mode Windows, le navigateur appelle l'API directement.
# Kerberos le traverse : le front garde l'adresse normale.
if (-not $Kerberos) { $env:VITE_API_WINDOWS_URL = "$AdresseApi/win/api" }
Push-Location $front
try { Invoke-Commande { npm run build } 'La compilation du front a échoué.' }
finally { Pop-Location; Remove-Item Env:VITE_API_WINDOWS_URL -ErrorAction SilentlyContinue }

Write-Host '== API'
# app_offline.htm arrête l'API : ses fichiers sont sinon verrouillés par IIS.
$arret = Join-Path $api 'app_offline.htm'
[IO.File]::WriteAllText($arret, '<meta charset="utf-8">Mise à jour de SopalTrace en cours...', $utf8)
try {
    Start-Sleep -Seconds 5
    Invoke-Commande { dotnet publish (Join-Path $depot 'SopalTraceApp\SopalTrace.Api') -c Release -o $api --nologo -v quiet } `
        'La publication de l''API a échoué.'

    $config = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'api.web.config'))
    if (-not $Kerberos) { $config = $config.Replace('Negotiate:Kerberos', 'Negotiate') }
    [IO.File]::WriteAllText((Join-Path $api 'web.config'), $config, $utf8)

    $json = [IO.File]::ReadAllText($reglages) | ConvertFrom-Json
    if (-not $json.Auth) { $json | Add-Member Auth ([pscustomobject]@{}) }
    $json.Auth | Add-Member Windows ([pscustomobject]@{ Active = $true; Domaines = @('SOPAL', 'SOPAL.BIZ'); AutoriserNtlm = -not $Kerberos }) -Force
    [IO.File]::WriteAllText($reglages, ($json | ConvertTo-Json -Depth 20), $utf8)
}
finally { Remove-Item -LiteralPath $arret }

Copy-Item (Join-Path $front 'dist\*') $web -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot 'front.web.config') (Join-Path $web 'web.config') -Force

Write-Host '== Vérification'
$client = New-Object System.Net.WebClient
try { $client.DownloadString("$AdresseApi/api/health") | Out-Null; Write-Host "API démarrée. Ouvrir le site du front (http://localhost:8080)." -ForegroundColor Green }
catch { Write-Host "L'API ne répond pas : $($_.Exception.Message). Voir l'Observateur d'événements, journal Application." -ForegroundColor Red }
