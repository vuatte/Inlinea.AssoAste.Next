# Copia la configurazione DocuSign (account DEMO, login JWT) dalle variabili d'ambiente del CRM SANDBOX
# (var_docusign_api_*) ai segreti utente (user-secrets) del Backend, sezione DocuSign:*.
# Richiede i segreti Crm:* (vedi imposta-segreti-crm.ps1). Non stampa mai i segreti; i valori passano a
# dotnet user-secrets da stdin (niente riga di comando) e restano solo nel profilo Windows di chi lo lancia.
# Esempio:  .\imposta-segreti-docusign.ps1
$ErrorActionPreference = 'Stop'
$progetto = Split-Path -Parent $PSScriptRoot   # cartella Inlinea.AssoAste.Backend

$sec = @{}
dotnet user-secrets list --project $progetto | ForEach-Object { $k, $v = $_ -split ' = ', 2; $sec[$k] = $v }
foreach ($k in 'Crm:TenantId', 'Crm:ClientId', 'Crm:ClientSecret', 'Crm:SandboxHost') {
    if ([string]::IsNullOrWhiteSpace($sec[$k])) { throw "Manca $k negli user-secrets: lancia prima imposta-segreti-crm.ps1." }
}

# Solo la sandbox: la produzione potrebbe avere un account DocuSign reale.
$crm = "https://$($sec['Crm:SandboxHost'])"
$token = (Invoke-RestMethod -Method Post "https://login.microsoftonline.com/$($sec['Crm:TenantId'])/oauth2/v2.0/token" -Body @{
        grant_type = 'client_credentials'; client_id = $sec['Crm:ClientId']; client_secret = $sec['Crm:ClientSecret']; scope = "$crm/.default"
    }).access_token
$filtro = "`$select=schemaname,defaultvalue&`$filter=startswith(schemaname,'var_docusign_api_')&`$expand=environmentvariabledefinition_environmentvariablevalue(`$select=value)"
$defs = (Invoke-RestMethod -Headers @{ Authorization = "Bearer $token"; Accept = 'application/json' } "$crm/api/data/v9.2/environmentvariabledefinitions?$filtro").value

function Leggi([string]$nome) {
    $d = $defs | Where-Object schemaname -eq "var_docusign_api_$nome"
    $v = @($d.environmentvariabledefinition_environmentvariablevalue)[0].value
    if ([string]::IsNullOrWhiteSpace($v)) { $v = $d.defaultvalue }
    if ([string]::IsNullOrWhiteSpace($v)) { throw "Variabile var_docusign_api_$nome mancante o vuota nel CRM $($sec['Crm:SandboxHost'])." }
    $v.Trim()
}

$authServer = Leggi 'baseurl'
if ($authServer -ne 'account-d.docusign.com') { throw "Il CRM punta a $authServer, non all'ambiente demo di DocuSign: interrotto." }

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
# JSON piatto su stdin: dotnet user-secrets lo unisce ai segreti esistenti senza toccare le altre chiavi.
$valori | ConvertTo-Json -Compress | dotnet user-secrets set --project $progetto | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets set ha fallito.' }

Write-Host "Segreti DocuSign impostati da $($sec['Crm:SandboxHost']) (ambiente $authServer; chiavi e id non mostrati): $($valori.Keys -join ', ')"
