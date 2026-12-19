# Installe l'IA locale gratuite (Ollama) pour le module Diagnostic, sur le PC Windows de développement.
# Usage (PowerShell, depuis la racine du dépôt) :  ./docs/scripts/installer-ollama-diagnostic.ps1
# Ne touche à aucun secret : en développement, appsettings.Development.json règle déjà Diagnostic:Fournisseur = ollama.
param(
    [string]$Modele = "gemma4:e4b",   # texte + photos de carte grise, environ 7 à 10 Go à télécharger
    [string]$Url = "http://localhost:11434"
)
$ErrorActionPreference = "Stop"

if (-not (Get-Command ollama -ErrorAction SilentlyContinue)) {
    Write-Host "Ollama n'est pas installé : installation avec winget..."
    winget install --id Ollama.Ollama -e --accept-source-agreements --accept-package-agreements
    Write-Host "Fermez puis rouvrez PowerShell (pour que la commande « ollama » soit trouvée), puis relancez ce script."
    exit 0
}

try {
    Invoke-RestMethod "$Url/api/tags" -TimeoutSec 5 | Out-Null
} catch {
    Write-Host "Ollama ne répond pas sur $Url : lancez l'application Ollama (menu Démarrer), puis relancez ce script."
    exit 1
}

# Le téléchargement peut être coupé (réseau, Ollama qui redémarre) : on relance, il reprend là où il s'était arrêté.
$essais = 3
for ($i = 1; $i -le $essais; $i++) {
    Write-Host "Téléchargement du modèle $Modele (une seule fois, plusieurs Go), essai $i sur $essais..."
    ollama pull $Modele
    if ($LASTEXITCODE -eq 0) { break }
    if ($i -lt $essais) {
        Write-Host "Le téléchargement s'est interrompu. Nouvel essai dans 20 secondes..."
        Start-Sleep -Seconds 20
    }
}

$installes = @()
try { $installes = @((Invoke-RestMethod "$Url/api/tags" -TimeoutSec 10).models.name) } catch { }
if ($LASTEXITCODE -ne 0 -or -not ($installes -contains $Modele)) {
    Write-Host ""
    Write-Host "ÉCHEC : le modèle $Modele n'a pas pu être téléchargé après $essais essais." -ForegroundColor Red
    Write-Host "Vérifiez la connexion internet et l'espace disque, vérifiez qu'Ollama est bien lancé (icône près de l'horloge)," -ForegroundColor Red
    Write-Host "puis relancez ce script : le téléchargement reprendra là où il s'est arrêté." -ForegroundColor Red
    exit 1
}

Write-Host "Essai rapide (le premier appel peut prendre 1 à 2 minutes, le temps de charger le modèle)..."
$corps = @{ model = $Modele; stream = $false; messages = @(@{ role = "user"; content = "Réponds seulement : prêt" }) } | ConvertTo-Json -Depth 5
$debut = Get-Date
try {
    $reponse = Invoke-RestMethod "$Url/api/chat" -Method Post -Body ([System.Text.Encoding]::UTF8.GetBytes($corps)) -ContentType "application/json; charset=utf-8" -TimeoutSec 600
} catch {
    Write-Host ""
    Write-Host "ÉCHEC : le modèle est installé mais n'a pas répondu à l'essai ($($_.Exception.Message))." -ForegroundColor Red
    Write-Host "Vérifiez qu'Ollama est bien lancé, puis relancez ce script (le modèle ne sera pas retéléchargé)." -ForegroundColor Red
    exit 1
}
$secondes = [int]((Get-Date) - $debut).TotalSeconds
Write-Host "Réponse du modèle : $($reponse.message.content) ($secondes s)"
Write-Host "C'est prêt. Lancez l'API (dotnet run --project src/AounAuto.Api --urls http://localhost:5280) et ouvrez http://localhost:5280/diagnostic"
