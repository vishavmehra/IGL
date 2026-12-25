# Builds a release of IGL into the gitignored export/ folder.
# Usage: .\tools\export.ps1 [-Platform windows|macos] [-Godot <path to the .NET console exe>] [-Soak]
# -Soak makes a DEBUG build with the automatic player in export\soak, for tools\soak.ps1. It is not
# a release: never zipped, and check_build.ps1 rejects it.
# The speech model is taken from game\models (tools\fetch_model.ps1). A Windows build is checked by
# check_build.ps1. A macOS build needs python, and must be signed again on a Mac (see the end).
# Godot is taken from -Godot, then $env:GODOT, then PATH, then a winget install.
param(
    [ValidateSet("windows", "macos")][string]$Platform = "windows",
    [string]$Godot = $env:GODOT,
    [switch]$Soak
)
$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $root "game"
$outDir = Join-Path $root "export\$Platform"
$preset = @{ windows = "Windows Desktop"; macos = "macOS" }[$Platform]
$out = Join-Path $outDir @{ windows = "IGL.exe"; macos = "IGL.zip" }[$Platform]
$mode = "--export-release"
if ($Soak) {
    if ($Platform -ne "windows") { throw "-Soak is for Windows only." }
    $outDir = Join-Path $root "export\soak"
    $preset = "Windows Soak"
    $out = Join-Path $outDir "IGL-soak.exe"
    $mode = "--export-debug"
}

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

# Licence texts are copied from what is really shipped or installed, or from tools\licences (each file
# names its source), never retyped. What cannot be confirmed says VERIFY and is warned about here.
function Write-ThirdParty([string]$file) {
    $nuget = $env:NUGET_PACKAGES
    if (-not $nuget) { $nuget = Join-Path ([Environment]::GetFolderPath("UserProfile")) ".nuget/packages" }
    $engine = [IO.Path]::GetTempFileName()
    try {
        Invoke-Godot "Licence texts" "--script `"$(Join-Path $PSScriptRoot "godot_licenses.gd")`" -- `"$engine`""
        $godotText = Get-Content $engine -Raw -Encoding UTF8
    }
    finally { Remove-Item $engine -ErrorAction SilentlyContinue }
    $runtime = (Get-Content (Join-Path $outDir "data_IGL.Game_windows_x86_64\IGL.Game.runtimeconfig.json") -Raw |
        ConvertFrom-Json).runtimeOptions
    $version = @($runtime.includedFrameworks + $runtime.framework | Where-Object { $_ })[0].version
    $pack = Join-Path $nuget "microsoft.netcore.app.runtime.win-x64\$version"
    $dotnet = foreach ($name in "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT") {
        $source = Join-Path $pack $name
        if (-not (Test-Path $source)) { throw "Export FAILED: $source is missing." }
        Get-Content $source -Raw -Encoding UTF8
    }

    $text = @("THIRD-PARTY SOFTWARE IN THIS BUILD", "",
        "1. Godot Engine (IGL.exe, GodotSharp.dll) - MIT, with the notices of its components",
        "2. .NET runtime $version (data folder) - MIT, with its notices",
        "3. Vosk 0.3.38 (Vosk.dll, libvosk.dll), (c) Alpha Cephei Inc - Apache-2.0. libvosk.dll also contains,",
        "   statically linked: Kaldi and OpenFst (Apache-2.0), OpenBLAS (BSD-3-Clause), CLAPACK (modified BSD),",
        "   libf2c (AT&T, Lucent and Bellcore permissive notice) and the MinGW-w64 runtime.",
        "   VERIFY: that list follows travis/Dockerfile.win of vosk-api v0.3.38, which fetches unpinned branches,",
        "   so the exact versions inside the NuGet binary cannot be proven.",
        "4. Speech model vosk-model-small-en-us-0.15, Copyright 2020 Alpha Cephei Inc - Apache-2.0",
        "5. libgcc_s_seh-1.dll and libstdc++-6.dll, GCC 8.3 runtime, unmodified - GPL-3.0 with the GCC Runtime",
        "   Library Exception 3.1. libwinpthread-1.dll, mingw-w64 winpthreads - MIT and BSD style.",
        "   Source code: https://ftp.gnu.org/gnu/gcc/gcc-8.3.0/ and https://www.mingw-w64.org/",
        "6. Teammate voice lines, generated in advance with Piper. Licences as stated on the model cards:",
        "   Vale: en_GB-alba-medium, trained on the Alba speech corpus (Cassia Valentini-Botinhao and",
        "   Junichi Yamagishi, University of Edinburgh, https://datashare.ed.ac.uk/handle/10283/3270) and",
        "   fine-tuned from a voice trained on the Hi-Fi TTS dataset, both CC BY 4.0",
        "   (https://creativecommons.org/licenses/by/4.0/). Changes: trimmed and levelled.",
        "   Nova: en_US-kristin-medium, commander: en_US-norman-medium - LibriVox, public domain.",
        "   Rook: en_US-joe-medium, Echo: en_US-mike-medium - CC0.")
    $fonts = @(Get-ChildItem (Join-Path $project "fonts") -Filter *.ttf -ErrorAction SilentlyContinue)
    $number = 7
    foreach ($font in $fonts) {
        $licence = Join-Path $font.DirectoryName "$($font.BaseName)-OFL.txt"
        if (-not (Test-Path $licence)) { throw "Export FAILED: font $($font.Name) has no $($font.BaseName)-OFL.txt." }
        $text += "$number. Font $($font.BaseName) - SIL Open Font License 1.1"
        $number++
    }
    $text += "", "==================== Godot Engine ====================", "", $godotText
    $text += "", "==================== .NET runtime ====================", "", $dotnet
    $texts = @(Get-ChildItem (Join-Path $PSScriptRoot "licences") -Filter *.txt | Sort-Object Name)
    if ($texts.Count -lt 11) { throw "Export FAILED: licence texts are missing from tools\licences." }
    foreach ($licence in $texts) {
        $text += "", "==================== $($licence.BaseName) ====================", ""
        $text += Get-Content $licence.FullName -Raw -Encoding UTF8
    }
    foreach ($font in $fonts) {
        $text += "", "==================== Font $($font.BaseName) ====================", ""
        $text += Get-Content (Join-Path $font.DirectoryName "$($font.BaseName)-OFL.txt") -Raw -Encoding UTF8
    }
    $text | Set-Content $file -Encoding UTF8
    Write-Warning "THIRD-PARTY.txt has a VERIFY note (libvosk.dll contents): check before release."
}

