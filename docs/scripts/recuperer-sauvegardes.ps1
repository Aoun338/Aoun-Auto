# Copie les sauvegardes de la base du VPS vers le PC : c'est la copie HORS du serveur.
# À lancer chaque jour (Planificateur de tâches, voir docs/mise-en-ligne.md).
# Utilise l'OpenSSH intégré à Windows et la clé SSH du PC.
param(
    [Parameter(Mandatory = $true)] [string] $Serveur,          # ex. : aoun@51.38.x.x
    [string] $Destination = "$env:USERPROFILE\OneDrive\Aoun Auto\sauvegardes",
    [int] $Garder = 30
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Destination | Out-Null

# Liste des sauvegardes du serveur, puis copie de celles qui manquent sur le PC.
$fichiers = ssh $Serveur 'ls -1 /srv/aoun-auto/sauvegardes/*.dump 2>/dev/null; true'
if ($LASTEXITCODE -ne 0) { throw "Connexion SSH impossible à $Serveur." }
foreach ($distant in $fichiers) {
    $nom = Split-Path $distant -Leaf
    if (-not (Test-Path (Join-Path $Destination $nom))) {
        scp "${Serveur}:$distant" (Join-Path $Destination $nom)
        if ($LASTEXITCODE -ne 0) { throw "Copie impossible : $nom" }
        Write-Output "Copiée : $nom"
    }
}

# Photos des inspections : une archive par mois. Celles du mois en cours et du précédent changent encore : recopiées à chaque fois.
$dossierPhotos = Join-Path $Destination 'photos'
New-Item -ItemType Directory -Force $dossierPhotos | Out-Null
$moisRecents = @((Get-Date).ToString('yyyy-MM'), (Get-Date).AddMonths(-1).ToString('yyyy-MM'))
$archives = ssh $Serveur 'ls -1 /srv/aoun-auto/sauvegardes/photos/photos-*.tar.gz 2>/dev/null; true'
foreach ($distant in $archives) {
    $nom = Split-Path $distant -Leaf
    $local = Join-Path $dossierPhotos $nom
    $recent = $moisRecents | Where-Object { $nom -eq "photos-$_.tar.gz" }
    if ($recent -or -not (Test-Path $local)) {
        scp "${Serveur}:$distant" $local
        if ($LASTEXITCODE -ne 0) { throw "Copie impossible : $nom" }
        Write-Output "Photos copiées : $nom"
    }
}

# Garde les $Garder plus récentes sur le PC (les archives de photos sont toutes gardées).
Get-ChildItem $Destination -Filter 'aounauto-*.dump' | Sort-Object Name -Descending |
    Select-Object -Skip $Garder | Remove-Item
