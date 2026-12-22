#Requires -Version 7
<#
.SYNOPSIS
Construit RPG Empire pour Windows x64, puis lance l'exécutable pour vérifier son journal et ses images.
.DESCRIPTION
Code de sortie : 0 réussi, 1 en échec, 2 build arrêté parce qu'il était bloqué ou trop long.
.PARAMETER StallMinutes
Durée sans activité au bout de laquelle le build est arrêté, au sens de Wait-UnitySession.
.PARAMETER MaxMinutes
Durée totale au bout de laquelle le build est arrêté. Un premier import a déjà pris 22 min.
.PARAMETER SmokeSeconds
Durée laissée au jeu pour photographier l'intro, le menu, une partie et le diaporama, puis se fermer.
.EXAMPLE
pwsh -File unity/tools/build.ps1 -Version 1.0.0
.EXAMPLE
pwsh -File unity/tools/build.ps1 -SmokeOnly
#>
param(
    [string]$Version = '1.0.0',
    [string]$Output,
    [string]$Editor,
    [double]$StallMinutes = 5,
    [double]$MaxMinutes = 60,
    [int]$SmokeSeconds = 180,
    [switch]$SmokeOnly,
    [switch]$SkipSmoke
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"
. "$PSScriptRoot/hidden-desktop.ps1"

$project = Split-Path $PSScriptRoot -Parent
if (-not $Output) { $Output = Join-Path $project 'Builds/Windows/RPG Empire.exe' }
$Output = [IO.Path]::GetFullPath($Output, $PWD.Path)
$folder = Split-Path $Output -Parent
$exitCode = 1

# Expressions régulières des messages d'erreur sans gravité que le test de fumée doit laisser passer.
$ignoredErrors = @()

function Invoke-UnityBuild {
    if (-not $Editor) {
        $versionFile = Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Raw
        $installed = [regex]::Match($versionFile, 'm_EditorVersion:\s*(\S+)').Groups[1].Value
        $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$installed/Editor/Unity.exe"
    }
    if (-not (Test-Path $Editor)) { throw "Éditeur introuvable : $Editor (préciser -Editor)" }

    New-Item -ItemType Directory -Force $folder | Out-Null
    $log = Join-Path $folder 'build.log'

    # Écrit par WindowsBuild en tout dernier : un Unity figé après l'avoir écrit a fini son travail.
    $result = Join-Path $folder 'build-result.txt'
    if (Test-Path $result) { Remove-Item $result }

    $arguments = @(
        '-batchmode', '-quit', '-projectPath', "`"$project`"", '-buildTarget', 'Win64',
        '-executeMethod', 'RpgEmpire.Editor.Build.WindowsBuild.BuildFromCommandLine',
        '-rpgOutput', "`"$Output`"", '-rpgVersion', $Version, '-logFile', "`"$log`"")

    Write-Host "Build en cours, journal : $log"
    $process = Start-UnityEditor $Editor $arguments $project
    $session = Wait-UnitySession $process $log $result $project -TimeoutMinutes $MaxMinutes -StallMinutes $StallMinutes
    if ($session.ClosedAfterResults) { Write-Host "Unity $($session.Note)" }

    $lines = if (Test-Path $log) { Get-Content $log } else { @() }
    $lines | Where-Object { $_.StartsWith('[build]') } | Write-Host
    if (-not $session.Succeeded) {
        # « code N » : Unity a fini seul. Sinon il a été arrêté.
        if ($session.Note -notmatch '^code ') { $script:exitCode = 2 }
        $lines | Select-String 'error CS|BuildFailedException|^Error|Aborting' |
            Select-Object -Unique -First 20 | Out-Host
        throw "Build en échec ($($session.Note)), voir $log"
    }
}

function Find-LogProblem([string]$Path) {
    $lines = @(Get-Content $Path)
    $patterns = '\w*Exception\b', '^Crash!!!', 'Shader error', 'referenced script .* is missing', 'UnityEngine\.Debug:LogError'
    Select-String -Path $Path -Pattern $patterns | ForEach-Object {
        # Debug.LogError n'apparaît que dans la pile d'appels, écrite sous le message.
        $index = $_.LineNumber - 1
        while ($index -gt 0 -and $lines[$index] -match '^[\w.+`<>]+:[\w.<>|`]+ ?\(') { $index-- }
        $message = $lines[$index]
        if (-not ($ignoredErrors | Where-Object { $message -match $_ })) { "$($index + 1): $message" }
    } | Select-Object -Unique
}

# Le jeu n'accepte qu'une instance : lancé à côté d'une partie ouverte, l'essai se fermerait aussitôt. Cette partie
# peut être celle du joueur : elle n'est jamais arrêtée.
function Assert-GameClosed {
    $open = @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Output)) -ErrorAction SilentlyContinue)
    if ($open) {
        throw "Le jeu est déjà ouvert (processus $($open.Id -join ', ')) : le fermer, puis relancer. Il n'a pas été arrêté."
    }
}

