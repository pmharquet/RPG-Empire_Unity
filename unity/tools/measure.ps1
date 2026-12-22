#Requires -Version 7
<#
.SYNOPSIS
Joue toutes les mesures de performance d'affilée, dans une seule session Unity, et résume leurs rapports.

.DESCRIPTION
Code de sortie 0 si chaque mesure tient le budget, 1 si un budget est dépassé ou si une mesure manque, 2 si un temps
dépasse le budget pendant que d'autres programmes chargeaient la machine : non concluant. Voir docs/performances.md.
Ouvre l'éditeur avec sa fenêtre, car le temps GPU n'est pas garanti sans elle, mais sur un bureau invisible : il ne prend
ni l'écran, ni le clavier, ni la souris.

.PARAMETER Editor
Chemin de Unity.exe. Par défaut, la version de ProjectVersion.txt installée par Unity Hub.

.PARAMETER TimeoutMinutes
Durée maximale de la session. Un premier import a déjà pris 22 min.
#>
[CmdletBinding()]
param(
    [string]$Editor,
    [int]$TimeoutMinutes = 120
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"
. "$PSScriptRoot/hidden-desktop.ps1"
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$project = Split-Path $PSScriptRoot -Parent
$results = Join-Path $project 'TestResults/performance'

# Programmes qui prennent plus de 1 % du processeur, du plus au moins gourmand.
function Get-BusyProgram([int]$Seconds) {
    $before = @{}
    foreach ($process in Get-Process) { $before[$process.Id] = $process.TotalProcessorTime }
    Start-Sleep -Seconds $Seconds
    Get-Process | Where-Object { $_.Id -ne $PID -and $null -ne $_.TotalProcessorTime -and $null -ne $before[$_.Id] } |
        ForEach-Object {
            $used = ($_.TotalProcessorTime - $before[$_.Id]).TotalSeconds
            [pscustomobject]@{ Name = $_.ProcessName; Percent = 100 * $used / $Seconds / [Environment]::ProcessorCount }
        } | Where-Object Percent -gt 1 | Sort-Object Percent -Descending
}

function Show-Report([string]$Path) {
    $report = Get-Content $Path -Raw | ConvertFrom-Json
    $verdict = $report.passed ? 'OK   ' : $report.isInconclusive ? 'DOUTE' : 'ECHEC'
    $cells = foreach ($metric in 'cpuMs', 'gpuMs') {
        $value = $report.metrics.$metric
        $value ? ('{0} {1:0.00} / {2:0.00}' -f $metric, $value.median, $value.percentile99) : "$metric absent"
    }
    $allocated = $report.metrics.allocatedBytes
    $cells += $allocated ? ('alloc {0:0} o' -f $allocated.percentile99) : 'alloc absent'
    $memory = $report.metrics.usedMemoryBytes
    $cells += $memory ? ('mémoire {0:0} Mo' -f ($memory.maximum / 1MB)) : 'mémoire absente'
    $kept = @($report.blocks | Where-Object isKept)
    $cells += '{0} bloc(s) sur {1} perturbé(s), autres programmes au plus {2:0} % CPU, {3} GPU' -f
        @($kept | Where-Object isDisturbed).Count, $kept.Count,
        (100 * ($kept | Measure-Object otherCpu -Maximum).Maximum),
        ($null -in $kept.otherGpu ? 'non lu' : ('{0:0} %' -f (100 * ($kept | Measure-Object otherGpu -Maximum).Maximum)))
    Write-Host ('{0} {1,-24} {2}' -f $verdict, (Split-Path $Path -LeafBase), ($cells -join ' | '))
}

# Une ébauche construite avant les sauvegardes lirait celles du joueur, et ne dit rien du jeu.
function Test-SaveArgument([string]$Executable) {
    $managed = [IO.Path]::ChangeExtension($Executable, $null).TrimEnd('.') + '_Data/Managed'
    $literal = [Text.Encoding]::Latin1.GetString([Text.Encoding]::Unicode.GetBytes('-rpgSaveDir'))
    foreach ($library in Get-ChildItem $managed -Filter 'RpgEmpire*.dll' -ErrorAction Ignore) {
        if ([Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($library.FullName)).Contains($literal)) { return $true }
    }
    $false
}

# build.ps1 a noté la taille : ce script ne construit rien.
function Show-BuildSize([string]$Path) {
    $executable = Join-Path (Split-Path $Path -Parent) 'RPG Empire.exe'
    if ((Test-Path $executable) -and -not (Test-SaveArgument $executable)) {
        Write-Host "Exécutable refusé : il ne connaît pas -rpgSaveDir, sa taille n'est pas celle du jeu. Le refaire avec build.ps1."
    }
    elseif (Test-Path $Path) {
        Write-Host ('Exécutable construit le {0:dd/MM/yyyy à HH:mm} : {1}' -f
            (Get-Item $Path).LastWriteTime, (Get-Content $Path -TotalCount 1))
    }
    else { Write-Host 'Exécutable : aucun, sa taille se mesure avec build.ps1.' }
}

# Juge sur les tests, pas sur les rapports : une mesure qui s'arrête avant la fin n'en écrit pas.
function Get-Verdict([xml]$Run) {
    $cases = @($Run.SelectNodes('//test-case'))
    $failed = @($cases | Where-Object result -ne 'Passed')
    foreach ($case in $failed) {
        $message = "$($case.SelectSingleNode('failure/message').InnerText)".Trim()
        Write-Host "  - $($case.name) : $($case.result)`n    $($message -replace '\r?\n', "`n    ")"
    }
    if ($cases.Count -eq 0) { return 1 }
    if ($failed.Count -eq 0) { return 0 }
    $busy = @($failed | Where-Object { "$($_.SelectSingleNode('failure/message').InnerText)" -match 'machine occupée' })
    $busy.Count -eq $failed.Count ? 2 : 1
}

if (-not $Editor) {
    $version = (Select-String -Path (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)').Matches[0].Groups[1].Value
    $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (-not (Test-Path $Editor)) {
    Write-Host "ECHEC : éditeur introuvable, $Editor. Préciser -Editor."
    exit 1
}
$running = @(Get-Process Unity -ErrorAction Ignore)
if ($running.Count -gt 0) {
    Write-Host "ECHEC : Unity est déjà ouvert (processus $($running.Id -join ', ')), la mesure serait faussée."
    exit 1
}

$busy = @(Get-BusyProgram 5)
if ($busy.Count -gt 0) {
    Write-Host "Programmes actifs avant la mesure : $(($busy | ForEach-Object { '{0} {1:0} %' -f $_.Name, $_.Percent }) -join ', ')"
}

# Les rapports d'un passage précédent passeraient pour ceux-ci.
New-Item -ItemType Directory -Force $results | Out-Null
Remove-Item (Join-Path $results '*.json'), (Join-Path $results 'performance.xml') -ErrorAction Ignore
$saves = Join-Path $results 'saves'
Remove-Item $saves -Recurse -Force -ErrorAction Ignore
$log = Join-Path $results 'unity.log'
Remove-Item $log -ErrorAction Ignore
$tests = Join-Path $results 'performance.xml'

$previous = $env:RPG_PERF_REPORT
$env:RPG_PERF_REPORT = Join-Path $results 'performance.json'
$process = $null
try {
    Disable-ImportWorker $project
    $process = Start-HiddenDesktopProcess $Editor @(
        '-projectPath', "`"$project`"", '-logFile', "`"$log`"", '-rpgSaveDir', "`"$saves`"",
        '-runTests', '-testPlatform', 'PlayMode', '-testCategory', 'Performance', '-testResults', "`"$tests`"")
    # Une mesure a droit à 20 min : son propre délai doit tomber avant celui-ci.
    $session = Wait-UnitySession $process $log @($tests) $project -TimeoutMinutes $TimeoutMinutes -TestMinutes 22
}
finally {
    # Rien ne doit rester ouvert, invisible, que l'éditeur ait fini ou non.
    if ($process -and (Stop-HiddenDesktopProcess $process)) {
        Write-Host 'Éditeur arrêté de force : vérifier ProjectSettings avec git status.'
    }
    $env:RPG_PERF_REPORT = $previous
}

Get-ChildItem $results -Filter *.json | Sort-Object Name | ForEach-Object { Show-Report $_.FullName }
Show-BuildSize (Join-Path $project 'Builds/Windows/build-result.txt')
if (-not (Test-Path $tests)) {
    Write-Host "ECHEC : aucun résultat de test, $($session.Note), voir $log"
    exit 1
}
$verdict = Get-Verdict ([xml](Get-Content $tests -Raw))
Write-Host @{ 0 = 'Budget tenu partout.'; 1 = "ECHEC, rapports dans $results"; 2 = 'Non concluant : un temps dépasse le budget, mais la machine était occupée.' }[$verdict]
exit $verdict
