#Requires -Version 7
<#
.SYNOPSIS
Capture les vues de Data/captures.json dans Unity, puis les compare à la carte 2D.

.DESCRIPTION
Code de sortie 0 si tous les contrôles passent, 1 si l'un échoue, 2 si les captures ou la mesure n'ont pas pu se faire.
Résultats dans tools/captures/sortie : rapport.md, diff/, captures/. Un GPU est requis et le projet doit être fermé
dans l'éditeur. Critères : docs/validation-visuelle.md.

.PARAMETER Vues
Identifiants de vues ou d'écrans à traiter, où * remplace n'importe quel texte. Tous par défaut.

.PARAMETER Essais
Noms complets de classes ou de tests EditMode à passer d'abord, dans la même session. Si l'un échoue ou ne tourne pas,
aucune image n'est prise. Résultats dans captures/tests.xml.

.PARAMETER SansCapture
Mesure les captures déjà présentes, sans lancer Unity.

.PARAMETER SansMesure
Écrit les images et s'arrête, pour rendre l'éditeur au plus vite. Code 1 si une vue a échoué. Mesurer ensuite avec
-SansCapture.

.PARAMETER Editor
Chemin de Unity.exe. Par défaut, la version de ProjectVersion.txt installée par Unity Hub.

.PARAMETER TimeoutMinutes
Durée maximale de la session Unity. Un premier import prend à lui seul plus de 10 minutes.
#>
[CmdletBinding()]
param(
    [string[]]$Vues,
    [string[]]$Essais,
    [switch]$SansCapture,
    [switch]$SansMesure,
    [string]$Editor,
    [int]$TimeoutMinutes = 40
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../unity-session.ps1"
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = Join-Path $PSScriptRoot 'sortie'
$captures = Join-Path $output 'captures'
$saves = Join-Path $output 'sauvegardes'
$log = Join-Path $output 'unity.log'
$manifest = Join-Path $captures 'manifest.json'
$filter = @($Vues | Where-Object { $_ }) -join ','
$tests = @($Essais | Where-Object { $_ }) -join ';'

if (-not $SansCapture) {
    if (-not $Editor) {
        $version = (Select-String -Path (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)').Matches[0].Groups[1].Value
        $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
    }
    if (-not (Test-Path $Editor)) {
        Write-Host "ECHEC : éditeur introuvable, $Editor. Préciser -Editor."
        exit 2
    }

    # Une capture d'un lancement précédent passerait pour un résultat de celui-ci.
    if (Test-Path $captures) { Get-ChildItem $captures -File | Where-Object Extension -in '.png', '.json', '.xml' | Remove-Item }
    # Les écrans du jeu lancent une partie : toujours neuve, et jamais dans les sauvegardes du joueur.
    if (Test-Path $saves) { Remove-Item $saves -Recurse }
    New-Item -ItemType Directory -Force $captures, $saves | Out-Null

    $arguments = @('-batchmode', '-projectPath', "`"$project`"", '-logFile', "`"$log`"",
        '-executeMethod', 'RpgEmpire.Editor.Capture.CaptureCommands.Run', '-captureOutput', "`"$captures`"",
        '-rpgSaveDir', "`"$saves`"")
    if ($filter) { $arguments += '-captureViews', "`"$filter`"" }
    if ($tests) { $arguments += '-captureTests', "`"$tests`"" }
    $process = Start-UnityEditor $Editor $arguments $project
    $session = Wait-UnitySession $process $log $manifest $project -TimeoutMinutes $TimeoutMinutes
    if ($session.ClosedAfterResults) { Write-Host "Unity $($session.Note)" }
    # Unity rend 1 dès qu'une vue échoue : le manifeste, écrit en dernier, dit si les autres sont mesurables.
    if (-not (Test-Path $manifest)) {
        Write-Host "ECHEC : aucune capture, $($session.Note), voir $log"
        if (Test-Path $log) {
            Select-String $log -Pattern '\[capture\]', ': error \w+:' | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" }
        }
        exit 2
    }
}

if ($SansMesure) {
    if (-not (Test-Path $manifest)) {
        Write-Host "ECHEC : aucune capture, $manifest manque."
        exit 2
    }
    $failed = (Get-Content $manifest -Raw | ConvertFrom-Json -AsHashtable)['errors']
    if (-not $failed.Count) { exit 0 }
    $failed.GetEnumerator() | Sort-Object Key | ForEach-Object { Write-Host "  $($_.Key) : $($_.Value)" }
    Write-Host "ECHEC : $($failed.Count) vue(s) non capturée(s)."
    exit 1
}

$python = @((Join-Path $PSScriptRoot 'valider.py'))
if ($filter) { $python += '--vues', $filter }
python @python
exit $LASTEXITCODE
