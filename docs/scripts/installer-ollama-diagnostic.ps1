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

Write-Host "Téléchargement du modèle $Modele (une seule fois, plusieurs Go)..."
ollama pull $Modele

Write-Host "Essai rapide..."
$corps = @{ model = $Modele; stream = $false; messages = @(@{ role = "user"; content = "Réponds seulement : prêt" }) } | ConvertTo-Json -Depth 5
$debut = Get-Date
$reponse = Invoke-RestMethod "$Url/api/chat" -Method Post -Body ([System.Text.Encoding]::UTF8.GetBytes($corps)) -ContentType "application/json; charset=utf-8" -TimeoutSec 600
$secondes = [int]((Get-Date) - $debut).TotalSeconds
Write-Host "Réponse du modèle : $($reponse.message.content) ($secondes s)"
Write-Host "C'est prêt. Lancez l'API (dotnet run --project src/AounAuto.Api --urls http://localhost:5280) et ouvrez http://localhost:5280/diagnostic"
