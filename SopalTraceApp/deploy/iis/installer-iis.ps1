# Installe SopalTrace sous IIS sur un serveur Windows, à partir du paquet compilé (sopaltrace-iis-<version>.zip).
# À lancer UNE FOIS, dans Windows PowerShell « Exécuter en tant qu'administrateur », depuis le dossier iis\ du paquet.
# Les mises à jour se font ensuite avec mettre-a-jour-iis.ps1.
#
#   SQL Server Express sur le même serveur (connexion Windows du pool d'applications) :
#     .\installer-iis.ps1 -AdresseSite 'http://sopaltrace.sopal.local'
#   SQL Server sur un autre serveur : compte SQL créé par l'administrateur de la base
#     .\installer-iis.ps1 -ServeurSql 'SRV-SQL\SQLEXPRESS' -CompteSql 'sopaltrace_app' -MotDePasseSql '...'
#   ou compte du domaine pour le pool (aussi celui qui porte le SPN pour Kerberos) :
#     .\installer-iis.ps1 -ServeurSql 'SRV-SQL\SQLEXPRESS' -ComptePool 'SOPAL\svc-sopaltrace' -MotDePassePool '...'
#
# Prérequis (installés une fois par la DSI) : rôle IIS, Hosting Bundle .NET 10, URL Rewrite, ARR, sqlcmd.
# Le script les vérifie et dit ce qui manque ; il installe lui-même les fonctionnalités Windows d'IIS manquantes.
#
# Ce que fait le script (rejouable : les fichiers de l'application et appsettings.Production.json déjà présents sont gardés) :
#   1. vérifie les prérequis ; 2. crée la base (01 + 02) si elle n'existe pas, et l'accès SQL du pool ;
#   3. copie l'API et le front dans -Racine ; 4. écrit appsettings.Production.json (clé JWT générée) ;
#   5. crée les deux pools et les deux sites ; 6. vérifie que l'API, le front et le relais /api répondent.
param(
    [string]$Racine = 'C:\SopalTrace',
    # Adresse tapée dans les navigateurs (liens des e-mails, CORS). Défaut : http://<nom du serveur>[:PortFront]
    [string]$AdresseSite = '',
    [int]$PortFront = 80,
    [int]$PortApi = 5000,
    [string]$ServeurSql = 'localhost\SQLEXPRESS',
    [string]$Base = 'SopalTraceDB',
    [string]$CompteSql = '',
    [string]$MotDePasseSql = '',
    [string]$ComptePool = '',
    [string]$MotDePassePool = '',
    # Connexion Windows sans saisie (Kerberos) : voir INSTALLATION.md, « Connexion Windows ».
    [switch]$ConnexionWindows,
    [string[]]$Domaines = @(),
    # Conversion PDF des documents générés (service Gotenberg) ; vide = export PDF indisponible.
    [string]$GotenbergUrl = '',
    # Matricule Sage du premier administrateur (rôle pré-attribué : il s'inscrit ensuite depuis la page d'inscription).
    [string]$MatriculeAdmin = '',
    # Clé JWT imposée (tests) ; vide = clé aléatoire générée à la première installation.
    [string]$CleJwt = ''
)
$ErrorActionPreference = 'Stop'
$paquet = Split-Path $PSScriptRoot -Parent
$inetsrv = Join-Path $env:windir 'system32\inetsrv'
$appcmd = Join-Path $inetsrv 'appcmd.exe'
$poolApi = 'SopalTrace-Api'; $poolWeb = 'SopalTrace-Web'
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

function Invoke-AppCmd {
    $sortie = Invoke-Programme $appcmd @args
    if ($LASTEXITCODE -ne 0) { throw "appcmd $($args -join ' ') : $($sortie | Out-String)" }
    return $sortie
}

function Test-ObjetIis([string]$Type, [string]$Nom) {
    $sortie = Invoke-Programme $appcmd list $Type "/name:$Nom"
    if ($LASTEXITCODE -ne 0) { return $false }
    return [bool]$sortie
}

