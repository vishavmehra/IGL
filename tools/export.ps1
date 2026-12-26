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
# names its source), never retyped. What cannot be confirmed is said plainly in the file.
function Write-ThirdParty([string]$file, [string]$runtimeConfig, [string]$rid) {
    $nuget = $env:NUGET_PACKAGES
    if (-not $nuget) { $nuget = Join-Path ([Environment]::GetFolderPath("UserProfile")) ".nuget/packages" }
    $engine = [IO.Path]::GetTempFileName()
    try {
        Invoke-Godot "Licence texts" "--script `"$(Join-Path $PSScriptRoot "godot_licenses.gd")`" -- `"$engine`""
        $godotText = Get-Content $engine -Raw -Encoding UTF8
    }
    finally { Remove-Item $engine -ErrorAction SilentlyContinue }
    $mac = $rid -like "osx-*"
    $runtime = ($runtimeConfig | ConvertFrom-Json).runtimeOptions
    $version = @($runtime.includedFrameworks + $runtime.framework | Where-Object { $_ })[0].version
    $pack = Join-Path $nuget "microsoft.netcore.app.runtime.$rid\$version"
    $dotnet = foreach ($name in "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT") {
        $source = Join-Path $pack $name
        if (-not (Test-Path $source)) { throw "Export FAILED: $source is missing." }
        Get-Content $source -Raw -Encoding UTF8
    }

    $engineFiles = "IGL.exe, GodotSharp.dll"
    $vosk = @("3. Vosk 0.3.38 (Vosk.dll, libvosk.dll), (c) Alpha Cephei Inc - Apache-2.0.",
        "   The Windows build recipe of vosk-api v0.3.38 (travis/Dockerfile.win) statically links these into",
        "   libvosk.dll. Their licence texts are below.",
        "     Kaldi - Apache-2.0 - https://github.com/alphacep/kaldi",
        "     OpenFst - Apache-2.0 - https://github.com/alphacep/openfst",
        "     OpenBLAS - BSD-3-Clause - https://github.com/xianyi/OpenBLAS",
        "     CLAPACK - modified BSD - https://github.com/alphacep/clapack",
        "     libf2c - AT&T, Lucent and Bellcore permissive notice - in the CLAPACK sources",
        "     MinGW-w64 runtime - its own permissive terms - https://www.mingw-w64.org/",
        "   Vosk itself: https://github.com/alphacep/vosk-api",
        "   The recipe fetches unpinned branches and the package does not state the exact versions built in.")
    $gcc = @("5. libgcc_s_seh-1.dll and libstdc++-6.dll, GCC 8.3 runtime, unmodified - GPL-3.0 with the GCC Runtime",
        "   Library Exception 3.1. libwinpthread-1.dll, mingw-w64 winpthreads - MIT and BSD style.",
        "   Source code: https://ftp.gnu.org/gnu/gcc/gcc-8.3.0/ and https://www.mingw-w64.org/")
    if ($mac) {
        $engineFiles = "IGL.app, GodotSharp.dll"
        $vosk = @("3. Vosk 0.3.38 (Vosk.dll, libvosk.dylib), (c) Alpha Cephei Inc - Apache-2.0. Built on Kaldi and",
            "   OpenFst (Apache-2.0). Sources: https://github.com/alphacep/vosk-api, .../kaldi and .../openfst.",
            "   The package does not list what else is linked into libvosk.dylib, or the versions.")
        $gcc = @("5. (Windows only: no GCC runtime libraries are in this build.)")
    }
    $text = @("THIRD-PARTY SOFTWARE IN THIS BUILD", "",
        "1. Godot Engine ($engineFiles) - MIT, with the notices of its components",
        "2. .NET runtime $version (data folder) - MIT, with its notices") + $vosk + @(
        "4. Speech model vosk-model-small-en-us-0.15, Copyright 2020 Alpha Cephei Inc - Apache-2.0") + $gcc + @(
        "6. Teammate voice lines, generated in advance with Piper. Licences as stated on the model cards:",
        "   Vale: en_GB-alba-medium, trained on the Alba speech corpus (Cassia Valentini-Botinhao and",
        "   Junichi Yamagishi, University of Edinburgh, https://datashare.ed.ac.uk/handle/10283/3270) and",
        "   fine-tuned from a voice trained on the Hi-Fi TTS dataset, both CC BY 4.0",
        "   (https://creativecommons.org/licenses/by/4.0/). Changes: trimmed, levelled, brightened, radio effect.",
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
    # The GCC runtime and winpthreads DLLs are not in a macOS build. The other texts stay: what
    # libvosk.dylib links is not listed anywhere.
    if ($mac) {
        $texts = @($texts | Where-Object {
            $_.BaseName -notin "gcc-runtime-exception-3.1", "gpl-3.0", "mingw-w64-runtime", "winpthreads"
        })
    }
    foreach ($licence in $texts) {
        $text += "", "==================== $($licence.BaseName) ====================", ""
        $text += Get-Content $licence.FullName -Raw -Encoding UTF8
    }
    foreach ($font in $fonts) {
        $text += "", "==================== Font $($font.BaseName) ====================", ""
        $text += Get-Content (Join-Path $font.DirectoryName "$($font.BaseName)-OFL.txt") -Raw -Encoding UTF8
    }
    $text | Set-Content $file -Encoding UTF8
    if ($mac) { Write-Warning "THIRD-PARTY.txt: what libvosk.dylib links has not been checked." }
}

# One folder "IGL" inside the zip. Written entry by entry: PowerShell 5.1's own zip helpers write
# backslashes into the names.
function New-ReleaseZip {
    $zip = Get-ZipPath "windows-x64"
    $archive = [IO.Compression.ZipFile]::Open($zip, "Create")
    try {
        foreach ($item in Get-ChildItem $outDir -Recurse -File) {
            $name = "IGL/" + $item.FullName.Substring($outDir.Length + 1).Replace('\', '/')
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.FullName, $name, "Optimal")
        }
    }
    finally { $archive.Dispose() }
    Write-ZipReport $zip
}

# export\IGL-<version>-<platform>.zip; zips of older versions are removed.
function Get-ZipPath([string]$platformName) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $setting = Select-String -Path (Join-Path $project "project.godot") -Pattern '^config/version="(.+)"'
    $version = if ($setting) { $setting.Matches[0].Groups[1].Value } else { "dev" }
    Remove-Item (Join-Path $root "export\IGL-*-$platformName.zip") -ErrorAction SilentlyContinue
    return Join-Path $root "export\IGL-$version-$platformName.zip"
}

