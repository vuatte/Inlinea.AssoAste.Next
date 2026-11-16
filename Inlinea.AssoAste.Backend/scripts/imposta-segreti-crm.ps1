# Copia le credenziali dell'app Entra usata dalla vecchia WebAPI per leggere il CRM (TenantId, ClientId, ClientSecret)
# nei segreti utente (user-secrets) condivisi da Backend e Import, e registra l'host della SANDBOX.
# Non stampa mai i segreti. Va lanciato a mano; i valori restano solo nel profilo Windows di chi lo lancia.
# Esempio:  .\imposta-segreti-crm.ps1 -SandboxHost nomeorg-sandbox.crm4.dynamics.com
param(
    [Parameter(Mandatory = $true)][string]$SandboxHost,
    [string]$WebConfig = (Join-Path $PSScriptRoot '..\..\..\Inlinea.AssoAste\Inlinea.AssoAste.WebAPI\Web.config')
)
$ErrorActionPreference = 'Stop'
$progetto = Split-Path -Parent $PSScriptRoot   # cartella Inlinea.AssoAste.Backend (stesso UserSecretsId dell'Import)

if ($SandboxHost -match '^https?://') { $SandboxHost = ([uri]$SandboxHost).Host }
if (-not (Test-Path -LiteralPath $WebConfig)) { throw "Web.config non trovato: $WebConfig" }
$x = [xml](Get-Content -LiteralPath $WebConfig -Raw)

function Leggi([string]$chiave) {
    $voce = @($x.SelectNodes("//appSettings/add[@key='$chiave']"))[0]
    $v = if ($voce) { [string]$voce.value } else { '' }
    if ([string]::IsNullOrWhiteSpace($v)) { throw "Chiave '$chiave' mancante o vuota nel Web.config." }
    $v
}

$valori = [ordered]@{
    'Crm:TenantId'     = Leggi 'TenantId'
    'Crm:ClientId'     = Leggi 'ClientId'
    'Crm:ClientSecret' = Leggi 'ClientSecret'
    'Crm:SandboxHost'  = $SandboxHost
}
foreach ($k in $valori.Keys) {
    dotnet user-secrets set $k $valori[$k] --project $progetto | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets set $k ha fallito." }
}

# Solo l'host del CRM della vecchia WebAPI (non e' un segreto): serve a capire se le credenziali sono della sandbox.
$crmVecchio = @($x.SelectNodes("//appSettings/add[@key='CrmBaseUrl']"))[0]
$hostVecchio = if ($crmVecchio -and $crmVecchio.value) { ([uri]$crmVecchio.value).Host } else { '(CrmBaseUrl assente)' }
Write-Host "Segreti CRM impostati (TenantId/ClientId/ClientSecret non mostrati). Sandbox: $SandboxHost"
Write-Host "La vecchia WebAPI punta a: $hostVecchio"
if ($hostVecchio -ne $SandboxHost) { Write-Warning "Le credenziali vengono da una WebAPI configurata su un CRM diverso dalla sandbox: verifica che l'app abbia accesso anche alla sandbox." }
