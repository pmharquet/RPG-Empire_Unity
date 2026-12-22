#Requires -Version 7
<#
.SYNOPSIS
Vérifie le projet : compilation éditeur et exécutable, tests EditMode et PlayMode, comparaisons avec le jeu Java.

.DESCRIPTION
Code de sortie : 0 tout passe, 1 au moins un échec, 2 aucun échec mais un contrôle n'a pas pu tourner. La dernière
ligne nomme les échecs et les contrôles manquants. Journaux et résultats NUnit dans unity/TestResults.
Un test ignoré ou sans conclusion est un échec, sauf ceux de $manualTests.
Un GPU est requis : les tests PlayMode comparent des images rendues. Le projet doit être fermé dans l'éditeur.
Les comparaisons demandent Python avec numpy, Pillow et scipy, et une fois reference/ecrans_java.py, qui demande un JDK.
Les sons et la vidéo convertis sont contrôlés avec ffmpeg et ffprobe.
Une exception écrite au journal hors d'un test est un échec, même si tous les tests passent.

.PARAMETER Pure
Ne lance que Domain, Tiled, les calculs de l'import de la carte et leurs tests avec dotnet, sans éditeur.

.PARAMETER Tools
Ne lance que les tests des scripts Python, tous les test_*.py de unity/tools : à faire quand un script change.

.PARAMETER Strict
Échoue aussi sur les avertissements C# du projet.

.PARAMETER Editor
Chemin de Unity.exe. Par défaut, la version de ProjectVersion.txt installée par Unity Hub.

.PARAMETER TimeoutMinutes
Durée maximale de la session Unity. Un premier import a déjà pris 22 min.