function Write-ZipReport([string]$zip) {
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
    Copy-Item (Join-Path $PSScriptRoot "HOW-TO-PLAY.txt"), (Join-Path $PSScriptRoot "START-BOOTH.cmd"),
        (Join-Path $root "LICENSE") $outDir
    $config = Get-Content (Join-Path $outDir "data_IGL.Game_windows_x86_64\IGL.Game.runtimeconfig.json") -Raw
    Write-ThirdParty (Join-Path $outDir "THIRD-PARTY.txt") $config "win-x64"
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
source, dylib, model, target_zip, how_to, licence, third_party = sys.argv[1:8]
windows = {"libvosk.dll", "libgcc_s_seh-1.dll", "libstdc++-6.dll", "libwinpthread-1.dll"}

def entry(name, mode):
    info = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
    info.create_system = 3
    info.external_attr = mode << 16
    info.compress_type = zipfile.ZIP_DEFLATED
    return info

NOTE = """MACOS BUILD - UNTESTED. Nobody has run IGL on a Mac.
The app is not notarised and the files added after export break its signature. In Terminal, in this folder:
  codesign --force --sign - IGL.app/Contents/Resources/data_*/libvosk.dylib
  codesign --force --sign - --preserve-metadata=entitlements,flags IGL.app
Then right-click IGL.app, choose Open, and allow the microphone.
The rest of this file was written for Windows. Where it says Ctrl, IGL.exe or %APPDATA%, the Mac
equivalent has not been checked; your files should be in ~/Library/Application Support/Godot/app_userdata/IGL.

"""

with zipfile.ZipFile(source) as old, zipfile.ZipFile(target_zip, "w", zipfile.ZIP_DEFLATED) as new:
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
    # Beside IGL.app, never inside it: the bundle and its signature stay as they are.
    for path, name in ((how_to, "HOW-TO-PLAY.txt"), (licence, "LICENSE"), (third_party, "THIRD-PARTY.txt")):
        with open(path, "rb") as f:
            data = f.read()
        if name == "HOW-TO-PLAY.txt":
            data = NOTE.encode("utf-8") + data
        new.writestr(entry(name, 0o100644), data)
print("macOS zip finished: libvosk.dylib in", len(folders), "data folders")
'@
    $modelArgument = if ($hasModel) { $model } else { "-" }
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $reader = [IO.Compression.ZipFile]::OpenRead($out)
    try {
        $entry = $reader.Entries | Where-Object { $_.FullName -like "*/IGL.Game.runtimeconfig.json" } |
            Select-Object -First 1
        if (-not $entry) { throw "Export FAILED: no .NET runtimeconfig in the macOS zip." }
        $stream = [IO.StreamReader]::new($entry.Open())
        try { $config = $stream.ReadToEnd() } finally { $stream.Dispose() }
    }
    finally { $reader.Dispose() }
    $thirdParty = Join-Path $outDir "THIRD-PARTY.txt"
    Write-ThirdParty $thirdParty $config "osx-arm64"

    $zip = Get-ZipPath "macos"
    $finish | & $python.Source -I - $out $dylib $modelArgument $zip `
        (Join-Path $PSScriptRoot "HOW-TO-PLAY.txt") (Join-Path $root "LICENSE") $thirdParty
    if ($LASTEXITCODE -ne 0) { throw "Export FAILED: could not finish the macOS zip." }
    Remove-Item $out, $thirdParty
    $out = $zip
    Write-ZipReport $zip
    Write-Warning ("The files added above break the app signature. On a Mac, in the unzipped folder, run:`n" +
        "  codesign --force --sign - IGL.app/Contents/Resources/data_*/libvosk.dylib`n" +
        "  codesign --force --sign - --preserve-metadata=entitlements,flags IGL.app")
}

$bytes = (Get-ChildItem $outDir -Recurse -File | Measure-Object Length -Sum).Sum
if ($Platform -eq "windows") { Write-Host ("OK: {0:N1} MB in {1}" -f ($bytes / 1MB), $outDir) }
Write-Host "Run: $out"
