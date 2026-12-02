# Copia la configurazione DocuSign (account DEMO, login JWT) dalle variabili d'ambiente del CRM SANDBOX
# (var_docusign_api_*) ai segreti utente (user-secrets) del Backend, sezione DocuSign:*.
# Richiede i segreti Crm:* (vedi imposta-segreti-crm.ps1). Non stampa mai i segreti; i valori passano a
# dotnet user-secrets da stdin (niente riga di comando) e restano solo nel profilo Windows di chi lo lancia.
# Con -Produzione -CrmHost <host> legge invece dal CRM di PRODUZIONE e accetta solo account.docusign.com
# (senza -Produzione accetta solo account-d.docusign.com). Attenzione: i valori di produzione vanno comunque
# nella configurazione del server: con -Produzione gli user-secrets NON vengono toccati, i valori vanno nel file
# -FileOutput (fuori dal repo) da copiare sul server e cancellare. Usa le stesse credenziali Crm:*
# (l'app Entra deve avere accesso anche al CRM di produzione).
# Esempio:  .\imposta-segreti-docusign.ps1
#           .\imposta-segreti-docusign.ps1 -Produzione -CrmHost nomeorg.crm4.dynamics.com
[CmdletBinding()]
param(
    [switch]$Produzione,
    [string]$CrmHost,   # obbligatorio con -Produzione: nessun segreto conserva l'host di produzione
    [string]$FileOutput # obbligatorio con -Produzione: file JSON (fuori dal repo) dove scrivere i valori
)
$ErrorActionPreference = 'Stop'
$progetto = Split-Path -Parent $PSScriptRoot   # cartella Inlinea.AssoAste.Backend

$sec = @{}
dotnet user-secrets list --project $progetto | ForEach-Object { $k, $v = $_ -split ' = ', 2; $sec[$k] = $v }
foreach ($k in 'Crm:TenantId', 'Crm:ClientId', 'Crm:ClientSecret') {
    if ([string]::IsNullOrWhiteSpace($sec[$k])) { throw "Manca $k negli user-secrets: lancia prima imposta-segreti-crm.ps1." }
}
if ($Produzione) {
    if ([string]::IsNullOrWhiteSpace($CrmHost)) { throw 'Con -Produzione serve -CrmHost <host del CRM di produzione>.' }
    if ($CrmHost -match '^https?://') { $CrmHost = ([uri]$CrmHost).Host }
    $hostCrm = $CrmHost
    $authAtteso = 'account.docusign.com'
    if ([string]::IsNullOrWhiteSpace($FileOutput)) { throw 'Con -Produzione serve -FileOutput <file JSON fuori dal repo>.' }
    $FileOutput = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($FileOutput)
    $radiceRepo = [IO.Path]::GetFullPath((Split-Path -Parent $progetto)).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    if ($FileOutput.StartsWith($radiceRepo, [StringComparison]::OrdinalIgnoreCase)) { throw "-FileOutput e' dentro il repository ($radiceRepo): scegli un percorso fuori." }
} else {
    if ([string]::IsNullOrWhiteSpace($sec['Crm:SandboxHost'])) { throw 'Manca Crm:SandboxHost negli user-secrets: lancia prima imposta-segreti-crm.ps1.' }
    $hostCrm = $sec['Crm:SandboxHost']
    $authAtteso = 'account-d.docusign.com'
}
$crm = "https://$hostCrm"
$token = (Invoke-RestMethod -Method Post "https://login.microsoftonline.com/$($sec['Crm:TenantId'])/oauth2/v2.0/token" -Body @{
        grant_type = 'client_credentials'; client_id = $sec['Crm:ClientId']; client_secret = $sec['Crm:ClientSecret']; scope = "$crm/.default"
    }).access_token
$filtro = "`$select=schemaname,defaultvalue&`$filter=startswith(schemaname,'var_docusign_api_')&`$expand=environmentvariabledefinition_environmentvariablevalue(`$select=value)"
$defs = (Invoke-RestMethod -Headers @{ Authorization = "Bearer $token"; Accept = 'application/json' } "$crm/api/data/v9.2/environmentvariabledefinitions?$filtro").value

function Leggi([string]$nome) {
    $d = $defs | Where-Object schemaname -eq "var_docusign_api_$nome"
    $v = @($d.environmentvariabledefinition_environmentvariablevalue)[0].value
    if ([string]::IsNullOrWhiteSpace($v)) { $v = $d.defaultvalue }
    if ([string]::IsNullOrWhiteSpace($v)) { throw "Variabile var_docusign_api_$nome mancante o vuota nel CRM $hostCrm." }
    $v.Trim()
}

$authServer = Leggi 'baseurl'
if ($authServer -ne $authAtteso) { throw "Il CRM punta a $authServer, mi aspettavo $authAtteso ($(if ($Produzione) { 'produzione' } else { 'demo' })): interrotto." }

$valori = [ordered]@{
    'DocuSign:AuthServer'      = $authServer             # host OAuth (demo); il base path REST si ricava da /oauth/userinfo
    'DocuSign:IntegrationKey'  = Leggi 'integrationkey'
    'DocuSign:UserId'          = Leggi 'userid'          # utente impersonato con il JWT grant
    'DocuSign:AccountId'       = Leggi 'accountid'
    'DocuSign:Scope'           = Leggi 'scope'
    # Chiave RSA (PEM) dell'integration key: nel CRM gli a capo sono scritti come "\r\n" letterali.
    'DocuSign:PrivateKey'      = (Leggi 'privatekey').Replace('\r', '').Replace('\n', "`n")
    'DocuSign:StripeGatewayId' = Leggi 'stripegatewayid' # gateway di pagamento Stripe collegato all'account DocuSign
}
if ($Produzione) {
    # Nel JSON annidato la sezione DocuSign vale gia' come prefisso: chiavi senza "DocuSign:".
    $annidati = [ordered]@{}; foreach ($k in $valori.Keys) { $annidati[$k -replace "^DocuSign:", ""] = $valori[$k] }
    # Niente user-secrets: le chiavi di produzione in locale farebbero partire buste vere dall'account reale.
    [IO.File]::WriteAllText($FileOutput, (@{ DocuSign = $annidati } | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding($false)))
    Write-Host "Valori di PRODUZIONE scritti in $FileOutput (chiavi: $($valori.Keys -join ', '); valori non mostrati)."
    Write-Warning 'Copia i valori nella configurazione del server e CANCELLA il file. Gli user-secrets non sono stati modificati.'
    return
}
# JSON piatto su stdin: dotnet user-secrets lo unisce ai segreti esistenti senza toccare le altre chiavi.
$valori | ConvertTo-Json -Compress | dotnet user-secrets set --project $progetto | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets set ha fallito.' }

Write-Host "Segreti DocuSign impostati da $hostCrm (ambiente $authServer; chiavi e id non mostrati): $($valori.Keys -join ', ')"
