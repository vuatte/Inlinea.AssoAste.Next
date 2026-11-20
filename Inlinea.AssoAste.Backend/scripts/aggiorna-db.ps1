# Applica al database le migration EF del Backend, con l'autenticazione Windows di chi lancia lo script.
# L'account deve poter creare schemi e tabelle (CREATE SCHEMA / CREATE TABLE): non è quello dell'applicazione.
#
# Esempi (da qualunque cartella):
#   .\aggiorna-db.ps1                                  # applica al database di sviluppo (DBSERVERAG-DEV / ASSOASTE)
#   .\aggiorna-db.ps1 -Server DBSERVERAG               # altro server
#   .\aggiorna-db.ps1 -SoloScript                      # NON tocca il database: genera lo script SQL idempotente
#                                                      # in %TEMP%\migrazioni-assoaste.sql da far eseguire a un DBA
# Nessuna credenziale in questo file: non scriverne mai.
param(
    [string]$Server   = 'DBSERVERAG-DEV',
    [string]$Database = 'ASSOASTE',
    [switch]$SoloScript
)
$ErrorActionPreference = 'Stop'

$backend = Split-Path -Parent $PSScriptRoot   # cartella Inlinea.AssoAste.Backend
Push-Location $backend
try {
    if ($SoloScript) {
        $out = Join-Path $env:TEMP 'migrazioni-assoaste.sql'
        dotnet ef migrations script --idempotent -o $out --configuration Release
        if ($LASTEXITCODE -ne 0) { throw 'Generazione dello script fallita.' }
        Write-Host "Script generato: $out"
    }
    else {
        Write-Host "Applico le migration a $Server / $Database con l'account Windows corrente..."
        $conn = "Server=$Server;Database=$Database;Integrated Security=true;TrustServerCertificate=true"
        # Release: la build Debug fallisce se il Backend è avviato (DLL bloccata).
        dotnet ef database update --connection $conn --configuration Release
        if ($LASTEXITCODE -ne 0) { throw 'dotnet ef database update fallito (vedi errore sopra).' }
        Write-Host 'Migration applicate.'
    }
}
finally {
    Pop-Location
}