# One folder "IGL" inside the zip. Written entry by entry: PowerShell 5.1's own zip helpers write
# backslashes into the names.
function New-ReleaseZip {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $setting = Select-String -Path (Join-Path $project "project.godot") -Pattern '^config/version="(.+)"'
    $version = if ($setting) { $setting.Matches[0].Groups[1].Value } else { "dev" }
    $zip = Join-Path $root "export\IGL-$version-windows-x64.zip"
    Remove-Item (Join-Path $root "export\IGL-*-windows-x64.zip") -ErrorAction SilentlyContinue
    $archive = [IO.Compression.ZipFile]::Open($zip, "Create")
    try {
        foreach ($item in Get-ChildItem $outDir -Recurse -File) {
            $name = "IGL/" + $item.FullName.Substring($outDir.Length + 1).Replace('\', '/')
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.FullName, $name, "Optimal")
        }
    }
    finally { $archive.Dispose() }

    $size = (Get-Item $zip).Length / 1MB
    Write-Host ("Zip: {0} - {1:N1} MB" -f $zip, $size)
    Write-Host "SHA-256: $((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant())"
    if ($size -gt 150) {
        $reader = [IO.Compression.ZipFile]::OpenRead($zip)
        try {
            $largest = $reader.Entries | Sort-Object CompressedLength -Descending | Select-Object -First 5 |
                ForEach-Object { "  {0:N1} MB packed  {1}" -f ($_.CompressedLength / 1MB), $_.FullName }
        }
        finally { $reader.Dispose() }
        Write-Warning ("Over the 150 MB budget. Largest:`n" + ($largest -join "`n"))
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
Invoke-Godot "Export" "$mode `"$preset`" `"$out`""

if (-not (Test-Path $out) -or (Get-Item $out).Length -eq 0) { throw "Export FAILED, missing or empty: $out" }

if ($Platform -eq "windows") {
    # Vosk needs a real folder, so the model sits beside the program, not inside the .pck.
    if ($hasModel) {
        New-Item -ItemType Directory -Force (Join-Path $outDir "models") | Out-Null
        Copy-Item $model (Join-Path $outDir "models") -Recurse -Force
    }
}
if ($Soak) {
    # The soak is meaningless without the automatic player, so prove DEBUG was defined in this export.
    $dll = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes(
        (Join-Path $outDir "data_IGL.Game_windows_x86_64\IGL.Game.dll")))
    if (-not $dll.Contains("AutoPlayer")) { throw "Export FAILED: the soak build has no automatic player." }
    "Debug build for tools\soak.ps1. Never release or copy it to a booth." |
        Set-Content (Join-Path $outDir "SOAK-BUILD-NOT-FOR-RELEASE.txt")
}
elseif ($Platform -eq "windows") {
    Copy-Item (Join-Path $PSScriptRoot "HOW-TO-PLAY.txt"), (Join-Path $root "LICENSE") $outDir
    Write-ThirdParty (Join-Path $outDir "THIRD-PARTY.txt")
    & (Join-Path $PSScriptRoot "check_build.ps1") -Path $outDir -AllowNoModel:(-not $hasModel)
    if ($LASTEXITCODE -ne 0) { throw "Export FAILED: check_build.ps1 reported problems (above)." }
    New-ReleaseZip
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