function Test-Player {
    if (-not (Test-Path $Output)) { throw "Exécutable introuvable : $Output" }
    Assert-GameClosed
    $log = Join-Path $folder 'smoke.log'
    if (Test-Path $log) { Remove-Item $log }

    # Un dossier neuf : ni les sauvegardes du joueur, ni les images d'un essai précédent.
    $smoke = Join-Path $folder 'smoke'
    if (Test-Path $smoke) { Remove-Item $smoke -Recurse }
    New-Item -ItemType Directory $smoke | Out-Null

    # -batchmode : pas de fenêtre, et le jeu tourne même sans le focus. Il se ferme seul une fois ses images prises.
    # Le bureau invisible protège l'écran et le clavier de l'utilisateur même si une fenêtre s'ouvrait quand même.
    $process = Start-HiddenDesktopProcess $Output @(
        '-batchmode', '-logFile', "`"$log`"", '-rpgSaveDir', "`"$smoke/saves`"", '-rpgSmoke', "`"$smoke`"")
    try { $finished = $process.WaitForExit($SmokeSeconds * 1000) }
    finally { $null = Stop-HiddenDesktopProcess $process }

    if (-not (Test-Path $log) -or (Get-Item $log).Length -eq 0) { throw "Journal absent ou vide : $log" }
    $problems = @(Find-LogProblem $log)
    if ($problems) {
        $problems | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
        throw "Test de fumée en échec : $($problems.Count) message(s) suspect(s), voir $log"
    }
    if (-not (Select-String $log -Pattern '^\[fumée\] démarré' -Quiet)) {
        throw "Le test de fumée n'a pas démarré : RpgEmpire.Smoke manque à l'exécutable, voir $log"
    }
    if (-not $finished) { throw "Le jeu n'a pas fini son test en $SmokeSeconds s, voir $log" }
    Get-Content $log | Where-Object { $_.StartsWith('[fumée]') } | Write-Host
    if ($process.ExitCode -ne 0) { throw "Test de fumée en échec (code $($process.ExitCode)), images dans $smoke" }
    $missing = @('intro.png', 'menu.png', 'partie.png') + (1..6 | ForEach-Object { "diaporama-$_.png" }) |
        Where-Object { -not (Test-Path (Join-Path $smoke $_)) }
    if ($missing) { throw "Test de fumée incomplet, sans $($missing -join ', '), voir $log" }
    Write-Host "Test de fumée réussi, images dans $smoke"
}

try {
    # Dès maintenant : le savoir après une demi-heure de build ne servirait à rien.
    if (-not $SkipSmoke) { Assert-GameClosed }
    if (-not $SmokeOnly) { Invoke-UnityBuild }
    if (-not $SkipSmoke) { Test-Player }
}
catch {
    Write-Host $_ -ForegroundColor Red
    exit $exitCode
}
