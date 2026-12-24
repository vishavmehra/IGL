# Downloads the Vosk small English model into game/models/ and verifies it.
# Usage: .\tools\fetch_model.ps1 [-Destination <folder>]
# Resumes a dropped download; does nothing if the model is already there.
param([string]$Destination = (Join-Path $PSScriptRoot "..\game\models"))
$ErrorActionPreference = "Stop"

$name = "vosk-model-small-en-us-0.15"
$url = "https://alphacephei.com/vosk/models/$name.zip"
# Pinned from our own first download (2026-12), NOT from a vendor-published hash:
# alphacephei.com/vosk/models lists no checksum.
$sha256 = "30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498"
$size = 41205931

New-Item -ItemType Directory -Force $Destination | Out-Null
$Destination = (Resolve-Path $Destination).Path
# Stops Godot from importing the model files.
$ignore = Join-Path $Destination ".gdignore"
if (-not (Test-Path $ignore)) { New-Item -ItemType File $ignore | Out-Null }

$model = Join-Path $Destination $name
if (Test-Path $model) { Write-Host "Model already present: $model"; exit 0 }

$part = Join-Path $Destination "$name.zip.part"
function Test-Model { (Test-Path $part) -and ((Get-FileHash $part -Algorithm SHA256).Hash -eq $sha256) }

$ok = Test-Model
for ($try = 1; -not $ok -and $try -le 20; $try++) {
    # A full-size file with the wrong hash cannot be resumed: start over.
    if ((Test-Path $part) -and (Get-Item $part).Length -ge $size) { Remove-Item $part -Force }
    Write-Host "Downloading (attempt $try of 20)..."
    curl.exe --location --fail --continue-at - --connect-timeout 30 --speed-limit 1000 --speed-time 60 --output $part $url
    $ok = Test-Model
    if (-not $ok -and $try -lt 20) { Start-Sleep -Seconds 3 }
}
if (-not $ok) { throw "Download failed or SHA-256 mismatch. Run again to resume." }

# Extract beside the target, then rename, so a half-extracted model never looks complete.
$staging = Join-Path $Destination "$name.extracting"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($part, $staging)
Move-Item (Join-Path $staging $name) $model
Remove-Item $staging, $part -Recurse -Force
Write-Host "Model ready: $model"
