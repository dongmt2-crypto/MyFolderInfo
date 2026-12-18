<#
.SYNOPSIS
    Builds a self-contained Windows x64 portable ZIP and an Inno Setup installer
    for My Folder Info.

.DESCRIPTION
    Steps:
      1. Reads the version from MyFolderInfo.csproj (or uses -Version).
      2. Publishes a self-contained win-x64 build (no .NET runtime required on
         the target machine).
      3. Runs the published app's headless --selftest unless -SkipTests is set.
      4. Creates a portable ZIP in artifacts\dist.
      5. Compiles installer\MyFolderInfo.iss with Inno Setup into artifacts\dist.
      6. Writes SHA256SUMS.txt for the produced packages.

.PARAMETER IsccPath
    Full path to ISCC.exe. If omitted the script searches PATH and the usual
    Inno Setup 6/7 install locations.

.PARAMETER SkipInstaller
    Only publish and build the portable ZIP (no Inno Setup needed).

.PARAMETER SkipPortable
    Do not build the portable ZIP.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -SkipTests -IsccPath "C:\Program Files\Inno Setup 7\ISCC.exe"
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    [string]$Version,

    [string]$IsccPath,

    # Base URL where the setup .exe will be hosted; used to write update.json.
    # Defaults to the GitHub Releases download path for this repository.
    [string]$UpdateBaseUrl,

    [string]$UpdateNotes = "",

    [switch]$SkipTests,
    [switch]$SkipInstaller,
    [switch]$SkipPortable
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$projectFile = Join-Path $repoRoot 'MyFolderInfo.csproj'
$issFile = Join-Path $scriptDir 'MyFolderInfo.iss'

if (-not (Test-Path -LiteralPath $projectFile)) {
    throw "Project file not found: $projectFile"
}

if (-not (Test-Path -LiteralPath $issFile) -and -not $SkipInstaller) {
    throw "Inno Setup script not found: $issFile"
}

# --- Version ---------------------------------------------------------------
if (-not $Version) {
    $csprojText = Get-Content -LiteralPath $projectFile -Raw
    $match = [regex]::Match($csprojText, '<Version>\s*([^<\s]+)\s*</Version>')
    if (-not $match.Success) {
        throw "Could not find <Version> in $projectFile. Pass -Version explicitly."
    }
    $Version = $match.Groups[1].Value
}

$versionMatch = [regex]::Match($Version, '^(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?')
if (-not $versionMatch.Success) {
    throw "Version '$Version' is not numeric (expected something like 2.0.0)."
}

$versionParts = @(
    $versionMatch.Groups[1].Value,
    $versionMatch.Groups[2].Value,
    $versionMatch.Groups[3].Value,
    $(if ($versionMatch.Groups[4].Success) { $versionMatch.Groups[4].Value } else { '0' })
)
$versionQuad = $versionParts -join '.'

Write-Host "My Folder Info build" -ForegroundColor Cyan
Write-Host "  Configuration : $Configuration"
Write-Host "  Runtime       : win-x64 (self-contained)"
Write-Host "  Version       : $Version ($versionQuad)"
Write-Host "  Repo root     : $repoRoot"

# --- Paths -----------------------------------------------------------------
$artifactsDir = Join-Path $repoRoot 'artifacts'
$publishDir = Join-Path $artifactsDir 'publish\win-x64'
$distDir = Join-Path $artifactsDir 'dist'

if (Test-Path -LiteralPath $publishDir) {
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

# --- Publish ---------------------------------------------------------------
Write-Host "`n[1/5] Publishing..." -ForegroundColor Cyan
$publishArgs = @(
    'publish', $projectFile,
    '-c', $Configuration,
    '-r', 'win-x64',
    '--self-contained', 'true',
    ('-p:Version=' + $Version),
    ('-p:InformationalVersion=' + $Version),
    '-p:DebugType=None',
    '-p:DebugSymbols=false',
    '-o', $publishDir,
    '--nologo'
)

& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$requiredFiles = @(
    'MyFolderInfo.exe',
    'MyFolderInfo.dll',
    'Config.xml',
    'Options.xml',
    'Events.xml',
    'icon.ico',
    'Languages\English.xml',
    'Languages\Vietnamese.xml'
)
$missing = @()
foreach ($relative in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishDir $relative))) {
        $missing += $relative
    }
}
if ($missing.Count -gt 0) {
    throw "Publish output is incomplete; missing: $($missing -join ', ')"
}

$imageCount = @(Get-ChildItem -LiteralPath (Join-Path $publishDir 'Images') -File -ErrorAction SilentlyContinue).Count
if ($imageCount -eq 0) {
    throw "Publish output has no Images folder content."
}

# --- Self-test -------------------------------------------------------------
if ($SkipTests) {
    Write-Host "`n[2/5] Self-test skipped (-SkipTests)." -ForegroundColor Yellow
} else {
    Write-Host "`n[2/5] Running self-test..." -ForegroundColor Cyan
    $exePath = Join-Path $publishDir 'MyFolderInfo.exe'
    $process = Start-Process -FilePath $exePath -ArgumentList '--selftest' -Wait -PassThru
    $reportPath = Join-Path $env:LOCALAPPDATA 'MyFolderInfo\selftest.txt'
    if (Test-Path -LiteralPath $reportPath) {
        $lastLine = (Get-Content -LiteralPath $reportPath -Tail 5 | Where-Object { $_.Trim() }) | Select-Object -Last 1
        if ($lastLine) { Write-Host "  $lastLine" }
    }
    if ($process.ExitCode -ne 0) {
        throw "Self-test failed with exit code $($process.ExitCode). See $reportPath"
    }
}

