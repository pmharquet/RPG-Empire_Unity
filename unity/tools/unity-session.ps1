# Lancement et attente communs à tous les scripts qui ouvrent l'éditeur. À charger avec : . "$PSScriptRoot/unity-session.ps1"

# Coupe les processus d'import, avant d'ouvrir l'éditeur. Chacun est un Unity de plus : quand la mémoire
# manque, ils ne répondent pas et l'éditeur les attend sans fin. Ne change que les réglages de ce projet sur cette
# machine, ignorés par git, jamais les préférences de l'utilisateur.
function Disable-ImportWorker([string]$Project) {
    $path = Join-Path $Project 'UserSettings/EditorUserSettings.asset'
    if (Test-Path $path) { $text = [IO.File]::ReadAllText($path) }
    else {
        New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
        $text = "%YAML 1.1`n%TAG !u! tag:unity3d.com,2011:`n--- !u!162 &1`nEditorUserSettings:`n  m_ObjectHideFlags: 0`n  serializedVersion: 4`n"
    }
    foreach ($key in 'm_DesiredImportWorkerCount', 'm_StandbyImportWorkerCount') {
        $line = "(?m)^  ${key}:[^\r\n]*"
        $text = $text -cmatch $line ? $text -creplace $line, "  ${key}: 0" : "$($text.TrimEnd())`n  ${key}: 0`n"
    }
    [IO.File]::WriteAllText($path, $text)
}

# Seule façon d'ouvrir l'éditeur : sans processus d'import, et sans fenêtre qui prendrait le clavier à l'utilisateur.
function Start-UnityEditor([string]$Editor, [string[]]$Arguments, [string]$Project) {
    Disable-ImportWorker $Project
    Start-Process $Editor $Arguments -PassThru -WindowStyle Hidden
}

