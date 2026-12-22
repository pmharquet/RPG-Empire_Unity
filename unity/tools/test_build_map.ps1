#Requires -Version 7
<#
.SYNOPSIS
Vérifie que le build embarque une carte modifiée pendant que l'éditeur était fermé.
.DESCRIPTION
Copie assets/ et le projet Unity, met la copie à jour, y change une tuile, construit, puis cherche dans le journal
l'import de la carte avant la construction. Le projet d'origine est seulement lu, sauf les journaux, écrits dans
unity/Logs/test-build-map. Le jeu construit n'est pas lancé.
Code de sortie : 0 réussi, 1 en échec.
.PARAMETER Folder
Dossier de la copie, plusieurs Go, sur le même disque que le projet. Il ne doit pas exister et il est supprimé à la fin,
même après un échec. Par défaut « rpg-build-map », à la racine de ce disque.
.EXAMPLE
pwsh -File unity/tools/test_build_map.ps1 -Folder D:/essai-carte
#>
param(
    [string]$Folder,
    [string]$Editor
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"

$source = Split-Path $PSScriptRoot -Parent
$root = Split-Path $source -Parent
$drive = [IO.Path]::GetPathRoot($root)
if (-not $Folder) { $Folder = Join-Path $drive 'rpg-build-map' }
$Folder = [IO.Path]::GetFullPath($Folder, $PWD.Path)
$project = Join-Path $Folder 'unity'
$logs = Join-Path $source 'Logs/test-build-map'
$created = $false
$process = $null
$exitCode = 1

# Sans Library, la copie importerait tout le projet, et l'éditeur ouvert peut être en train de l'écrire.
function Assert-Ready {
    if ([IO.Path]::GetPathRoot($Folder) -ne $drive) { throw "$Folder n'est pas sur le disque du projet, $drive" }
    if (Test-Path $Folder) { throw "$Folder existe déjà : le déplacer ou choisir -Folder." }
    if (-not (Test-Path "$source/Library/ArtifactDB")) { throw "Projet jamais importé : l'ouvrir une fois dans Unity." }
    try { [IO.File]::Open("$source/Library/ArtifactDB", 'Open', 'Read', 'None').Dispose() }
    catch [IO.IOException] { throw "Projet ouvert dans Unity : fermer l'éditeur, puis relancer." }
}

function Copy-Folder([string]$From, [string]$To, [string[]]$Except = @()) {
    # robocopy n'exclut rien si le chemin contient des « / ».
    $Except = @($Except | ForEach-Object { [IO.Path]::GetFullPath($_) })
    robocopy $From $To /E /MT:8 /R:1 /W:1 /NFL /NDL /NJH /NJS /NP /XD @Except /XF *-lock ilpp.pid | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copie de $From en échec (robocopy $LASTEXITCODE)." }
}

# Une tuile du sol prend le numéro de sa voisine de gauche.
function Edit-Tile([string]$Map) {
    $text = [IO.File]::ReadAllText($Map)
    $pattern = [regex]'(?<=[\n,])([1-9]\d*),(?!\1,)([1-9]\d*),'
    $match = $pattern.Match($text, $text.IndexOf('name="sol-1"'))
    if (-not $match.Success) { throw "Aucune tuile à changer dans $Map." }
    $tile = $match.Groups[2]
    [IO.File]::WriteAllText($Map, $text.Remove($tile.Index, $tile.Length).Insert($tile.Index, $match.Groups[1].Value))
    Write-Host "Tuile $($tile.Value) remplacée par $($match.Groups[1].Value) dans $Map"
}

# Un outil de Unity peut garder un fichier ouvert quelques secondes après la fin de l'éditeur.
function Remove-Copy {
    foreach ($attempt in 1..10) {
        Remove-Item $Folder -Recurse -Force -ErrorAction SilentlyContinue
        if (-not (Test-Path $Folder)) { return }
        Start-Sleep -Seconds 3
    }
    Write-Host "Copie à supprimer à la main : $Folder" -ForegroundColor Red
}

# Renvoie le rafraîchissement qui a importé la carte avant la construction, ou $null : le jeu a alors l'ancienne carte.
function Find-MapImport([string[]]$Lines) {
    $imported = $false
    foreach ($line in $Lines) {
        if ($line.StartsWith('[build] Version')) { return $null }
        if ($line.StartsWith('Start importing Assets/RpgEmpire/Content/Map/World.worldmap ')) { $imported = $true }
        if ($imported -and $line -match '^Asset Pipeline Refresh .*Initiated by (\w+)') { return $Matches[1] }
    }
}

try {
    Assert-Ready
    New-Item -ItemType Directory -Force $logs | Out-Null
    Get-ChildItem $logs -Filter *.log | Remove-Item
    Write-Host "Copie du projet dans $Folder"
    $created = $true
    Copy-Folder "$root/assets" "$Folder/assets"
    Copy-Folder $source $project "$source/Temp", "$source/Logs", "$source/Builds", "$source/Library/Bee"

    if (-not $Editor) {
        $version = Get-Content "$project/ProjectSettings/ProjectVersion.txt" -Raw
        $installed = [regex]::Match($version, 'm_EditorVersion:\s*(\S+)').Groups[1].Value
        $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$installed/Editor/Unity.exe"
    }

    # À jour avant le changement : le build n'a ensuite plus que la tuile comme raison d'importer la carte.
    Write-Host 'Mise à jour de la copie'
    $log = Join-Path $logs 'refresh.log'
    $process = Start-UnityEditor $Editor @(
        '-batchmode', '-quit', '-projectPath', "`"$project`"", '-buildTarget', 'Win64',
        '-executeMethod', 'RpgEmpire.Editor.Map.TiledSources.Refresh', '-logFile', "`"$log`"") $project
    $session = Wait-UnitySession $process $log -Project $project -TimeoutMinutes 60
    if (-not $session.Succeeded) { throw "Mise à jour en échec ($($session.Note)), voir $log" }

    Edit-Tile "$Folder/assets/rpg-map.tmx"
    $log = Join-Path $logs 'build.log'
    pwsh -NoProfile -File "$project/tools/build.ps1" -SkipSmoke -Editor $Editor
    $code = $LASTEXITCODE
    Copy-Item "$project/Builds/Windows/build.log" $log -ErrorAction SilentlyContinue
    if ($code -ne 0) { throw "Build en échec (code $code), voir $log" }

    $refresh = Find-MapImport ([IO.File]::ReadAllLines($log))
    if (-not $refresh) { throw "La carte n'a pas été importée avant la construction : le jeu a l'ancienne, voir $log" }
    Write-Host "Réussi : carte modifiée importée avant la construction, par $refresh"
    $exitCode = 0
}
catch { Write-Host $_ -ForegroundColor Red }
finally {
    # Script interrompu pendant la mise à jour : l'éditeur de la copie est encore ouvert.
    if ($process -and -not $process.HasExited) { $null = Stop-UnitySession $process $project }
    # Seulement une copie faite ici : un dossier qui existait déjà n'est pas touché.
    if ($created) { Remove-Copy }
}
exit $exitCode