# --- Portable ZIP ----------------------------------------------------------
$zipName = "MyFolderInfo-$Version-win-x64-portable.zip"
$zipPath = Join-Path $distDir $zipName
if ($SkipPortable) {
    Write-Host "`n[3/5] Portable ZIP skipped (-SkipPortable)." -ForegroundColor Yellow
} else {
    Write-Host "`n[3/5] Creating portable ZIP: $zipName" -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $publishDir,
        $zipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)
}

# --- Installer -------------------------------------------------------------
function Find-Iscc {
    param([string]$ExplicitPath)

    if ($ExplicitPath) {
        if (-not (Test-Path -LiteralPath $ExplicitPath)) {
            throw "ISCC.exe not found at -IsccPath '$ExplicitPath'."
        }
        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }

    $command = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) {
        return $command.Source
    }

    $candidates = @()
    foreach ($root in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, (Join-Path $env:LOCALAPPDATA 'Programs'))) {
        if (-not $root) { continue }
        foreach ($edition in @('Inno Setup 7', 'Inno Setup 6')) {
            $candidates += (Join-Path $root "$edition\ISCC.exe")
        }
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }

    return $null
}

$setupPath = $null
if ($SkipInstaller) {
    Write-Host "`n[4/5] Installer skipped (-SkipInstaller)." -ForegroundColor Yellow
} else {
    Write-Host "`n[4/5] Compiling installer..." -ForegroundColor Cyan
    $iscc = Find-Iscc -ExplicitPath $IsccPath
    if (-not $iscc) {
        throw @"
ISCC.exe (Inno Setup) was not found.
Install Inno Setup 6.5+ (7.x recommended):
  winget install JRSoftware.InnoSetup
or download it from https://jrsoftware.org/isdl.php
Then re-run this script, or pass -IsccPath "C:\Path\To\ISCC.exe", or use -SkipInstaller.
"@
    }
    Write-Host "  Using ISCC: $iscc"

    $isccArgs = @(
        ('/DMyAppVersion=' + $Version),
        ('/DMyVersionQuad=' + $versionQuad),
        ('/DMySourceDir=' + $publishDir),
        ('/DMyOutputDir=' + $distDir),
        $issFile
    )

    & $iscc @isccArgs
    if ($LASTEXITCODE -ne 0) {
        throw "ISCC failed with exit code $LASTEXITCODE"
    }

    $setupName = "MyFolderInfo-Setup-$Version-x64.exe"
    $setupPath = Join-Path $distDir $setupName
    if (-not (Test-Path -LiteralPath $setupPath)) {
        throw "Installer was not produced at $setupPath"
    }
}

# --- Update manifest + checksums -------------------------------------------
Write-Host "`n[5/5] Writing update.json and SHA256SUMS.txt..." -ForegroundColor Cyan
$packages = @()
if (-not $SkipInstaller -and $setupPath) { $packages += $setupPath }
if (-not $SkipPortable -and (Test-Path -LiteralPath $zipPath)) { $packages += $zipPath }

$hashes = @{}
foreach ($file in $packages) {
    $hashes[$file] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
}

$updateJsonPath = $null
if (-not $SkipInstaller -and $setupPath) {
    if (-not $UpdateBaseUrl) {
        $UpdateBaseUrl = "https://github.com/dongmt2-crypto/MyFolderInfo/releases/download/v$Version"
    }
    $setupName = Split-Path -Leaf $setupPath
    $downloadUrl = $UpdateBaseUrl.TrimEnd('/') + '/' + $setupName
    $manifest = [ordered]@{
        version  = $Version
        url      = $downloadUrl
        sha256   = $hashes[$setupPath]
        size     = (Get-Item -LiteralPath $setupPath).Length
        notes    = $UpdateNotes
    }
    if (-not $SkipPortable -and (Test-Path -LiteralPath $zipPath)) {
        $zipName = Split-Path -Leaf $zipPath
        $manifest['portableUrl'] = $UpdateBaseUrl.TrimEnd('/') + '/' + $zipName
        $manifest['portableSha256'] = $hashes[$zipPath]
        $manifest['portableSize'] = (Get-Item -LiteralPath $zipPath).Length
    }
    $updateJsonPath = Join-Path $distDir 'update.json'
    $json = $manifest | ConvertTo-Json
    [System.IO.File]::WriteAllText($updateJsonPath, $json, (New-Object System.Text.UTF8Encoding($false)))
    $hashes[$updateJsonPath] = (Get-FileHash -LiteralPath $updateJsonPath -Algorithm SHA256).Hash.ToLowerInvariant()
}

$checksumLines = foreach ($file in @($packages + @($updateJsonPath))) {
    if ($file) {
        "$($hashes[$file])  $(Split-Path -Leaf $file)"
    }
}
$checksumPath = Join-Path $distDir 'SHA256SUMS.txt'
Set-Content -LiteralPath $checksumPath -Value $checksumLines -Encoding ASCII

Write-Host "`nBuild complete. Artifacts in $distDir" -ForegroundColor Green
foreach ($file in @($packages + @($updateJsonPath))) {
    if ($file) {
        $sizeMb = [math]::Round((Get-Item -LiteralPath $file).Length / 1MB, 2)
        Write-Host ("  {0}  ({1} MB)" -f (Split-Path -Leaf $file), $sizeMb)
    }
}
Write-Host "  SHA256SUMS.txt"
