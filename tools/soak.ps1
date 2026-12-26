# Soak test of an exported build: starts the soak build with the automatic player, waits, and judges
# the run against performance.md section 7. Exit code 1 when any check fails.
# Usage: .\tools\export.ps1 -Soak ; .\tools\soak.ps1 [-Minutes 60]
# The game opens a window on this PC and must stay visible. Run it on an idle machine: other work
# shows up in the frame times. Sound goes to a dummy driver and no microphone is used.
# Note: the speech model is loaded (--mic=1), as at the booth, because it is part of the working set. The
# automatic player types the calls, and the dummy driver delivers silence, so recognition is not exercised.
param(
    [int]$Minutes = 60,
    [string]$Build = (Join-Path $PSScriptRoot "..\export\soak"),
    [string]$Out = (Join-Path $PSScriptRoot ("..\export\soak-results\" + (Get-Date -Format "yyyyMMdd-HHmmss")))
)
$ErrorActionPreference = "Stop"

$exe = Join-Path $Build "IGL-soak.exe"
if (-not (Test-Path $exe)) { throw "No soak build at $exe. Run tools\export.ps1 -Soak first." }
$build = (Resolve-Path $Build).Path
$exe = Join-Path $build "IGL-soak.exe"
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$soakLog = Join-Path $Out "soak.log"
$godotLog = Join-Path $Out "godot.log"

function Get-Tree([string]$folder) {
    @(Get-ChildItem $folder -Recurse -File -Force | ForEach-Object { "$($_.FullName.Substring($folder.Length + 1)) ($($_.Length) B)" })
}

# The game gets its own empty profile, so every file it creates can be listed, the real leaderboard is
# out of reach, and other Godot projects running on this PC cannot add files to the list.
$profileDir = Join-Path $Out "profile"
New-Item -ItemType Directory -Force $profileDir | Out-Null
$before = Get-Tree $build
$saved = @{ APPDATA = $env:APPDATA; LOCALAPPDATA = $env:LOCALAPPDATA; TEMP = $env:TEMP; TMP = $env:TMP }
$timedOut = $false
$samples = @()
try {
    foreach ($name in @($saved.Keys)) {
        $folder = Join-Path $profileDir $name
        New-Item -ItemType Directory -Force $folder | Out-Null
        Set-Item "env:$name" $folder
    }
    $arguments = "--audio-driver Dummy --log-file `"$godotLog`" -- --auto=cycle --mic=1 --minutes=$Minutes --log=`"$soakLog`""
    $started = Get-Date
    $game = Start-Process $exe -ArgumentList $arguments -WorkingDirectory $build -PassThru
    $null = $game.Handle   # without this PowerShell 5.1 loses ExitCode
    # Every 5 s: the whole PC's CPU load, the game's share of it and the game's working set. The WMI class
    # is used because Get-Counter's counter names are translated on a non-English Windows.
    $cpuBefore = [TimeSpan]::Zero
    $timeBefore = $started
    while (-not $game.WaitForExit(5000)) {
        $game.Refresh()
        $now = Get-Date
        $total = (Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'").PercentProcessorTime
        if (-not $game.HasExited) {
            $own = 100 * ($game.TotalProcessorTime - $cpuBefore).TotalSeconds /
                ($now - $timeBefore).TotalSeconds / [Environment]::ProcessorCount
            $cpuBefore = $game.TotalProcessorTime
            $timeBefore = $now
            $samples += [pscustomobject]@{ Second = [int]($now - $started).TotalSeconds; TotalCpu = [int]$total
                GameCpu = [Math]::Round($own, 1); OtherCpu = [Math]::Round([Math]::Max(0, $total - $own), 1)
                WorkingSetMB = [Math]::Round($game.WorkingSet64 / 1MB) }
        }
        if (($now - $started).TotalSeconds -gt $Minutes * 60 + 180) {
            $timedOut = $true
            Stop-Process -Id $game.Id -Force -Confirm:$false   # only the process started here
            $game.WaitForExit()
        }
    }
    $elapsed = ((Get-Date) - $started).TotalMinutes
}
finally {
    foreach ($name in @($saved.Keys)) { Set-Item "env:$name" $saved[$name] }
}

$log = @(if (Test-Path $soakLog) { Get-Content $soakLog })
$rows = @()
$wholeP99 = $null
foreach ($line in $log) {
    if ($line -match '^MINUTE (\d+) \(([\d.]+) s\): sessions \+\d+ total (\d+);.*?managed ([\d.]+) MB; static ([\d.]+) MB;.*stuck (\d+)$') {
        $rows += [pscustomobject]@{ Minute = [int]$Matches[1]; Seconds = [double]$Matches[2]; Sessions = [int]$Matches[3]
            ManagedMB = [double]$Matches[4]; StaticMB = [double]$Matches[5]; WorkingSetMB = 0.0; MedianMs = 0.0; P99Ms = 0.0
            TickP99Ms = 0.0; GC = 0; Gen2 = 0; Stuck = [int]$Matches[6] }
    }
    elseif ($line -match '^PERF (\d+): frame p99 ([\d.]+) ms \(whole run ([\d.]+)\); frame median ([\d.]+) ms.*; tick avg [\d.]+ p99 ([\d.]+) .*working set (\d+) MB; gc gen0 \+(\d+) gen1 \+\d+ gen2 \+(\d+)') {
        $row = $rows | Where-Object Minute -eq ([int]$Matches[1])
        # .NET counts an older generation's collection in gen0 too, so gen0 is the number of collections.
        if ($row) {
            $row.P99Ms = [double]$Matches[2]; $wholeP99 = [double]$Matches[3]; $row.MedianMs = [double]$Matches[4]
            $row.TickP99Ms = [double]$Matches[5]; $row.WorkingSetMB = [double]$Matches[6]
            $row.GC = [int]$Matches[7]; $row.Gen2 = [int]$Matches[8]
        }
    }
}
$samples | Export-Csv (Join-Path $Out "cpu.csv") -NoTypeInformation
# Load from everything but the game, averaged over each minute of the run.
foreach ($row in $rows) {
    $minute = @($samples | Where-Object { $_.Second -gt ($row.Minute - 1) * 60 -and $_.Second -le $row.Minute * 60 })
    $row | Add-Member OtherCpu $(if ($minute.Count) { [Math]::Round(($minute | Measure-Object OtherCpu -Average).Average) })
}
$rows | Export-Csv (Join-Path $Out ("soak-" + (Get-Date -Format "yyyyMMdd") + ".csv")) -NoTypeInformation

$summary = New-Object Collections.Generic.List[string]
$script:failed = 0
function Add-Check([string]$name, [bool]$ok, [string]$detail) {
    if (-not $ok) { $script:failed++ }
    $summary.Add(("{0}  {1}: {2}" -f $(if ($ok) { "PASS" } else { "FAIL" }), $name, $detail))
}

if ($Minutes -lt 60) {
    $summary.Add("SHORT RUN of $Minutes min - this is NOT the 60-minute soak.")
}
$summary.Add(("Build {0}; ran {1:N1} min; {2} minute rows" -f $exe, $elapsed, $rows.Count))

$done = $log | Where-Object { $_ -match '^DONE sessions=(\d+) stuck=(\d+)' } | Select-Object -Last 1
if ($done) { $null = $done -match '^DONE sessions=(\d+) stuck=(\d+)'; $sessions = [int]$Matches[1]; $stuck = [int]$Matches[2] }
Add-Check "no crash" (-not $timedOut -and $game.ExitCode -eq 0 -and [bool]$done) `
    $(if ($timedOut) { "did not finish in time and was stopped" } else { "exit code $($game.ExitCode), DONE line $(if ($done) { 'present' } else { 'MISSING' })" })

$errors = @(if (Test-Path $godotLog) {
        Select-String -Path $godotLog -CaseSensitive -Pattern "^\s*(SCRIPT |USER )?ERROR:|Unhandled exception" })
Add-Check "no errors in the game log" ((Test-Path $godotLog) -and $errors.Count -eq 0) `
    $(if ($errors.Count) { "$($errors.Count) lines, first: $($errors[0].Line)" } elseif (Test-Path $godotLog) { "none" } else { "no log written" })

$peak = ($samples | Measure-Object WorkingSetMB -Maximum).Maximum
Add-Check "working set under 875 MB" ($null -ne $peak -and $peak -lt 875) `
    $(if ($null -ne $peak) { "highest sample $peak MB" } else { "not sampled" })

# Minute 5 is the criterion's start; a shorter run can only compare from its first minute.
$from = if ($rows.Count -gt 5) { 5 } else { 1 }
if ($rows.Count -gt $from) {
    $first = $rows[$from - 1]
    $last = $rows[$rows.Count - 1]
    foreach ($kind in "WorkingSetMB", "StaticMB", "ManagedMB") {
        $growth = $last.$kind - $first.$kind
        Add-Check "memory growth, $($kind -replace 'MB$') (under 20 MB)" ($growth -lt 20) `
            ("{0:N1} MB from minute {1} ({2:N1}) to the end ({3:N1})" -f $growth, $from, $first.$kind, $last.$kind)
    }
}
else { Add-Check "memory growth" $false "not enough minute rows to measure" }

# A slow frame on a busy PC may not be the game's fault, so it is NOT MEASURABLE there; it never passes.
# "Busy" is other processes using more than 25 % of the CPU on average. GPU load is not sampled.
$other = ($samples | Measure-Object OtherCpu -Average -Maximum)
$load = if ($samples.Count) {
    "other processes' CPU average {0:N0} %, highest {1:N0} %; game average {2:N0} %" -f $other.Average, $other.Maximum,
        ($samples | Measure-Object GameCpu -Average).Average
} else { "CPU load not sampled" }
if ($null -ne $wholeP99 -and $wholeP99 -gt 16.6 -and $other.Average -gt 25) {
    $script:failed++
    $summary.Add("NOT MEASURABLE  frame p99 (16.6 ms or less): $wholeP99 ms under load; $load")
}
else {
    Add-Check "frame p99 (16.6 ms or less)" ($null -ne $wholeP99 -and $wholeP99 -le 16.6) `
        $(if ($null -ne $wholeP99) { "$wholeP99 ms over the whole run; $load" } else { "not measured" })
}

# The player counts a session when it reaches reset, and flags any phase that overstays its limit.
Add-Check "every session reached reset" ([bool]$done -and $sessions -ge 1 -and $stuck -eq 0) `
    $(if ($done) { "$sessions sessions reset, $stuck stuck phases" } else { "no DONE line" })

$created = Get-Tree $profileDir
$changed = @(Compare-Object $before (Get-Tree $build) | ForEach-Object { "build folder: $($_.InputObject) $($_.SideIndicator)" })
# board, log and settings (performance.md), plus the caches and logs the engine itself always writes.
$userDir = '^APPDATA\\Godot\\app_userdata\\IGL\\'
$allowed = "$userDir(leaderboard(_auto)?\.json|sessions\.log|settings\.cfg) "
$engine = "$userDir(logs|shader_cache|vulkan)\\"
# Graphics drivers keep their own shader caches in the profile; they are not the game's files.
$driver = '^(LocalLow|LOCALAPPDATA)\\(Intel|NVIDIA|AMD|D3DSCache)\\'
$extra = @($created | Where-Object { $_ -notmatch $allowed -and $_ -notmatch $engine -and $_ -notmatch $driver }) + $changed
Add-Check "no files besides board, log and settings" ($extra.Count -eq 0) `
    $(if ($extra.Count) { "$($extra.Count) other: $(($extra | Select-Object -First 5) -join '; ')" }
    else { "$($created.Count) files in the game's profile, engine caches: $(@($created | Where-Object { $_ -match $engine }).Count), driver caches: $(@($created | Where-Object { $_ -match $driver }).Count)" })

$summary.Add("Minute rows:")
($rows | Format-Table -AutoSize | Out-String -Width 200).Trim() -split "`r?`n" | ForEach-Object { $summary.Add("  $_") }
$summary.Add("Files the game created:")
$created | Where-Object { $_ -notmatch "$($userDir)shader_cache\\" } | ForEach-Object { $summary.Add("  $_") }
$summary.Add($(if ($script:failed) { "RESULT: FAIL ($($script:failed) check(s) did not pass)" } else { "RESULT: PASS" }))
$summary | Set-Content (Join-Path $Out "summary.txt") -Encoding UTF8
$summary | ForEach-Object { Write-Host $_ }
Write-Host "Saved in $Out"
if ($script:failed) { exit 1 }
exit 0
