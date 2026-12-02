# Self-contained win-x64 publish — UNPACKED (no single-file runtime extract).
# Copy the whole publish\litty folder; run litty.exe from it.
$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot

Write-Host "Publishing litty (unpacked self-contained)..."
dotnet publish "$Root\Litty.App\Litty.App.csproj" `
    -p:PublishProfile=win-x64 `
    -c Release `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:CopyDebugSymbolFilesFromPackages=false `
    -p:SatelliteResourceLanguages=en

$appExe = "$Root\publish\litty\litty.exe"
if (Test-Path $appExe) {
    $mb = [math]::Round((Get-Item $appExe).Length / 1MB, 1)
    $folderMb = [math]::Round(((Get-ChildItem "$Root\publish\litty" -Recurse -File | Measure-Object Length -Sum).Sum) / 1MB, 1)
    Write-Host "App:  $appExe ($mb MB exe, ~$folderMb MB folder)"
    Write-Host "Tip: keep the whole publish\litty folder together — runtime DLLs live beside the exe."
}
