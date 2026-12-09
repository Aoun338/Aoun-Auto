# Envoie à l'API locale un faux message WhatsApp, signé comme le ferait Meta.
# Sert à tester l'agent sans compte Meta ni tunnel.
#
# Exemple :
#   ./docs/scripts/faux-message.ps1 -Texte "Combien coûte un lavage complet ?"
#
# -Secret doit être égal au user-secret WhatsApp:SecretApp de l'API.
param(
    [Parameter(Mandatory = $true)] [string] $Texte,
    [string] $Numero = "21653106714",
    [string] $Nom = "Client test",
    [string] $Secret = "secret-local-de-dev",
    [string] $Url = "http://localhost:5280/api/whatsapp/webhook"
)

$horodatage = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$corps = @{
    object = "whatsapp_business_account"
    entry  = @(@{
        id      = "local"
        changes = @(@{
            field = "messages"
            value = @{
                messaging_product = "whatsapp"
                metadata          = @{ phone_number_id = "local" }
                contacts          = @(@{ profile = @{ name = $Nom }; wa_id = $Numero })
                messages          = @(@{
                    from      = $Numero
                    id        = "wamid.local-$([guid]::NewGuid().ToString('N'))"
                    timestamp = "$horodatage"
                    type      = "text"
                    text      = @{ body = $Texte }
                })
            }
        })
    })
} | ConvertTo-Json -Depth 10 -Compress

$octets = [System.Text.Encoding]::UTF8.GetBytes($corps)
$hmac = [System.Security.Cryptography.HMACSHA256]::new([System.Text.Encoding]::UTF8.GetBytes($Secret))
$signature = "sha256=" + (($hmac.ComputeHash($octets) | ForEach-Object { $_.ToString("x2") }) -join "")

Invoke-RestMethod -Method Post -Uri $Url -Body $octets -ContentType "application/json" -Headers @{ "X-Hub-Signature-256" = $signature }
Write-Host "Message envoyé. Ouvrez http://localhost:5280/messages pour voir la réponse de l'agent."
