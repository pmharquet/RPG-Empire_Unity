#Requires -Version 7
<#
.SYNOPSIS
Prouve que unity-session.ps1 ferme un éditeur dont un test boucle, et le nomme, et que hidden-desktop.ps1 ne laisse
rien tourner sur le bureau invisible.

.DESCRIPTION
Sans option, un faux éditeur écrit les lignes de Tests/PlayMode/TestLog.cs : quelques secondes, sans Unity.
Code de sortie 0 si chaque cas donne le résultat attendu, 1 sinon.

.PARAMETER Unity
Lance le vrai éditeur sur EndlessTest, qui boucle exprès. Le projet doit y être fermé.

.PARAMETER Editor
Chemin de Unity.exe. Par défaut, la version de ProjectVersion.txt installée par Unity Hub.
#>
param(
    [switch]$Unity,
    [string]$Editor
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/unity-session.ps1"
. "$PSScriptRoot/hidden-desktop.ps1"
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$project = Split-Path $PSScriptRoot -Parent
$results = Join-Path $project 'TestResults'
New-Item -ItemType Directory -Force $results | Out-Null
$log = Join-Path $results 'boucle.log'
$looping = 'RpgEmpire.Tests.PlayMode.EndlessTest.NeverEnds'
$script:failed = $false

function Test-Session([string]$Case, [string]$File, [string[]]$Arguments, [double]$TestMinutes, [string]$Expected) {
    Remove-Item $log -ErrorAction Ignore
    $process = Start-Process $File $Arguments -PassThru -WindowStyle Hidden
    $session = Wait-UnitySession $process $log @() $project -TestMinutes $TestMinutes
    $ok = $process.HasExited -and $session.Note -like $Expected
    Write-Host "$($ok ? 'OK   ' : 'ECHEC') $Case : $($session.Note)"
    if (-not $ok) { $script:failed = $true }
}

function Test-FakeSession([string]$Case, [string]$Script, [string]$Expected) {
    $body = "function Add-Line(`$l) { [IO.File]::AppendAllText('$($log.Replace("'", "''"))', `"`$l``n`") }; $Script"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($body))
    Test-Session $Case (Get-Process -Id $PID).Path @('-NoProfile', '-EncodedCommand', $encoded) 0.1 $Expected
}

function Write-Case([string]$Case, [bool]$Ok, [string]$Detail) {
    Write-Host "$($Ok ? 'OK   ' : 'ECHEC') $Case : $Detail"
    if (-not $Ok) { $script:failed = $true }
}

# Un faux client de licence (une copie de ping) et un autre enfant, sous un cmd sans fenêtre.
$license = Join-Path $results 'faux-licence/Unity.Licensing.Client.exe'
New-Item -ItemType Directory -Force (Split-Path $license) | Out-Null
Copy-Item "$env:SystemRoot/System32/PING.EXE" $license -Force
$command = @('/d', '/s', '/c', "`"`"$license`" -n 60 127.0.0.1 | ping -n 60 127.0.0.1 >NUL`"")

# Tout ce que les cas du bureau lancent, arrêté à la fin même si l'un d'eux échoue.
$launched = [Collections.Generic.List[Diagnostics.Process]]::new()

function Stop-Launched {
    foreach ($process in $launched) {
        $null = Stop-HiddenDesktopProcess $process
        if (-not $process.HasExited) { $process.Kill() }
    }
    # Par son chemin, jamais par son nom : un vrai client de licence peut tourner.
    Get-Process Unity.Licensing.Client -ErrorAction Ignore | Where-Object Path -eq ([IO.Path]::GetFullPath($license)) |
        ForEach-Object { $_.Kill() }
}

# Attend les deux programmes sous ce processus, pour les suivre même après la mort de leurs parents.
function Get-Descendant([int]$Id) {
    foreach ($i in 1..100) {
        $all = @(Get-CimInstance Win32_Process)
        $ids = @($Id)
        for ($j = 0; $j -lt $ids.Count; $j++) { $ids += @($all | Where-Object ParentProcessId -eq $ids[$j] | ForEach-Object ProcessId) }
        $found = @($all | Where-Object { $_.ProcessId -in $ids -and $_.Name -in 'PING.EXE', 'Unity.Licensing.Client.exe' })
        if ($found.Count -eq 2) {
            $tree = @{
                All = @($ids | ForEach-Object { Get-Process -Id $_ -ErrorAction Ignore } | Where-Object Name -ne 'conhost')
                License = Get-Process -Id ($found | Where-Object Name -ne 'PING.EXE').ProcessId
            }
            $launched.AddRange([Diagnostics.Process[]]$tree.All)
            return $tree
        }
        Start-Sleep -Milliseconds 100
    }
    throw "Descendants du processus $Id introuvables"
}

# Vrai si tout s'arrête seul en 10 s. Ce qui reste est arrêté ici.
function Test-Stopped([Diagnostics.Process[]]$Processes) {
    $left = @($Processes | Where-Object { -not $_.WaitForExit(10000) })
    $left | ForEach-Object { $_.Kill() }
    $left.Count -eq 0
}

# PowerShell tué net : tout s'arrête, client de licence compris, faute de pouvoir trier.
function Test-KilledShell([string]$Case) {
    $ids = Join-Path $results 'bureau.pid'
    Remove-Item $ids -ErrorAction Ignore
    $quoted = ($command | ForEach-Object { "'$($_.Replace("'", "''"))'" }) -join ', '
    $body = ". '$("$PSScriptRoot/hidden-desktop.ps1".Replace("'", "''"))'; " +
        "`$p = Start-HiddenDesktopProcess `$env:ComSpec @($quoted); " +
        "Set-Content '$($ids.Replace("'", "''"))' `$p.Id; Start-Sleep 60"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($body))
    $shell = Start-Process (Get-Process -Id $PID).Path @('-NoProfile', '-EncodedCommand', $encoded) -PassThru -WindowStyle Hidden
    try {
        foreach ($i in 1..300) { if ((Test-Path $ids) -and (Get-Content $ids)) { break }; Start-Sleep -Milliseconds 100 }
        $tree = Get-Descendant ([int](Get-Content $ids))
    }
    finally { $shell.Kill(); $shell.WaitForExit() }
    Write-Case $Case (Test-Stopped $tree.All) "$($tree.All.Count) processus arrêtés"
}

# Fin normale ou erreur gérée : tout s'arrête sauf le client de licence, qui sert aussi aux autres Unity ouverts.
function Test-Release([string]$Case, [switch]$Exited) {
    $process = Start-HiddenDesktopProcess $env:ComSpec $command
    $launched.Add($process)
    $tree = Get-Descendant $process.Id
    # Le programme a fini de lui-même et laisse ses enfants.
    if ($Exited) { $process.Kill(); $process.WaitForExit() }
    try { $stopped = Stop-HiddenDesktopProcess $process }
    catch { $stopped = "$_" }
    $others = Test-Stopped @($tree.All | Where-Object Id -ne $tree.License.Id)
    $spared = -not $tree.License.WaitForExit(2000)
    if ($spared) { $tree.License.Kill() }
    Write-Case $Case ($others -and $spared -and $stopped -eq (-not $Exited)) `
        "autres arrêtés : $others, client de licence épargné : $spared, encore ouvert à l'appel : $stopped"
}

# Un script qui se termine en laissant le client de licence ne doit pas faire attendre celui qui lit sa sortie.
function Test-ReleasedOutput([string]$Case) {
    $ids = Join-Path $results 'bureau.pid'
    Remove-Item $ids -ErrorAction Ignore
    $quoted = ($command | ForEach-Object { "'$($_.Replace("'", "''"))'" }) -join ', '
    # Le faux client est attendu avant l'arrêt : sans lui, le cas ne prouverait rien.
    $body = ". '$("$PSScriptRoot/hidden-desktop.ps1".Replace("'", "''"))'; " +
        "`$p = Start-HiddenDesktopProcess `$env:ComSpec @($quoted); " +
        "while (-not (`$c = Get-Process Unity.Licensing.Client -ErrorAction Ignore | " +
        "Where-Object Path -eq '$([IO.Path]::GetFullPath($license).Replace("'", "''"))')) { Start-Sleep -Milliseconds 100 }; " +
        "`$null = Stop-HiddenDesktopProcess `$p; Set-Content '$($ids.Replace("'", "''"))' `$c.Id; 'fini'"
    $info = [Diagnostics.ProcessStartInfo]::new((Get-Process -Id $PID).Path)
    '-NoProfile', '-EncodedCommand', [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($body)) |
        ForEach-Object { $info.ArgumentList.Add($_) }
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $info.RedirectStandardError = $true
    $shell = [Diagnostics.Process]::Start($info)
    $launched.Add($shell)
    $output = $shell.StandardOutput.ReadToEndAsync()
    $errors = $shell.StandardError.ReadToEndAsync()
    $closed = [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($output, $errors), 30000)
    $client = (Test-Path $ids) ? (Get-Process -Id ([int](Get-Content $ids)) -ErrorAction Ignore) : $null
    $alive = $client -and -not $client.HasExited
    if ($client) { $launched.Add($client) }
    Write-Case $Case ($closed -and $alive) "sortie fermée : $closed, client de licence encore ouvert : $([bool]$alive)"
}

# Ctrl+C laisse PowerShell ouvert : chaque script qui lance sur le bureau invisible arrête aussi dans un finally.
function Test-Finally([string]$Case, [string]$Script) {
    $ast = [Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot/$Script", [ref]$null, [ref]$null)
    $guards = @($ast.FindAll({ param($node) $node -is [Management.Automation.Language.TryStatementAst] -and
                $node.Finally -and $node.Finally.Extent.Text -match 'Stop-HiddenDesktopProcess' }, $true))
    Write-Case $Case ($guards.Count -gt 0) "$($guards.Count) finally qui arrête(nt) le processus"
}

if ($Unity) {
    if (-not $Editor) {
        $version = (Select-String (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)').Matches[0].Groups[1].Value
        $Editor = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
    }
    Disable-ImportWorker $project
    Test-Session 'test qui boucle dans Unity' $Editor @('-batchmode', '-projectPath', "`"$project`"", '-logFile', "`"$log`"",
        '-runTests', '-testPlatform', 'PlayMode', '-testCategory', 'Boucle') 1 "fermé, test sans fin*: $looping"
}
else {
    Test-FakeSession 'test qui boucle' "Add-Line '[Test] DEBUT $looping'; while (`$true) { }" "fermé, test sans fin*: $looping"
    Test-FakeSession 'tests qui finissent' @"
foreach (`$i in 1..4) { Add-Line "[Test] DEBUT A.B(`$i)"; Start-Sleep 3; Add-Line "[Test] FIN A.B(`$i) Passed" }
"@ 'code 0'
    try {
        Test-KilledShell 'PowerShell tué'
        Test-Release 'arrêt demandé'
        Test-Release 'fin normale' -Exited
        Test-ReleasedOutput 'sortie du script'
    }
    finally { Stop-Launched }
    Test-Finally 'mesure interrompue' 'measure.ps1'
    Test-Finally 'test de fumée interrompu' 'build.ps1'
}

exit ($script:failed ? 1 : 0)
