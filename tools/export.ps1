# Builds a release of IGL into the gitignored export/ folder.
# Usage: .\tools\export.ps1 [-Platform windows|macos] [-Godot <path to the .NET console exe>]
# Godot is taken from -Godot, then $env:GODOT, then PATH, then a winget install.
param(
    [ValidateSet("windows", "macos")][string]$Platform = "windows",
    [string]$Godot = $env:GODOT
)
$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $root "game"
$outDir = Join-Path $root "export\$Platform"
$preset = @{ windows = "Windows Desktop"; macos = "macOS" }[$Platform]
$out = Join-Path $outDir @{ windows = "IGL.exe"; macos = "IGL.zip" }[$Platform]

if (-not $Godot) {
    $found = Get-Command godot-mono, godot -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $Godot = $found.Source }
}
if (-not $Godot) {
    $winget = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*\*\Godot_v*_mono_win64_console.exe"
    $Godot = Get-ChildItem $winget -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $Godot -or -not (Test-Path $Godot)) { throw "Godot .NET not found. Pass -Godot or set `$env:GODOT." }

# Godot can exit 0 after a failed build or export, so its output is checked too.
function Invoke-Godot([string]$step, [string]$arguments) {
    $stdout = [IO.Path]::GetTempFileName()
    $stderr = [IO.Path]::GetTempFileName()
    try {
        $p = Start-Process $Godot -ArgumentList "--headless --audio-driver Dummy --path `"$project`" $arguments" `
            -NoNewWindow -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        $null = $p.Handle   # without this PowerShell 5.1 loses ExitCode
        $p.WaitForExit()
        $lines = @(Get-Content $stdout) + @(Get-Content $stderr)
    }
    finally {
        Remove-Item $stdout, $stderr -ErrorAction SilentlyContinue
    }
    $lines | ForEach-Object { Write-Host $_ }
    $bad = @($lines | Where-Object {
        $_ -cmatch "^\s*(SCRIPT |USER )?ERROR:|error (CS|MSB|NETSDK|NU)\d+|Project export for preset .* failed|Cannot export project"
    })
    if ($p.ExitCode -ne 0 -or $bad.Count -gt 0) {
        throw "$step FAILED (exit $($p.ExitCode), $($bad.Count) error lines):`n$($bad -join "`n")"
    }
}

# Only this script writes here; an old build must never pass for a new one.
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Force $outDir | Out-Null
# Stops the Godot editor from importing build output.
New-Item -ItemType File -Force (Join-Path $root "export\.gdignore") | Out-Null

Invoke-Godot "Import" "--import"
Invoke-Godot "Export" "--export-release `"$preset`" `"$out`""

if ($Platform -eq "windows") {
    $data = Join-Path $outDir "data_IGL.Game_windows_x86_64"
    $expected = $out, (Join-Path $outDir "IGL.pck"), (Join-Path $data "IGL.Game.dll"),
        (Join-Path $data "IGL.Core.dll"), (Join-Path $data "coreclr.dll")
}
else {
    $expected = @($out)
}
$missing = @($expected | Where-Object { -not (Test-Path $_) -or (Get-Item $_).Length -eq 0 })
if ($missing.Count -gt 0) { throw "Export FAILED, missing or empty: $($missing -join ', ')" }

if ($Platform -eq "windows") {
    $pck = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes((Join-Path $outDir "IGL.pck")))
    if (-not $pck.Contains('"VL_CALL_OK_NOVA"')) { throw "Export FAILED: voice_manifest.json is not in IGL.pck." }
    if ($pck.Contains("scenes/dev/") -or $pck.Contains("scripts/Dev/")) { throw "Export FAILED: dev files are in IGL.pck." }
    $dll = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes((Join-Path $data "IGL.Game.dll")))
    foreach ($name in "DevSpeechBox", "ArenaPreview", "ScreensPreview", "AutoPlayer", "FakeSpeechSource", "SoakLog") {
        if ($dll.Contains($name)) { throw "Export FAILED: debug-only type $name is in IGL.Game.dll." }
    }

    # Vosk needs a real folder, so the model sits beside the program, not inside the .pck.
    $model = Join-Path $project "models\vosk-model-small-en-us-0.15"
    if (Test-Path $model) {
        New-Item -ItemType Directory -Force (Join-Path $outDir "models") | Out-Null
        Copy-Item $model (Join-Path $outDir "models") -Recurse -Force
    }
    else {
        Write-Warning "No speech model in game\models (tools\fetch_model.ps1); this build has none."
    }
}

$bytes = (Get-ChildItem $outDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("OK: {0:N1} MB in {1}" -f ($bytes / 1MB), $outDir)
Write-Host "Run: $out"
