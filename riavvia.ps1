# Riavvia Backend e Client in sviluppo, ognuno nella sua finestra (con i log).
#
#   .\riavvia.ps1                 # ferma e riavvia entrambi
#   .\riavvia.ps1 -Solo Backend   # solo il Backend (es. dopo una modifica al codice .NET)
#   .\riavvia.ps1 -Solo Client
#   .\riavvia.ps1 -Solo Web       # solo il sito pubblico (https://localhost:7180)
#   .\riavvia.ps1 -Ferma          # ferma e basta
#
# Ferma chi occupa le porte (Backend 7064/5187, Client 5173, Web 7180/5280), anche se avviato da un'altra finestra o da VS Code.
param(
    [ValidateSet('Entrambi', 'Backend', 'Client', 'Web')] [string]$Solo = 'Entrambi',
    [switch]$Ferma
)
$ErrorActionPreference = 'Stop'

function Stop-Porte([int[]]$porte) {
    $processi = Get-NetTCPConnection -State Listen -LocalPort $porte -ErrorAction SilentlyContinue | Select-Object -ExpandProperty OwningProcess -Unique
    foreach ($p in $processi) {
        Write-Host "Fermo il processo $p ($((Get-Process -Id $p).ProcessName))"
        Stop-Process -Id $p -Force
    }
    # Attende che le porte si liberino (e la DLL del Backend si sblocchi) prima di ripartire.
    for ($i = 0; $i -lt 20 -and (Get-NetTCPConnection -State Listen -LocalPort $porte -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
}

$backend = $Solo -in 'Entrambi', 'Backend'
$client = $Solo -in 'Entrambi', 'Client'
$web = $Solo -eq 'Web'
if ($backend) { Stop-Porte 7064, 5187 }
if ($client) { Stop-Porte 5173 }
if ($web) { Stop-Porte 7180, 5280 }
if ($Ferma) { Write-Host 'Fermato.'; return }

if ($backend) {
    Start-Process pwsh -WorkingDirectory (Join-Path $PSScriptRoot 'Inlinea.AssoAste.Backend') `
        -ArgumentList '-NoExit', '-Command', '$Host.UI.RawUI.WindowTitle = ''Backend''; dotnet run --launch-profile https'
}
if ($client) {
    Start-Process pwsh -WorkingDirectory (Join-Path $PSScriptRoot 'Inlinea.AssoAste.Client') `
        -ArgumentList '-NoExit', '-Command', '$Host.UI.RawUI.WindowTitle = ''Client''; pnpm dev'
}
if ($web) {
    Start-Process pwsh -WorkingDirectory (Join-Path $PSScriptRoot 'Inlinea.AssoAste.Web') `
        -ArgumentList '-NoExit', '-Command', '$Host.UI.RawUI.WindowTitle = ''Sito''; dotnet run --launch-profile https'
    Write-Host 'Avviato: sito pubblico https://localhost:7180 (pronto quando la finestra lo dice).'
}
if ($backend -or $client) { Write-Host 'Avviato: Backend https://localhost:7064, Client http://localhost:5173 (pronti quando le finestre lo dicono).' }
