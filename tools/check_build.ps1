# Checks a finished Windows build and prints a PASS/FAIL list. Exit code 1 when anything fails.
# Usage: .\tools\check_build.ps1 [-Path <build folder>] [-AllowNoModel] [-Run]
# -Run also starts the game for -Seconds. An exported build goes FULLSCREEN and may write to the
# leaderboard of this user account, so use it only when the screen is free.
param(
    [string]$Path = (Join-Path $PSScriptRoot "..\export\windows"),
    [switch]$AllowNoModel,
    [switch]$Run,
    [int]$Seconds = 20
)
$ErrorActionPreference = "Stop"
if (-not (Test-Path $Path)) { throw "No build at $Path. Run tools\export.ps1 first." }
$build = (Resolve-Path $Path).Path
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$failed = 0

function Write-Check([string]$name, $problems) {
    $problems = @($problems | Where-Object { $_ })
    if ($problems.Count -eq 0) { Write-Host "PASS  $name"; return }
    $script:failed++
    Write-Host "FAIL  $name"
    $problems | Select-Object -First 8 | ForEach-Object { Write-Host "        $_" }
}
function Get-Missing([string[]]$relative) {
    foreach ($file in $relative) {
        $full = Join-Path $build $file
        if (-not (Test-Path $full) -or (Get-Item $full).Length -eq 0) { "missing or empty: $file" }
    }
}
# Byte for byte, so a plain string search works on binaries.
function Read-Bytes([string]$file) { [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($file)) }
function Get-Relative([string]$full) { $full.Substring($build.Length + 1) }

$data = "data_IGL.Game_windows_x86_64"
Write-Check "program files" (Get-Missing "IGL.exe", "IGL.pck", "$data\IGL.Game.dll", "$data\IGL.Core.dll",
    "$data\Vosk.dll", "$data\coreclr.dll", "START-BOOTH.cmd")
# .NET loads libvosk.dll from the data folder, and Windows looks for its three runtime DLLs beside it.
Write-Check "speech native libraries" (Get-Missing "$data\libvosk.dll", "$data\libgcc_s_seh-1.dll",
    "$data\libstdc++-6.dll", "$data\libwinpthread-1.dll")

$model = "models\vosk-model-small-en-us-0.15"
if ($AllowNoModel -and -not (Test-Path (Join-Path $build $model))) {
    Write-Host "SKIP  speech model (none in this build: keyboard mode only)"
}
else {
    Write-Check "speech model" (Get-Missing "$model\am\final.mdl", "$model\conf\mfcc.conf", "$model\conf\model.conf",
        "$model\graph\Gr.fst", "$model\graph\HCLr.fst", "$model\graph\phones\word_boundary.int",
        "$model\ivector\final.ie", "$model\ivector\final.mat", "$model\ivector\final.dubm")
}

$files = @(Get-ChildItem $build -Recurse -File)
$pckPath = Join-Path $build "IGL.pck"
$dllPath = Join-Path $build "$data\IGL.Game.dll"
$pck = if (Test-Path $pckPath) { Read-Bytes $pckPath } else { "" }
$dll = if (Test-Path $dllPath) { Read-Bytes $dllPath } else { "" }

# The imported sample, not just the file name: a sound whose import failed is silent in the build.
Write-Check "music and sound effects packed" $(foreach ($sound in "s01_reveal_ping", "s02_call_correct", "s03_call_wrong",
    "s04_squad_whoosh", "s05_round_win", "s06_round_lose", "s07_ambient_pad", "s08_count_tick", "s09_start_confirm",
    "s10_hit_tick", "s11_tension_layer", "s12_last_call", "s13_round_intro", "s14_first_place") {
        if (-not $pck.Contains("imported/$sound.wav-")) { "$sound.wav is not in IGL.pck" }
    })
Write-Check "voice manifest packed" $(if (-not $pck.Contains('"VL_CALL_OK_NOVA"')) { "voice_manifest.json is not in IGL.pck" })

