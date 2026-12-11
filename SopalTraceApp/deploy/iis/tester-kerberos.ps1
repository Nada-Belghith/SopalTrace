# Envoie un vrai ticket Kerberos à SopalTrace et affiche la réponse. Ne demande ni droits administrateur ni navigateur.
#
#   .\tester-kerberos.ps1                                              ce poste
#   .\tester-kerberos.ps1 -Adresse http://sopaltrace.sopal.biz         un serveur
param([string]$Adresse = "http://$($env:COMPUTERNAME):8080")
Add-Type -AssemblyName System.Net.Http

$spn = "HTTP/$(([Uri]$Adresse).Host)"
Write-Host "Compte : $env:USERDOMAIN\$env:USERNAME    Ticket demandé pour : $spn"
try {
    if ($PSVersionTable.PSVersion.Major -ge 7) {
        $options = New-Object System.Net.Security.NegotiateAuthenticationClientOptions
        $options.Package = 'Kerberos'; $options.TargetName = $spn
        $etat = [System.Net.Security.NegotiateAuthenticationStatusCode]::Completed
        $ticket = (New-Object System.Net.Security.NegotiateAuthentication $options).GetOutgoingBlob([string]$null, [ref]$etat)
        if (-not $ticket) { throw "$etat" }
    }
    else {
        Add-Type -AssemblyName System.IdentityModel
        $ticket = [Convert]::ToBase64String((New-Object System.IdentityModel.Tokens.KerberosRequestorSecurityToken $spn).GetRequest())
    }
}
catch {
    Write-Host "Aucun ticket : $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Ce nom n'est pas connu de l'AD (SPN absent), ou le poste ne joint pas le domaine."
    exit 1
}
Write-Host 'Ticket Kerberos obtenu.' -ForegroundColor Green

$requete = New-Object System.Net.Http.HttpRequestMessage ([System.Net.Http.HttpMethod]::Get), "$Adresse/api/auth/windows"
$requete.Headers.Add('X-Auth-Mode', 'windows')
[void]$requete.Headers.TryAddWithoutValidation('Authorization', "Negotiate $ticket")
$reponse = (New-Object System.Net.Http.HttpClient).SendAsync($requete).Result
$corps = $reponse.Content.ReadAsStringAsync().Result
switch ([int]$reponse.StatusCode) {
    200 { Write-Host "200 : connecté par Kerberos. $corps" -ForegroundColor Green }
    401 { Write-Host '401 : le serveur refuse le ticket (SPN sur un autre compte que celui du pool, horloge décalée).' -ForegroundColor Red }
    404 { Write-Host '404 : connexion Windows désactivée (Auth:Windows:Active).' -ForegroundColor Red }
    default { Write-Host "$([int]$reponse.StatusCode) : $corps" -ForegroundColor Yellow }
}