# Renvoie $null si le fichier manque ou si Unity est en train de l'écrire.
function Open-SessionFile([string]$Path) {
    try { [IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite, Delete') }
    catch [IO.IOException], [UnauthorizedAccessException] { $null }
}

# La taille donnée par le dossier retarde tant que Unity garde le fichier ouvert : on la lit dans le fichier.
function Get-SessionFileState([string]$Path) {
    $stream = Open-SessionFile $Path
    if (-not $stream) { return 'indisponible' }
    try { $stream.Length } finally { $stream.Dispose() }
}

# Lit la suite du journal et tient à jour le mode Play et le test en cours, d'après les lignes « [Test] DEBUT <nom> » et
# « [Test] FIN <nom> <résultat> ». Un nom peut contenir des espaces : le résultat est le dernier mot.
function Update-RunningTest([hashtable]$State, [string]$Log) {
    $stream = Open-SessionFile $Log
    if (-not $stream) { return }
    try {
        $stream.Position = $State.Position
        $buffer = [byte[]]::new($stream.Length - $State.Position)
        $count = $stream.Read($buffer, 0, $buffer.Length)
    }
    finally { $stream.Dispose() }

    # Une ligne encore incomplète sera relue au passage suivant.
    $end = $count -gt 0 ? [Array]::LastIndexOf($buffer, [byte]10, $count - 1) + 1 : 0
    $State.Position += $end
    foreach ($line in [Text.Encoding]::UTF8.GetString($buffer, 0, $end) -split '\r?\n') {
        if ($line -cmatch '^\[Test\] DEBUT (.+)$') {
            $State.Name = $Matches[1].TrimEnd()
            $State.Clock.Restart()
        }
        elseif ($line -cmatch '^\[Test\] FIN (.+) \S+\s*$' -and $Matches[1] -ceq $State.Name) { $State.Name = $null }
        elseif ($line.StartsWith('Reloading assemblies for play mode')) { $State.Playing = $true }
        elseif ($line.StartsWith('Saving results to:')) { $State.Playing = $false }
    }
}

# L'éditeur, tous ses descendants et ce qui s'exécute depuis la Library du projet (Burst), jamais un autre projet.
function Get-UnitySessionProcess([int]$UnityId, [string]$Project) {
    $all = @(Get-CimInstance Win32_Process -ErrorAction SilentlyContinue)
    $library = $Project ? [IO.Path]::GetFullPath((Join-Path $Project 'Library')) + '\' : $null
    $found = [Collections.Generic.List[object]]::new()
    foreach ($candidate in $all) {
        $isProjectTool = $library -and $candidate.ExecutablePath -and
            $candidate.ExecutablePath.StartsWith($library, [StringComparison]::OrdinalIgnoreCase)
        if ($candidate.ProcessId -eq $UnityId -or $isProjectTool) { $found.Add($candidate) }
    }

    for ($i = 0; $i -lt $found.Count; $i++) {
        $parent = $found[$i]
        foreach ($candidate in $all) {
            # Windows réutilise les numéros : un enfant ne peut pas être plus vieux que son parent.
            if ($candidate.ParentProcessId -eq $parent.ProcessId -and $candidate.CreationDate -ge $parent.CreationDate -and
                $candidate.ProcessId -notin $found.ProcessId) { $found.Add($candidate) }
        }
    }

    # Le client de licence sert à tous les Unity ouverts.
    $found | Where-Object Name -ne 'Unity.Licensing.Client.exe'
}

# Arrête les outils d'abord : Unity échoue alors de lui-même et rétablit les réglages du projet. Renvoie une précision
# s'il a fallu l'arrêter lui aussi.
function Stop-UnitySession([Diagnostics.Process]$Process, [string]$Project) {
    Get-UnitySessionProcess $Process.Id $Project | Where-Object ProcessId -ne $Process.Id |
        ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    if (-not $Process.WaitForExit(60000)) {
        $Process.Kill()
        $Process.WaitForExit()
        ', éditeur arrêté de force : vérifier ProjectSettings avec git status'
    }
}

<#
.SYNOPSIS
Attend la fin d'un éditeur lancé par Start-UnityEditor, et l'arrête s'il se bloque.

.DESCRIPTION
Unity peut se figer en quittant, tout son travail fait. Quand les résultats attendus sont écrits et que le journal
n'avance plus depuis QuietSeconds, on ferme ce processus, et lui seul : l'appelant juge alors sur les fichiers.
Sans tous les résultats, un blocage ou un dépassement de délai reste un échec.

Un test qui boucle occupe le processeur et ne rend jamais la main : ni StallMinutes ni [Timeout] ne l'arrêtent. Si le
journal annonce ses tests, on ferme aussi l'éditeur, et lui seul, quand l'un d'eux dépasse TestMinutes.

En mode Play, un éditeur peut attendre sans fin en gardant une petite activité. On l'arrête quand son journal est muet
depuis SilentMinutes sans test en cours. Le processeur ne compte pas ici : sur une machine saturée, un éditeur qui
calcule à plein n'en obtient guère plus qu'un éditeur qui attend.

Renvoie Succeeded (terminé seul avec le code 0, ou fermé après ses résultats), ClosedAfterResults et Note.

.PARAMETER Results
Fichiers écrits en dernier par la session. Un fichier plus ancien que le processus ne compte pas.
Sans cette liste, l'éditeur n'est jamais fermé comme ayant fini.

.PARAMETER Project
Dossier du projet Unity. Permet de suivre aussi les outils de sa Library dont le parent a disparu.

.PARAMETER StallMinutes
Durée sans activité au-delà de laquelle l'éditeur est jugé figé. Est une activité : une nouvelle ligne au journal, plus
de 5 % d'un cœur ou plus de 1 Mo/s lus et écrits. Un éditeur figé reste loin sous ces seuils, alors qu'un premier import
peut décompresser des paquets pendant plusieurs minutes sans rien écrire dans le journal.

.PARAMETER TestMinutes
Durée maximale d'un test. Sans effet si le journal n'a pas de lignes « [Test] DEBUT ». À garder au-dessus du plus long
[Timeout] des tests lancés, qui doit pouvoir jouer en premier.

.PARAMETER SilentMinutes
Durée maximale d'un journal muet en mode Play hors d'un test annoncé. À augmenter pour un long test muet si le journal
n'annonce pas ses tests.
#>
function Wait-UnitySession {
    param(
        [Parameter(Mandatory)][Diagnostics.Process]$Process,
        [Parameter(Mandatory)][string]$Log,
        [string[]]$Results = @(),
        [string]$Project,
        [double]$TimeoutMinutes = 30,
        [double]$StallMinutes = 10,
        [double]$QuietSeconds = 60,
        [double]$TestMinutes = 12,
        [double]$SilentMinutes = 10
    )

    $null = $Process.Handle # sans quoi ExitCode reste vide
    # Sinon, un éditeur figé après ses résultats serait jugé figé avant d'être jugé fini.
    $QuietSeconds = [Math]::Min($QuietSeconds, $StallMinutes * 60)
    $start = $Process.StartTime
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $quiet = [Diagnostics.Stopwatch]::StartNew()
    $idle = [Diagnostics.Stopwatch]::StartNew()
    $sample = [Diagnostics.Stopwatch]::StartNew()
    $samplePeriod = [Math]::Min(15, $StallMinutes * 60 / 4)
    $test = @{ Name = $null; Playing = $false; Position = 0L; Clock = [Diagnostics.Stopwatch]::StartNew() }
    $lastFiles = ''
    $last = @{}

    while (-not $Process.WaitForExit(2000)) {
        $files = (@($Log) + $Results | ForEach-Object { Get-SessionFileState $_ }) -join '/'
        if ($files -ne $lastFiles) {
            $quiet.Restart()
            $idle.Restart()
        }
        $lastFiles = $files

        $missing = @($Results | Where-Object {
                (Get-SessionFileState $_) -eq 'indisponible' -or (Get-Item $_).LastWriteTime -lt $start
            })
        if ($Results.Count -gt 0 -and $missing.Count -eq 0 -and $quiet.Elapsed.TotalSeconds -ge $QuietSeconds) {
            $Process.Kill()
            $Process.WaitForExit()
            return [pscustomobject]@{
                Succeeded = $true
                ClosedAfterResults = $true
                Note = "fermé après blocage, résultats écrits et journal arrêté depuis $QuietSeconds s"
            }
        }

        Update-RunningTest $test $Log
        if ($test.Name -and $test.Clock.Elapsed.TotalMinutes -ge $TestMinutes) {
            $Process.Kill()
            $Process.WaitForExit()
            return [pscustomobject]@{
                Succeeded = $false
                ClosedAfterResults = $false
                Note = "fermé, test sans fin depuis $TestMinutes min : $($test.Name)"
            }
        }

        if ($sample.Elapsed.TotalSeconds -ge $samplePeriod) {
            $now = @{}
            $cpu = $bytes = 0
            foreach ($member in Get-UnitySessionProcess $Process.Id $Project) {
                $usage = @{
                    Cpu = ($member.KernelModeTime + $member.UserModeTime) / 1e7
                    Bytes = $member.ReadTransferCount + $member.WriteTransferCount
                }
                $before = $last[$member.ProcessId] ?? @{ Cpu = 0; Bytes = 0 }
                $cpu += [Math]::Max(0, $usage.Cpu - $before.Cpu)
                $bytes += [Math]::Max(0, $usage.Bytes - $before.Bytes)
                $now[$member.ProcessId] = $usage
            }
            $seconds = $sample.Elapsed.TotalSeconds
            if ($cpu -gt 0.05 * $seconds -or $bytes -gt 1MB * $seconds) { $idle.Restart() }
            $last = $now
            $sample.Restart()
        }

        $problem = if ($clock.Elapsed.TotalMinutes -ge $TimeoutMinutes) { "délai de $TimeoutMinutes min dépassé" }
        elseif ($idle.Elapsed.TotalMinutes -ge $StallMinutes) { "éditeur figé depuis $StallMinutes min" }
        elseif ($test.Playing -and -not $test.Name -and $quiet.Elapsed.TotalMinutes -ge $SilentMinutes) {
            "éditeur figé en mode Play, journal muet depuis $SilentMinutes min et aucun test en cours"
        }
        if ($problem) {
            if ($missing.Count -gt 0) { $problem += ", sans $(($missing | Split-Path -Leaf) -join ', ')" }
            $problem += Stop-UnitySession $Process $Project
            return [pscustomobject]@{ Succeeded = $false; ClosedAfterResults = $false; Note = $problem }
        }
    }

    [pscustomobject]@{
        Succeeded = $Process.ExitCode -eq 0
        ClosedAfterResults = $false
        Note = "code $($Process.ExitCode)"
    }
}
