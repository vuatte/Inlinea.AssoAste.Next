# Confronta pagina per pagina il sito legacy e il nuovo sito (stessi percorsi).
# Per ogni percorso: status, <title>, meta description, canonical, primo <h1>, numero di <img> e <a>.
#
#   .\confronta-pagine.ps1 -Legacy https://localhost:44311 -Nuovo https://localhost:7180
#   .\confronta-pagine.ps1 -Legacy ... -Nuovo ... -Percorsi /,/contatti
#
# Esce con codice 1 se trova differenze. Non stampa altro che i valori confrontati (nessun cookie o header).
param(
    [Parameter(Mandatory)] [string]$Legacy,
    [Parameter(Mandatory)] [string]$Nuovo,
    [string[]]$Percorsi = @(
        '/', '/la-nostra-storia', '/il-nostro-metodo', '/perche-sceglierci', '/cookie-policy', '/privacy-policy',
        '/termini-e-condizioni', '/TerminiCondizioni', '/modulo-tipo-di-recesso', '/contrattofirmato',
        '/supporto-tecnico-operativo-al-professionista', '/vendere-nel-privato', '/prepara-la-vendita', '/ottimizza-il-valore-fiscale',
        '/ristruttura-il-debito-e-rilancia', '/concludi-la-tua-vendita-privata', '/pianifica-l-acquisto', '/verifica-prima-di-acquistare',
        '/investi-in-aziende-da-rilanciare', '/come-acquistare-in-asta-old', '/come-acquistare-in-asta', '/consulenza-specializzata',
        '/assistenza-offerta-telematica', '/contatti', '/contatti/conferma', '/non-esiste'
    )
)
$ErrorActionPreference = 'Stop'

function Get-Pagina([string]$base, [string]$percorso) {
    try {
        $r = Invoke-WebRequest -Uri ($base.TrimEnd('/') + $percorso) -SkipCertificateCheck -MaximumRedirection 0 -SkipHttpErrorCheck -UseBasicParsing
        $html = [string]$r.Content
        $primo = { param($pattern) $m = [regex]::Match($html, $pattern, 'IgnoreCase,Singleline'); if ($m.Success) { ([regex]::Replace($m.Groups[1].Value, '<[^>]+>|\s+', ' ')).Trim() } else { '' } }
        [ordered]@{
            Status      = [int]$r.StatusCode
            Title       = & $primo '<title>(.*?)</title>'
            Description = & $primo '<meta\s+name="description"\s+content="([^"]*)"'
            Canonical   = & $primo '<link\s+rel="canonical"\s+href="([^"]*)"'
            H1          = & $primo '<h1[^>]*>(.*?)</h1>'
            Img         = ([regex]::Matches($html, '<img\b', 'IgnoreCase')).Count
            A           = ([regex]::Matches($html, '<a\b', 'IgnoreCase')).Count
        }
    }
    catch { [ordered]@{ Status = "errore: $($_.Exception.Message)" } }
}

$differenze = 0
foreach ($p in $Percorsi) {
    $vecchia = Get-Pagina $Legacy $p
    $nuova = Get-Pagina $Nuovo $p
    $diverse = foreach ($k in $vecchia.Keys) { if ("$($vecchia[$k])" -ne "$($nuova[$k])") { [pscustomobject]@{ Percorso = $p; Campo = $k; Legacy = $vecchia[$k]; Nuovo = $nuova[$k] } } }
    if ($diverse) { $differenze += @($diverse).Count; $diverse | Format-Table -AutoSize -Wrap | Out-String -Width 220 | Write-Host }
    else { Write-Host "OK  $p" }
}
if ($differenze) { Write-Host "$differenze differenze." -ForegroundColor Yellow; exit 1 }
Write-Host 'Nessuna differenza.' -ForegroundColor Green