function Invoke-Sql([string]$Requete, [string]$BaseSql = 'master') {
    $sortie = Invoke-Programme sqlcmd -S $ServeurSql -E -C -b -I -h -1 -W -d $BaseSql -Q "SET NOCOUNT ON; $Requete"
    if ($LASTEXITCODE -ne 0) { throw "SQL Server a refusé : $($sortie | Out-String)" }
    return ($sortie | Out-String).Trim()
}

function Wait-Url([string]$Url, [string]$Attendu = '') {
    for ($i = 0; $i -lt 60; $i++) {
        try {
            $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 10
            if (-not $Attendu -or $r.Content -match $Attendu) { return $r.Content }
        } catch { $derniere = $_.Exception.Message }
        Start-Sleep -Seconds 2
    }
    throw "$Url ne répond pas comme attendu ($derniere). Voir l'Observateur d'événements (journal Application) et $Racine\api\logs."
}

# ───────────── 1. Prérequis ─────────────
Write-Etape '1. Prérequis'
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) { throw 'Lancer Windows PowerShell en tant qu''administrateur.' }
foreach ($dossier in 'api', 'web', 'sql') {
    if (-not (Test-Path (Join-Path $paquet $dossier))) { throw "Paquet incomplet : dossier $dossier introuvable dans $paquet (lancer le script depuis le dossier iis du paquet décompressé)." }
}

# Fonctionnalités Windows d'IIS : installées si elles manquent (Windows Server).
if (Get-Command Install-WindowsFeature -ErrorAction SilentlyContinue) {
    $fonctions = 'Web-Server', 'Web-Default-Doc', 'Web-Static-Content', 'Web-Http-Errors', 'Web-Http-Logging', 'Web-Stat-Compression',
                 'Web-Filtering', 'Web-Windows-Auth', 'Web-Mgmt-Console'
    $manquantes = @(Get-WindowsFeature $fonctions | Where-Object { -not $_.Installed } | ForEach-Object Name)
    if ($manquantes.Count) {
        Write-Host "   installation des fonctionnalités IIS : $($manquantes -join ', ')"
        Install-WindowsFeature $manquantes | Out-Null
    }
}
if (-not (Test-Path $appcmd)) { throw 'IIS n''est pas installé (rôle « Serveur Web (IIS) »).' }

$manque = @()
# Module ASP.NET Core : lu dans la configuration d'IIS (le Hosting Bundle le pose sous Program Files\IIS).
$modules = Invoke-Programme $appcmd list config '-section:system.webServer/globalModules'
if (-not ($modules -match 'AspNetCoreModuleV2')) { $manque += 'Hosting Bundle .NET 10 (module ASP.NET Core pour IIS), à installer après IIS : https://dotnet.microsoft.com/download/dotnet/10.0' }
else {
    # Runtime cherché dans le dotnet qu'utilise IIS (Program Files), pas dans celui du PATH.
    $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    $runtimes = if (Test-Path $dotnet) { Invoke-Programme $dotnet --list-runtimes } else { @() }
    if (-not ($runtimes -match '^Microsoft\.AspNetCore\.App 10\.')) { $manque += 'Runtime ASP.NET Core 10 (Hosting Bundle .NET 10) : https://dotnet.microsoft.com/download/dotnet/10.0' }
}
if (-not (Test-Path (Join-Path $inetsrv 'rewrite.dll'))) { $manque += 'URL Rewrite : https://www.iis.net/downloads/microsoft/url-rewrite' }
$arr = @(Join-Path $env:ProgramFiles 'IIS\Application Request Routing\requestRouter.dll') + @(Join-Path $inetsrv 'requestRouter.dll')
if (-not ($arr | Where-Object { Test-Path $_ })) { $manque += 'Application Request Routing (ARR) 3 : https://www.iis.net/downloads/microsoft/application-request-routing' }
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { $manque += 'sqlcmd (outils en ligne de commande de SQL Server)' }
if ($manque.Count) { throw ("À installer avant de relancer :`n - " + ($manque -join "`n - ")) }
if ($CompteSql -and -not $MotDePasseSql) { throw '-MotDePasseSql est obligatoire avec -CompteSql.' }
if ($ComptePool -and -not $MotDePassePool) { throw '-MotDePassePool est obligatoire avec -ComptePool.' }
Write-Host '   IIS, Hosting Bundle, URL Rewrite, ARR et sqlcmd présents'

