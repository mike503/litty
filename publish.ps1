# Publish litty for Windows x64:
#   1) standalone single-file exe  -> publish\litty\litty.exe
#   2) Inno Setup installer         -> publish\installer\litty-<ver>-win-x64-setup.exe
$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot

function Get-LittyVersion {
    $csproj = Join-Path $Root "Litty.App\Litty.App.csproj"
    $m = Select-String -Path $csproj -Pattern '<Version>([^<]+)</Version>' | Select-Object -First 1
    if (-not $m) { throw "Could not read Version from Litty.App.csproj" }
    return $m.Matches[0].Groups[1].Value
}

function Find-Iscc {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
        "${env:LocalAppData}\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 7\ISCC.exe",
        "${env:LocalAppData}\Programs\Inno Setup 7\ISCC.exe"
    )
    foreach ($p in $candidates) {
        if ($p -and (Test-Path -LiteralPath $p)) { return $p }
    }
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$Version = Get-LittyVersion
Write-Host "Publishing litty $Version (single-file self-contained)..."

dotnet publish (Join-Path $Root "Litty.App\Litty.App.csproj") `
    -p:PublishProfile=win-x64 `
    -c Release `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:CopyDebugSymbolFilesFromPackages=false `
    -p:SatelliteResourceLanguages=en

$publishDir = Join-Path $Root "publish\litty"
Get-ChildItem $publishDir -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in '.pdb', '.xml' } |
    Remove-Item -Force

$appExe = Join-Path $publishDir "litty.exe"
if (-not (Test-Path -LiteralPath $appExe)) {
    throw "Missing published exe: $appExe"
}

$standaloneMb = [math]::Round((Get-Item $appExe).Length / 1MB, 1)
$extras = @(Get-ChildItem $publishDir -File | Where-Object { $_.Name -ne 'litty.exe' })
Write-Host "Standalone: $appExe ($standaloneMb MB)"
if ($extras.Count -gt 0) {
    Write-Host "Warning: unexpected sidecars still present:"
    $extras | ForEach-Object { Write-Host "  $($_.Name)" }
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host "Inno Setup (ISCC.exe) not found - skipping installer."
    Write-Host "Install with: winget install JRSoftware.InnoSetup"
    Write-Host "Then re-run publish.ps1 to produce litty-$Version-win-x64-setup.exe"
    exit 0
}

$installerOut = Join-Path $Root "publish\installer"
New-Item -ItemType Directory -Force -Path $installerOut | Out-Null
Get-ChildItem $installerOut -Filter "litty-*-win-x64-setup.exe" -ErrorAction SilentlyContinue |
    Remove-Item -Force

$iss = Join-Path $Root "installer\litty.iss"
Write-Host "Building installer with $iscc ..."
& $iscc `
    "/DMyAppVersion=$Version" `
    "/DLittySourceDir=$publishDir" `
    "/DLittyOutputDir=$installerOut" `
    $iss
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed with exit code $LASTEXITCODE"
}

$setup = Join-Path $installerOut "litty-$Version-win-x64-setup.exe"
if (-not (Test-Path -LiteralPath $setup)) {
    throw "Installer output missing: $setup"
}

$setupMb = [math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host "Installer:  $setup ($setupMb MB)"
Write-Host "Done. Ship both the standalone exe and the setup exe."