$debug = @()
foreach ($folder in "scenes/dev/", "scripts/Dev/") {
    if ($pck.Contains($folder)) { $debug += "$folder is in IGL.pck" }
}
# The namespace catches every type under scripts/Dev; the names catch the ones that live elsewhere.
foreach ($name in "IGL.Game.Dev`0", "DevSpeechBox", "DevOptions", "ArenaPreview", "ScreensPreview", "FxPreview",
    "AutoPlayer", "FakeSpeechSource", "SoakLog") {
    if ($dll.Contains($name)) { $debug += "$($name.TrimEnd([char]0)) is in IGL.Game.dll" }
}
Write-Check "no debug types or dev scenes" $debug

Write-Check "no notes or debug symbols" ($files | Where-Object { $_.Extension -in ".md", ".pdb" } |
    ForEach-Object { Get-Relative $_.FullName })

# Game audio is inside the .pck, so any loose sound file is a recording or a stray.
$audio = @($files | Where-Object { $_.Extension -in ".wav", ".mp3", ".ogg", ".flac", ".pcm", ".raw" } |
    ForEach-Object { Get-Relative $_.FullName })
if ($pck -match "\.rec\.wav|res://recordings/|speech-eval/data") { $audio += "a recording path is in IGL.pck" }
Write-Check "no recordings" $audio

# Our own files must name no folder of any machine; the engine and runtime files only not of this one.
$ours = @($files | Where-Object { $_.Name -like "IGL.*" -and $_.Extension -in ".dll", ".pck", ".json" })
$mine = @($root, $env:USERPROFILE | ForEach-Object { $_; $_.Replace('\', '/') })
$private = foreach ($file in ($files | Where-Object { $_.Extension -in ".dll", ".pck", ".exe", ".json" })) {
    $bytes = [IO.File]::ReadAllBytes($file.FullName)
    # .NET strings are UTF-16 and may start on an odd byte.
    $texts = [Text.Encoding]::GetEncoding(28591).GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes),
        [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
    $isOurs = $ours.FullName -contains $file.FullName
    foreach ($text in $texts) {
        $hit = $mine | Where-Object { $text.IndexOf($_, [StringComparison]::OrdinalIgnoreCase) -ge 0 } |
            Select-Object -First 1
        if (-not $hit -and $isOurs -and
            $text -match "[A-Za-z]:[\\/]Users[\\/]|/home/\w+/|/Users/\w+/|(?i)(?<![a-z])$([regex]::Escape($env:USERNAME))(?![a-z])") {
            $hit = $Matches[0]
        }
        if ($hit) { "$(Get-Relative $file.FullName): contains '$hit'"; break }
    }
}
Write-Check "no personal paths or user names" $private

if ($Run) {
    $log = Join-Path ([IO.Path]::GetTempPath()) "igl-check-$PID.log"
    $game = Start-Process (Join-Path $build "IGL.exe") -ArgumentList "--audio-driver Dummy --log-file `"$log`"" -PassThru
    $connections = @()
    try {
        for ($i = 0; $i -lt $Seconds -and -not $game.HasExited; $i++) {
            Start-Sleep -Seconds 1
            # Sampled once a second: a connection that opens and closes in between is not seen.
            $connections += @(Get-NetTCPConnection -OwningProcess $game.Id -ErrorAction SilentlyContinue |
                ForEach-Object { "TCP $($_.RemoteAddress):$($_.RemotePort) $($_.State)" })
            $connections += @(Get-NetUDPEndpoint -OwningProcess $game.Id -ErrorAction SilentlyContinue |
                ForEach-Object { "UDP $($_.LocalAddress):$($_.LocalPort)" })
        }
        Write-Check "stayed running for $Seconds s" $(if ($game.HasExited) { "exited with code $($game.ExitCode)" })
    }
    finally {
        # Only the process started here.
        if (-not $game.HasExited) { Stop-Process -Id $game.Id -Force -Confirm:$false }
    }
    $errors = if (Test-Path $log) {
        Select-String -Path $log -CaseSensitive -Pattern "^\s*(SCRIPT |USER )?ERROR:|Unhandled exception|Exception:" |
            ForEach-Object { $_.Line }
    }
    else { "no log was written at $log" }
    Write-Check "no errors in the log" $errors
    Write-Check "no network connection" ($connections | Sort-Object -Unique)
}
else {
    Write-Host "SKIP  start-up, log and network (not run: pass -Run)"
}

if ($failed -gt 0) { Write-Host "$failed check(s) FAILED"; exit 1 }
Write-Host "All checks passed"

exit 0