# ───────────── 2. Base de données ─────────────
Write-Etape '2. Base de données'
$identitePool = if ($ComptePool) { $ComptePool } else { "IIS AppPool\$poolApi" }
$sqlLocal = $ServeurSql -match '^(localhost|\.|\(local\)|127\.0\.0\.1|' + [regex]::Escape($env:COMPUTERNAME) + ')(\\|,|$)'
if (-not $CompteSql -and -not $ComptePool -and -not $sqlLocal) {
    throw "SQL Server est sur un autre serveur ($ServeurSql) : le pool d'applications ne peut pas s'y connecter sous son identité locale. Utiliser -CompteSql/-MotDePasseSql ou -ComptePool/-MotDePassePool."
}
$b = $Base.Replace(']', ']]')
if ((Invoke-Sql "SELECT CASE WHEN DB_ID(N'$($Base.Replace("'", "''"))') IS NULL THEN 0 ELSE 1 END") -eq '0') {
    Write-Host "   création de la base $Base (01 + 02)"
    $temp = Join-Path $env:TEMP "sopaltrace-sql-$([guid]::NewGuid())"
    New-Item -ItemType Directory -Path $temp | Out-Null
    try {
        foreach ($script in '01_Create_SopalTraceDB.sql', '02_ReferenceData_SopalTraceDB.sql') {
            $source = Join-Path $paquet "sql\$script"
            $texte = [IO.File]::ReadAllText($source) -replace '\bSopalTraceDB\b', $Base
            $cible = Join-Path $temp $script
            [IO.File]::WriteAllText($cible, $texte, $utf8)
            $sortie = Invoke-Programme sqlcmd -S $ServeurSql -E -C -b -I -f 65001 -i $cible
            if ($LASTEXITCODE -ne 0) { throw "Échec de $script : $($sortie | Out-String)" }
        }
    } finally { Remove-Item -LiteralPath $temp -Recurse -Force }
} else {
    Write-Host "   la base $Base existe déjà : gardée telle quelle (mises à jour : mettre-a-jour-iis.ps1)"
}
if ($MatriculeAdmin) {
    $m = $MatriculeAdmin.Replace("'", "''")
    $fait = Invoke-Sql ("INSERT INTO dbo.PreassignedRole (EmployeId, RoleId, AssignedBy) SELECT e.Id, r.Id, 'INSTALLATION' " +
        "FROM dbo.Employe e JOIN dbo.AppRole r ON r.Code = 'ADMIN' WHERE e.Matricule = N'$m' " +
        "AND NOT EXISTS (SELECT 1 FROM dbo.PreassignedRole p WHERE p.EmployeId = e.Id); SELECT @@ROWCOUNT;") $Base
    if ($fait -eq '1') { Write-Host "   rôle administrateur pré-attribué au matricule $MatriculeAdmin" }
    else { Write-Warning "Matricule $MatriculeAdmin absent de la table Employe (ou déjà pré-attribué) : voir INSTALLATION.md, « Premier administrateur »." }
}

# ───────────── 3. Fichiers ─────────────
Write-Etape "3. Fichiers ($Racine)"
$dossierApi = Join-Path $Racine 'api'; $dossierWeb = Join-Path $Racine 'web'
foreach ($d in $dossierApi, $dossierWeb, (Join-Path $dossierApi 'logs')) { New-Item -ItemType Directory -Force -Path $d | Out-Null }
# Première installation seulement : une installation existante se met à jour avec mettre-a-jour-iis.ps1.
if (-not (Test-Path (Join-Path $dossierApi 'SopalTrace.Api.dll'))) {
    Copy-Item (Join-Path $paquet 'api\*') $dossierApi -Recurse -Force
    Copy-Item (Join-Path $paquet 'web\*') $dossierWeb -Recurse -Force
}
foreach ($d in 'scripts-sauvegarde', 'sql', 'iis') {
    if (Test-Path (Join-Path $paquet $d)) { Copy-Item (Join-Path $paquet $d) $Racine -Recurse -Force }
}
# web.config de l'API : celui de la connexion Windows, ou celui de la publication (formulaire seul).
if ($ConnexionWindows) { Copy-Item (Join-Path $PSScriptRoot 'api.web.config') (Join-Path $dossierApi 'web.config') -Force }
# web.config du front : relais /api vers le site de l'API.
$front = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'front.web.config')).Replace('http://localhost:5000/', "http://localhost:$PortApi/")
[IO.File]::WriteAllText((Join-Path $dossierWeb 'web.config'), $front, $utf8)

