# Builds a release of IGL into the gitignored export/ folder.
# Usage: .\tools\export.ps1 [-Platform windows|macos] [-Godot <path to the .NET console exe>]
# The speech model is taken from game\models (tools\fetch_model.ps1). A Windows build is checked by
# check_build.ps1. A macOS build needs python, and must be signed again on a Mac (see the end).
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
if (-not $Godot -and $env:LOCALAPPDATA) {
    $winget = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*\*\Godot_v*_mono_win64_console.exe"
    $Godot = Get-ChildItem $winget -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $Godot -or -not (Test-Path $Godot)) { throw "Godot .NET not found. Pass -Godot or set `$env:GODOT." }

# A compiler server started by the export outlives it and holds Godot's console wrapper open, so this
# script would hang for as long as the server lives. Build without any.
$env:UseSharedCompilation = "false"
$env:MSBUILDDISABLENODEREUSE = "1"
$env:DOTNET_CLI_USE_MSBUILD_SERVER = "0"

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

$modelName = "vosk-model-small-en-us-0.15"
$model = Join-Path $project "models\$modelName"
$hasModel = Test-Path $model
if ($hasModel) {
    # Without this Godot imports the model and packs a second copy into the .pck.
    $ignore = Join-Path $project "models\.gdignore"
    if (-not (Test-Path $ignore)) { New-Item -ItemType File $ignore | Out-Null }
}
else {
    Write-Warning "No speech model in game\models (tools\fetch_model.ps1); this build has none."
}

# The first import of a fresh checkout has crashed (access violation); the second one finishes it.
try { Invoke-Godot "Import" "--import" }
catch {
    Write-Warning "Import failed, trying once more: $_"
    Invoke-Godot "Import" "--import"
}
Invoke-Godot "Export" "--export-release `"$preset`" `"$out`""

if (-not (Test-Path $out) -or (Get-Item $out).Length -eq 0) { throw "Export FAILED, missing or empty: $out" }

if ($Platform -eq "windows") {
    # Vosk needs a real folder, so the model sits beside the program, not inside the .pck.
    if ($hasModel) {
        New-Item -ItemType Directory -Force (Join-Path $outDir "models") | Out-Null
        Copy-Item $model (Join-Path $outDir "models") -Recurse -Force
    }
    & (Join-Path $PSScriptRoot "check_build.ps1") -Path $outDir -AllowNoModel:(-not $hasModel)
    if ($LASTEXITCODE -ne 0) { throw "Export FAILED: check_build.ps1 reported problems (above)." }
}
else {
    $nuget = $env:NUGET_PACKAGES
    if (-not $nuget) { $nuget = Join-Path ([Environment]::GetFolderPath("UserProfile")) ".nuget/packages" }
    $dylib = Join-Path $nuget "vosk/0.3.38/build/lib/osx-universal/libvosk.dylib"
    if (-not (Test-Path $dylib)) { throw "Export FAILED: $dylib is missing (restore the Vosk package)." }
    $python = Get-Command python3, python -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $python) { throw "Export FAILED: python is needed to finish the macOS zip." }

    # The Vosk package copies the libraries of the BUILDING machine, so a zip made on Windows holds
    # Windows DLLs and no dylib. Python, because .NET Framework loses the Unix permissions of a zip.
    # The model goes to Resources (where Apple wants data) with a link beside the executable, which is
    # where the game looks: IGL.app/Contents/MacOS/models.
    # VERIFY IN GODOT: on a Mac, that the re-signed app loads libvosk.dylib and finds the model.
    $finish = @'
import os, sys, zipfile
source, dylib, model = sys.argv[1:4]
windows = {"libvosk.dll", "libgcc_s_seh-1.dll", "libstdc++-6.dll", "libwinpthread-1.dll"}

def entry(name, mode):
    info = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
    info.create_system = 3
    info.external_attr = mode << 16
    info.compress_type = zipfile.ZIP_DEFLATED
    return info

with zipfile.ZipFile(source) as old, zipfile.ZipFile(source + ".new", "w", zipfile.ZIP_DEFLATED) as new:
    names = set(old.namelist())
    app = next(n for n in names if n.endswith("/Contents/Info.plist")).split("/")[0]
    folders = sorted({n.rsplit("/", 1)[0] for n in names if "/data_" in n and n.endswith("/IGL.Game.dll")})
    if not folders:
        sys.exit("no .NET data folder in the macOS zip")
    for info in old.infolist():
        if info.filename.rsplit("/", 1)[-1] not in windows:
            new.writestr(info, old.read(info))
    for folder in folders:
        if folder + "/libvosk.dylib" not in names:
            with open(dylib, "rb") as f:
                new.writestr(entry(folder + "/libvosk.dylib", 0o100755), f.read())
    if model != "-":
        for root, _, files in os.walk(model):
            for file in files:
                full = os.path.join(root, file)
                relative = os.path.relpath(full, model).replace(os.sep, "/")
                target = app + "/Contents/Resources/models/" + os.path.basename(model) + "/" + relative
                with open(full, "rb") as f:
                    new.writestr(entry(target, 0o100644), f.read())
        new.writestr(entry(app + "/Contents/MacOS/models", 0o120755), "../Resources/models")
os.replace(source + ".new", source)
print("macOS zip finished: libvosk.dylib in", len(folders), "data folders")
'@
    $modelArgument = if ($hasModel) { $model } else { "-" }
    $finish | & $python.Source -I - $out $dylib $modelArgument
    if ($LASTEXITCODE -ne 0) { throw "Export FAILED: could not finish the macOS zip." }
    Write-Warning ("The files added above break the app signature. On a Mac, in the unzipped folder, run:`n" +
        "  codesign --force --sign - IGL.app/Contents/Resources/data_*/libvosk.dylib`n" +
        "  codesign --force --sign - --preserve-metadata=entitlements,flags IGL.app")
}

$bytes = (Get-ChildItem $outDir -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host ("OK: {0:N1} MB in {1}" -f ($bytes / 1MB), $outDir)
Write-Host "Run: $out"
