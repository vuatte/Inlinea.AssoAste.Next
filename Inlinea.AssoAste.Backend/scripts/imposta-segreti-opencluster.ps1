# Copia le impostazioni OpenCluster dal Web.config del sito vecchio ai segreti utente del Backend (user-secrets).
# Non stampa mai utente o password. Va lanciato a mano; i valori restano solo nel profilo Windows di chi lo lancia.
# Esempio:  .\imposta-segreti-opencluster.ps1
param(
    [string]$WebConfig = (Join-Path $PSScriptRoot '..\..\..\Inlinea.AssoAste\Inlinea.AssoAste\Web.config')
)
$ErrorActionPreference = 'Stop'
$progetto = Split-Path -Parent $PSScriptRoot   # cartella Inlinea.AssoAste.Backend

if (-not (Test-Path -LiteralPath $WebConfig)) { throw "Web.config non trovato: $WebConfig" }
$x = [xml](Get-Content -LiteralPath $WebConfig -Raw)

function Leggi([string]$chiave) {
    $voce = @($x.SelectNodes("//appSettings/add[@key='$chiave']"))[0]
    $v = if ($voce) { [string]$voce.value } else { '' }
    if ([string]::IsNullOrWhiteSpace($v)) { throw "Chiave '$chiave' mancante o vuota nel Web.config." }
    $v
}

$baseUrl  = Leggi 'OpenCluster.BaseUrl'
$utente   = Leggi 'OpenCluster.User'
$password = Leggi 'OpenCluster.Password'

dotnet user-secrets set 'OpenCluster:BaseUrl'  $baseUrl  --project $progetto | Out-Null
dotnet user-secrets set 'OpenCluster:User'     $utente   --project $progetto | Out-Null
dotnet user-secrets set 'OpenCluster:Password' $password --project $progetto | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets set ha fallito.' }

Write-Host "Segreti OpenCluster impostati (BaseUrl: $baseUrl; utente e password non mostrati). Riavvia il Backend."
