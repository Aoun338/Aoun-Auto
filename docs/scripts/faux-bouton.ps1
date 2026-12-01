# Simule l'appui du gérant sur un bouton Valider ou Refuser, signé comme le ferait Meta.
#
# Exemple (la charge s'affiche dans la console de l'API, après « boutons : ») :
#   ./docs/scripts/faux-bouton.ps1 -Charge "rdv:valider:<id>"
#
# -Secret doit être égal au user-secret WhatsApp:SecretApp de l'API,
# et -Numero au numéro Comptes:TelephoneGerant (sans le +).
param(
    [Parameter(Mandatory = $true)] [string] $Charge,
    [string] $Numero = "21622791940",
    [string] $Secret = "secret-local-de-dev",
    [string] $Url = "http://localhost:5280/api/whatsapp/webhook"
)

$corps = @{
    entry = @(@{ changes = @(@{ value = @{ messages = @(@{
        from      = $Numero
        id        = "wamid.local-$([guid]::NewGuid().ToString('N'))"
        timestamp = "$([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())"
        type      = "button"
        button    = @{ payload = $Charge; text = "Bouton" }
    }) } }) })
} | ConvertTo-Json -Depth 12 -Compress

$octets = [System.Text.Encoding]::UTF8.GetBytes($corps)
$hmac = [System.Security.Cryptography.HMACSHA256]::new([System.Text.Encoding]::UTF8.GetBytes($Secret))
$signature = "sha256=" + (($hmac.ComputeHash($octets) | ForEach-Object { $_.ToString("x2") }) -join "")

Invoke-RestMethod -Method Post -Uri $Url -Body $octets -ContentType "application/json" -Headers @{ "X-Hub-Signature-256" = $signature }
Write-Host "Bouton envoye : $Charge"