.PARAMETER StallMinutes
Durée sans activité (journal, CPU, disque) au-delà de laquelle l'éditeur est jugé figé et arrêté.
#>
[CmdletBinding()]
param(
    [switch]$Pure,
    [switch]$Tools,
    [switch]$Strict,
    [string]$Editor,
    [int]$TimeoutMinutes = 90,
    [int]$StallMinutes = 10
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$project = Split-Path $PSScriptRoot -Parent
$results = Join-Path $project 'TestResults'
New-Item -ItemType Directory -Force $results | Out-Null
$failures = [System.Collections.Generic.List[string]]::new()
$missing = [System.Collections.Generic.List[string]]::new()
$warnings = [System.Collections.Generic.HashSet[string]]::new()

# Tests [Explicit], qui ne se lancent qu'à la demande : écriture de fichiers, mesures, test qui boucle exprès.
$manualTests = @(
    'RpgEmpire.Tests.EditMode.Shadows.ShadowMapSurveyTests.ExportShadowImage'
    'RpgEmpire.Tests.EditMode.Shadows.ShadowVolumeTextTests.WriteDataFile'
    'RpgEmpire.Tests.PlayMode.EndlessTest.NeverEnds'
    'RpgEmpire.Tests.PlayMode.Performance.CameraSweepTests.*'
    'RpgEmpire.Tests.PlayMode.Performance.NightLightsTests.*'
    'RpgEmpire.Tests.PlayMode.Performance.ZoneLoadTests.*'
)

function Write-Step([string]$Name, [bool]$Succeeded, [string]$Detail) {
    $label = $Succeeded ? 'OK   ' : 'ECHEC'
    Write-Host ('{0} {1,-17} {2}' -f $label, $Name, $Detail)
    if (-not $Succeeded) { $failures.Add($Name) }
}

# Un contrôle qui n'a pas pu tourner n'est ni un succès ni un défaut du projet.
function Write-Missing([string]$Name, [string]$Detail) {
    Write-Host ('ABSENT {0,-17} {1}' -f $Name, $Detail)
    $missing.Add($Name)
}

function Add-Warnings([string[]]$Lines) {
    foreach ($line in $Lines) {
        if ($line -match '(Assets[\\/]RpgEmpire[\\/].*?: warning \w+: .*?)(\s\[.*\])?$') {
            [void]$warnings.Add($Matches[1].Replace('\', '/'))
        }
    }
}

# Résume un rapport NUnit 3, affiche les échecs et les tests non exécutés. Zéro test exécuté compte comme un échec.
function Read-TestReport([string]$Path) {
    if (-not (Test-Path $Path)) { return @{ Succeeded = $false; Detail = 'aucun rapport de tests' } }
    $run = ([xml](Get-Content $Path -Raw)).'test-run'
    foreach ($case in $run.SelectNodes('//test-case[@result="Failed"]')) {
        $message = "$($case.SelectSingleNode('failure/message').InnerText)".Trim()
        Write-Host "  - $($case.fullname)`n    $($message -replace '\r?\n', "`n    ")"
    }
    $manual = $refused = 0
    foreach ($case in $run.SelectNodes('//test-case[@result="Skipped" or @result="Inconclusive"]')) {
        $isManual = $case.label -eq 'Explicit' -and ($manualTests | Where-Object { $case.fullname -like $_ })
        if ($isManual) { $manual++ } else { $refused++ }
        $reason = "$($case.SelectSingleNode('reason/message').InnerText)".Trim() -replace '\s*\r?\n\s*', ' '
        $state = $isManual ? 'à la demande' : 'NON EXÉCUTÉ'
        Write-Host "  - $state : $($case.fullname)`n    $($reason ? $reason : 'sans raison')"
    }
    $passed = [int]$run.passed
    $succeeded = $run.result -like 'Passed*' -and [int]$run.failed -eq 0 -and $passed -gt 0 -and $refused -eq 0
    $detail = "$passed/$($run.total) tests"
    if ($manual) { $detail += ", $manual à la demande" }
    if ($refused) { $detail += ", $refused non exécuté(s)" }
    # Unity écrit la durée avec la virgule du système.
    $detail += ', {0:0.0} s' -f [double]::Parse("$($run.duration)".Replace(',', '.'), [cultureinfo]::InvariantCulture)
    @{ Succeeded = $succeeded; Detail = $detail }
}

# Une session bloquée après avoir écrit ses résultats est fermée : le journal se lit donc dans tous les cas.
function Invoke-Unity([string[]]$Arguments, [string[]]$Expected) {
    $log = Join-Path $results 'unity.log'
    Remove-Item $log -ErrorAction Ignore
    # Un test qui démarre une partie écrit ici, jamais dans la sauvegarde du joueur.
    $saves = Join-Path $results 'saves'
    Remove-Item $saves -Recurse -Force -ErrorAction Ignore
    $all = @('-batchmode', '-projectPath', "`"$project`"", '-logFile', "`"$log`"", '-rpgSaveDir', "`"$saves`"") + $Arguments
    $process = Start-UnityEditor $Editor $all $project
    # Un parcours de jeu a droit à 20 min (JourneyFixture) : son propre délai doit tomber avant celui-ci.
    $session = Wait-UnitySession $process $log $Expected $project -TimeoutMinutes $TimeoutMinutes -StallMinutes $StallMinutes -TestMinutes 22
    $lines = @(if (Test-Path $log) { Get-Content $log })
    Add-Warnings $lines
    @{ Succeeded = $session.Succeeded; Log = $lines; Note = "$($session.Note), voir $log" }
}

# Unity juge lui-même une exception levée pendant un test. Hors d'un test, à la fermeture d'une scène par exemple, elle
# ne se voit que dans le journal. Les lignes « [Test] » viennent de Tests/PlayMode/TestLog.cs.
function Find-StrayException([string[]]$Lines) {
    $inTest = $false
    foreach ($line in $Lines) {
        if ($line.StartsWith('[Test] DEBUT ')) { $inTest = $true }
        elseif ($line.StartsWith('[Test] FIN ')) { $inTest = $false }
        elseif (-not $inTest -and $line -cmatch '^(\w+\.)*\w*Exception(:| )') { $line }
    }
}

# Une fenêtre qui s'ouvre prend le clavier à celui qui écrit : chaque Start-Process doit la cacher. -NoNewWindow ne
# suffit pas : il n'agit que sur la console, pas sur la fenêtre d'un programme graphique.
function Find-VisibleStart {
    foreach ($file in Get-ChildItem $PSScriptRoot -Recurse -Filter '*.ps1') {
        $ast = [Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
        $starts = $ast.FindAll({ param($node) $node -is [Management.Automation.Language.CommandAst] -and
                $node.GetCommandName() -in 'Start-Process', 'saps', 'start' }, $true)
        foreach ($start in $starts) {
            if ($start.Extent.Text -match '-WindowStyle[\s:]+[''"]?Hidden\b') { continue }
            "$([IO.Path]::GetRelativePath($PSScriptRoot, $file.FullName)):$($start.Extent.StartLineNumber)"
        }
    }
}

# Lance ensemble des scripts de unity/tools : nom de l'étape, puis script et options. Code 0 : aucun défaut ; 1 : défaut ;
# le reste, ou un module Python absent : le contrôle n'a pas eu lieu.
function Invoke-PythonCheck([Collections.IDictionary]$Checks) {
    $env:PYTHONUTF8 = '1'
    $env:PYTHONDONTWRITEBYTECODE = '1'
    $tools = $PSScriptRoot
    $python = (Get-Command python -CommandType Application -ErrorAction Ignore | Select-Object -First 1).Source
    $runs = @($Checks.GetEnumerator() | ForEach-Object -Parallel {
            $script = @($_.Value)[0]
            $options = @($_.Value | Select-Object -Skip 1)
            $run = @{ Name = $_.Key; Script = $script; Code = -1; Seconds = 0; Lines = @(); Reason = $null }
            $path = Join-Path $using:tools $script
            if (-not $using:python) { $run.Reason = 'Python introuvable dans le PATH' }
            elseif (-not (Test-Path $path)) { $run.Reason = 'script introuvable' }
            else {
                $timer = [Diagnostics.Stopwatch]::StartNew()
                $output = @(& $using:python $path @options 2>&1 | Where-Object { "$_".Trim() })
                $run.Code = $LASTEXITCODE
                $run.Lines = @($output | ForEach-Object { "$_" })
                $said = $output | Where-Object { $_ -is [Management.Automation.ErrorRecord] } | Select-Object -Last 1
                $run.Reason = "$($said ?? "code $($run.Code)")"
                $run.Seconds = $timer.Elapsed.TotalSeconds
            }
            $run
        })
    foreach ($name in $Checks.Keys) {
        $run = $runs | Where-Object { $_.Name -eq $name }
        $detail = '{0}, {1:0} s' -f $run.Script, $run.Seconds
        $skipped = $run.Lines -match '^OK \(.*skipped=|^Ran 0 tests'
        if ($run.Code -eq 0 -and $skipped) { Write-Missing $name "$detail : tests ignorés, $($skipped[0])"; continue }
        if ($run.Code -eq 0) { Write-Step $name $true $detail; continue }
        if ($run.Code -eq 1 -and -not ($run.Lines -match '^ModuleNotFoundError: ')) {
            # Deux contrôles peuvent porter le même nom de fichier : le journal prend tout le chemin du script.
            $log = Join-Path $results "$($run.Script -replace '\.py$' -replace '/', '-').log"
            $run.Lines | Set-Content $log
            $run.Lines | Select-Object -Last 15 | ForEach-Object { Write-Host "  $_" }
            Write-Step $name $false "$detail, voir $log"
        }
        else { Write-Missing $name ("$detail : $($run.Reason)" -replace '(?<=^.{200}).+', '...') }
    }
}

function Complete-Verification {
    if ($warnings.Count -gt 0) {
        Write-Host "$($warnings.Count) avertissement(s) C# :"
        $warnings | Sort-Object | ForEach-Object { Write-Host "  $_" }
        if ($Strict) { $failures.Add('avertissements') }
    }
    $unchecked = $missing.Count -gt 0 ? "non contrôlé : $($missing -join ', ')" : $null
    if ($failures.Count -gt 0) {
        Write-Host "ECHEC : $($failures -join ', ')$($unchecked ? " ; $unchecked" : '')"
        exit 1
    }
    if ($unchecked) {
        Write-Host "INCOMPLET, $unchecked"
        exit 2
    }
    Write-Host 'Tout est vert.'
    exit 0
}

$visible = @(Find-VisibleStart)
$visible | ForEach-Object { Write-Host "  $_ : Start-Process sans -WindowStyle Hidden" }
Write-Step 'Fenêtres' ($visible.Count -eq 0) "$($visible.Count) lancement(s) visible(s)"

if ($Tools) {
    $tests = [ordered]@{}
    foreach ($file in Get-ChildItem $PSScriptRoot -Recurse -Filter 'test_*.py') {
        $script = [IO.Path]::GetRelativePath($PSScriptRoot, $file.FullName).Replace('\', '/')
        $tests["$($file.Directory.Name)/$($file.BaseName)"] = $script
    }
    Invoke-PythonCheck $tests
    Complete-Verification
}

if ($Pure) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $report = Join-Path $results 'pure.xml'
    Remove-Item $report -ErrorAction Ignore
    $tests = Join-Path $PSScriptRoot 'dotnet/Tests/RpgEmpire.Tests.Pure.csproj'
    $output = @(dotnet build $tests --no-incremental -m:1 -nodeReuse:false -v:minimal -nologo 2>&1 | ForEach-Object { "$_" })
    $built = $LASTEXITCODE -eq 0
    Add-Warnings $output
    $output | Select-String 'error \w+:', 'réservés' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique | Write-Host
    Write-Step 'Compilation' $built ('Domain, Tiled, import, {0:0} s' -f $timer.Elapsed.TotalSeconds)
    if ($built) {
        $timer.Restart()
        dotnet test $tests --no-build -nologo -v:quiet --logger:"console;verbosity=quiet" -- "NUnit.TestOutputXml=$results" "NUnit.OutputXmlFolderMode=AsSpecified" "NUnit.TestOutputXmlFileName=pure" | Out-Null
        $exitCode = $LASTEXITCODE
        $summary = Read-TestReport $report
        Write-Step 'Tests purs' ($summary.Succeeded -and $exitCode -eq 0) ('{0}, {1:0} s' -f $summary.Detail, $timer.Elapsed.TotalSeconds)
    }
    Complete-Verification
}

if (-not $Editor) {
    $version = (Select-String -Path (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)').Matches[0].Groups[1].Value
    $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (-not (Test-Path $Editor)) {
    Write-Host "ECHEC : éditeur introuvable, $Editor. Préciser -Editor."
    exit 1
}

# L'éditeur garde ce fichier ouvert en exclusivité tant que le projet y est chargé.
$lock = Join-Path $project 'Temp/UnityLockfile'
if (Test-Path $lock) {
    try { [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose() }
    catch [IO.IOException] {
        Write-Host 'ECHEC : le projet est ouvert dans Unity, le fermer puis relancer.'
        exit 1
    }
}

# Une seule session d'éditeur enchaîne les étapes. On juge d'après les fichiers qu'elle produit, effacés d'abord.
$playerReport = Join-Path $results 'player.ok'
$reports = @{}
foreach ($mode in 'EditMode', 'PlayMode') { $reports[$mode] = Join-Path $results "$mode.xml" }
Remove-Item (@($playerReport) + $reports.Values) -ErrorAction Ignore
# Écrites par UiCaptureTests. Une capture restée d'un passage précédent serait jugée à la place de la nouvelle.
$captures = Join-Path $results 'interface'
Remove-Item $captures -Recurse -Force -ErrorAction Ignore

$timer = [Diagnostics.Stopwatch]::StartNew()
$run = Invoke-Unity @('-executeMethod', 'RpgEmpire.Editor.Verification.VerifyCommands.Run') (@($playerReport) + $reports.Values)
$errors = @($run.Log | Select-String ': error \w+:' | ForEach-Object { $_.Line.Trim() } | Select-Object -Unique)
$errors | ForEach-Object { Write-Host "  $_" }
$compiled = $errors.Count -eq 0 -and (Test-Path $playerReport)
Write-Step 'Compilation' $compiled 'éditeur et exécutable'
if ($compiled) {
    foreach ($mode in 'EditMode', 'PlayMode') {
        $summary = Read-TestReport $reports[$mode]
        Write-Step $mode $summary.Succeeded $summary.Detail
    }
}
$exceptions = @(Find-StrayException $run.Log)
$exceptions | Select-Object -Unique -First 20 | ForEach-Object { Write-Host "  $_" }
Write-Step 'Journal' ($exceptions.Count -eq 0) "$($exceptions.Count) exception(s) hors des tests"
if (-not ($run.Log -match '^\[Test\] DEBUT ')) {
    Write-Missing 'Tests sans fin' 'journal sans ligne « [Test] DEBUT » : ils ne seraient pas fermés'
}
Write-Step 'Session Unity' $run.Succeeded ('{0}, {1:0} s' -f $run.Note, $timer.Elapsed.TotalSeconds)

# Après Unity : references.py lit les paquets, que la première ouverture installe.
Invoke-PythonCheck ([ordered]@{
        'Références' = 'references.py', '--editeur', $Editor
        'Fichiers meta' = 'meta.py', '--verifier', '--editeur', $Editor
        'Contenu' = 'contenu/controler.py'
        'Données' = 'data/test_donnees.py'
        'Sols et murs' = 'tiles/sols_murs/verifier.py'
        'Toits' = 'tiles/toits_decors/verifier.py'
        'Ombres ambiantes' = 'tiles/toits_decors/verifier_ombres.py'
        'Ombres peintes' = 'captures/test_ombres_peintes.py'
        'Relief' = 'relief_releve/controler.py'
        'Interface' = 'interface.py'
        'Sprites' = 'sprites/animations.py', 'verifier'
        'Sons' = 'audio/convertir_clips.py', '--verifier'
        'Vidéo d''intro' = 'intro/convertir_intro.py', '--verifier'
        'Lampes' = 'lights/check_lights.py'
        'Écrans Java' = 'reference/preuve_interface.py', $captures
    })

Complete-Verification