# ───────────── 4. Configuration de l'API ─────────────
Write-Etape '4. Configuration'
if (-not $AdresseSite) { $AdresseSite = "http://$($env:COMPUTERNAME.ToLower())" + $(if ($PortFront -ne 80) { ":$PortFront" } else { '' }) }
$reglages = Join-Path $dossierApi 'appsettings.Production.json'
if (Test-Path $reglages) {
    Write-Host '   appsettings.Production.json existe déjà : gardé (secrets et réglages de Sopal)'
} else {
    $connexion = "Server=$ServeurSql;Database=$Base;TrustServerCertificate=True;" +
        $(if ($CompteSql) { "User Id=$CompteSql;Password=$MotDePasseSql;" } else { 'Trusted_Connection=True;' })
    if (-not $CleJwt) {
        $octets = New-Object byte[] 48
        [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($octets)
        $CleJwt = [Convert]::ToBase64String($octets)
    }
    $config = [ordered]@{
        ConnectionStrings = [ordered]@{ SopalTraceConnection = $connexion }
        Jwt = [ordered]@{ Secret = $CleJwt }
        Cors = [ordered]@{ AllowedOrigins = @($AdresseSite) }
        Auth = [ordered]@{
            FrontendBaseUrl = $AdresseSite
            Windows = [ordered]@{ Active = [bool]$ConnexionWindows; Domaines = @($Domaines); AutoriserNtlm = $false }
        }
        EmailSettings = [ordered]@{ SmtpServer = ''; Port = 587; SmtpUsername = ''; SenderEmail = ''; AppPassword = '' }
        Rapports = [ordered]@{ GotenbergUrl = $GotenbergUrl }
        Sauvegardes = [ordered]@{ Surveiller = $true }
    }
    [IO.File]::WriteAllText($reglages, ($config | ConvertTo-Json -Depth 10), $utf8)
    Write-Host "   appsettings.Production.json écrit (adresse $AdresseSite) ; compléter EmailSettings (serveur SMTP de Sopal)"
}

# ───────────── 5. Pools et sites IIS ─────────────
Write-Etape '5. IIS'
foreach ($section in 'windowsAuthentication', 'anonymousAuthentication') {
    Invoke-AppCmd unlock config "-section:system.webServer/security/authentication/$section" | Out-Null
}
Invoke-AppCmd set config '-section:system.webServer/proxy' '/enabled:True' '/commit:apphost' | Out-Null

foreach ($pool in $poolApi, $poolWeb) {
    if (-not (Test-ObjetIis apppool $pool)) { Invoke-AppCmd add apppool "/name:$pool" | Out-Null }
    Invoke-AppCmd set apppool "/apppool.name:$pool" '/managedRuntimeVersion:' | Out-Null
}
# API toujours démarrée : les tâches de fond (planification, conversion PDF) tournent sans attendre une première requête.
Invoke-AppCmd set apppool "/apppool.name:$poolApi" '/startMode:AlwaysRunning' '/processModel.idleTimeout:00:00:00' '/recycling.periodicRestart.time:00:00:00' | Out-Null
if ($ComptePool) {
    Invoke-AppCmd set apppool "/apppool.name:$poolApi" '/processModel.identityType:SpecificUser' "/processModel.userName:$ComptePool" "/processModel.password:$MotDePassePool" | Out-Null
}

# Accès SQL du pool (le compte « IIS AppPool\... » n'existe qu'une fois le pool créé). Lire, écrire, exécuter les
# procédures : pas de droit de modifier les tables ni d'administrer la base.
if (-not $CompteSql) {
    $l = $identitePool.Replace(']', ']]')
    Invoke-Sql "IF SUSER_ID(N'$identitePool') IS NULL CREATE LOGIN [$l] FROM WINDOWS;" | Out-Null
    Invoke-Sql ("IF USER_ID(N'$identitePool') IS NULL CREATE USER [$l] FOR LOGIN [$l]; " +
        "ALTER ROLE db_datareader ADD MEMBER [$l]; ALTER ROLE db_datawriter ADD MEMBER [$l]; GRANT EXECUTE TO [$l];") $Base | Out-Null
    Write-Host "   accès SQL de $identitePool : lecture, écriture, procédures"
}

# Le port du front est peut-être pris par le site par défaut d'IIS.
foreach ($site in (Invoke-Programme $appcmd list site)) {
    if ($site -match '^SITE "([^"]+)" \(id:\d+,bindings:([^,]*),') {
        $nom = $Matches[1]
        if ($nom -notin $poolApi, $poolWeb -and $Matches[2] -match "\*:$($PortFront):") {
            Write-Warning "Le site « $nom » utilise le port $PortFront : il est arrêté."
            Invoke-Programme $appcmd stop site "/site.name:$nom" | Out-Null
            Invoke-AppCmd set site "/site.name:$nom" '/serverAutoStart:false' | Out-Null
        }
    }
}

foreach ($s in @(@{ Nom = $poolApi; Dossier = $dossierApi; Port = $PortApi }, @{ Nom = $poolWeb; Dossier = $dossierWeb; Port = $PortFront })) {
    if (-not (Test-ObjetIis site $s.Nom)) {
        Invoke-AppCmd add site "/name:$($s.Nom)" "/physicalPath:$($s.Dossier)" "/bindings:http/*:$($s.Port):" | Out-Null
    } else {
        Invoke-AppCmd set site "/site.name:$($s.Nom)" "/bindings:http/*:$($s.Port):" | Out-Null
    }
    Invoke-AppCmd set app "$($s.Nom)/" "/applicationPool:$($s.Nom)" | Out-Null
}
Invoke-AppCmd set site "/site.name:$poolApi" '/applicationDefaults.preloadEnabled:true' | Out-Null

# Journaux de l'API (Serilog) : seul dossier où le pool écrit ; réglages lisibles par lui seul (secrets).
# Administrateurs et SYSTEM désignés par leur SID : leurs noms changent avec la langue de Windows.
$sortie = Invoke-Programme icacls (Join-Path $dossierApi 'logs') /grant "${identitePool}:(OI)(CI)M"
if ($LASTEXITCODE -ne 0) { throw "Droits du dossier logs : $($sortie | Out-String)" }
$sortie = Invoke-Programme icacls $reglages /inheritance:r /grant:r '*S-1-5-32-544:F' '*S-1-5-18:F' "${identitePool}:R"
if ($LASTEXITCODE -ne 0) { throw "Droits de appsettings.Production.json : $($sortie | Out-String)" }

# Pare-feu : seul le port du front est ouvert ; l'API n'est jointe que par le relais local.
if (Get-Command New-NetFirewallRule -ErrorAction SilentlyContinue) {
    if (-not (Get-NetFirewallRule -DisplayName 'SopalTrace (HTTP)' -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -DisplayName 'SopalTrace (HTTP)' -Direction Inbound -Protocol TCP -LocalPort $PortFront -Action Allow | Out-Null
    }
}

foreach ($nom in $poolApi, $poolWeb) {
    Invoke-Programme $appcmd start apppool "/apppool.name:$nom" | Out-Null
    Invoke-Programme $appcmd start site "/site.name:$nom" | Out-Null
}

# ───────────── 6. Vérification ─────────────
Write-Etape '6. Vérification'
$sante = Wait-Url "http://localhost:$PortApi/api/health"
Write-Host "   API : $sante$(if ($sante -eq 'Degraded') { ' (normal tant que les sauvegardes ne sont pas installées : scripts-sauvegarde\installer-sauvegardes.ps1)' })"
Wait-Url "http://localhost:$PortFront/" 'id="app"' | Out-Null
Write-Host '   front : page servie'
Wait-Url "http://localhost:$PortFront/api/health" | Out-Null
Write-Host '   relais /api du front vers l''API : OK'
Write-Host "SopalTrace est installé : $AdresseSite" -ForegroundColor Green
Write-Host "Ensuite : sauvegardes ($Racine\scripts-sauvegarde\installer-sauvegardes.ps1), e-mail dans $reglages, premier administrateur."
