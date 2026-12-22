#Requires -Version 7
<#
.SYNOPSIS
Remplit Assets/Scenes/Bootstrap.unity, composants et références, puis la contrôle avec references.py.

.DESCRIPTION
Relançable : rien n'est ajouté en double. S'il manque un objet, un fichier ou un champ obligatoire, il est nommé et la
scène reste intacte. Le projet doit être fermé dans l'éditeur. Règles : Editor/Scenes/BootstrapScene.cs.
Code de sortie : 0 scène complète, 1 référence manquante ou défaut trouvé par references.py, 2 Unity n'a pas pu finir.

.PARAMETER Editor
Chemin de Unity.exe. Par défaut, la version de ProjectVersion.txt installée par Unity Hub.

.PARAMETER MaxMinutes
Durée maximale. Un premier import a déjà pris 22 min.

.EXAMPLE
pwsh -File unity/tools/remplir-scene.ps1
#>
param(
    [string]$Editor,
    [double]$MaxMinutes = 60
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"

$project = Split-Path $PSScriptRoot -Parent
if (-not $Editor) {
    $versionFile = Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Raw
    $installed = [regex]::Match($versionFile, 'm_EditorVersion:\s*(\S+)').Groups[1].Value
    $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$installed/Editor/Unity.exe"
}
if (-not (Test-Path $Editor)) {
    Write-Host "ECHEC : éditeur introuvable, $Editor. Préciser -Editor."
    exit 2
}

$results = Join-Path $project 'TestResults'
New-Item -ItemType Directory -Force $results | Out-Null
$log = Join-Path $results 'remplir-scene.log'
if (Test-Path $log) { Remove-Item $log }

$arguments = @('-batchmode', '-quit', '-projectPath', "`"$project`"", '-logFile', "`"$log`"",
    '-executeMethod', 'RpgEmpire.Editor.Scenes.BootstrapScene.FillAndSave')
Write-Host "Remplissage en cours, journal : $log"
$process = Start-UnityEditor $Editor $arguments $project
$scene = Join-Path $project 'Assets/Scenes/Bootstrap.unity'
$session = Wait-UnitySession $process $log $scene $project -TimeoutMinutes $MaxMinutes

$lines = @(if (Test-Path $log) { Get-Content $log })
$messages = @($lines | Where-Object { $_.StartsWith('[scene]') })
$messages | Write-Host
if (-not $session.Succeeded) {
    if (-not $messages) {
        $lines | Select-String ': error \w+:', '^\w*Exception: ', 'Aborting batchmode' |
            Select-Object -Unique -First 20 | ForEach-Object { Write-Host "  $($_.Line)" }
    }
    Write-Host "ECHEC : scène non enregistrée ($($session.Note)), voir $log"
    exit ($messages ? 1 : 2)
}

$env:PYTHONIOENCODING = 'utf-8'
python (Join-Path $PSScriptRoot 'references.py') --projet $project --editeur $Editor
exit $LASTEXITCODE
