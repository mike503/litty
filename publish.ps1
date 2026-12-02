# Self-contained win-x64 single-file publish.
# Output: publish\litty\litty.exe (copy that one file).
$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot

Write-Host "Publishing litty (single-file self-contained)..."
dotnet publish "$Root\Litty.App\Litty.App.csproj" `
    -p:PublishProfile=win-x64 `
    -c Release `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:CopyDebugSymbolFilesFromPackages=false `
    -p:SatelliteResourceLanguages=en

# Belt-and-suspenders: native package PDBs sometimes still appear beside the exe.
Get-ChildItem "$Root\publish\litty" -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in '.pdb', '.xml' } |
    Remove-Item -Force

$appExe = "$Root\publish\litty\litty.exe"
if (Test-Path $appExe) {
    $mb = [math]::Round((Get-Item $appExe).Length / 1MB, 1)
    $extras = @(Get-ChildItem "$Root\publish\litty" -File | Where-Object { $_.Name -ne 'litty.exe' })
    Write-Host "App:  $appExe ($mb MB)"
    if ($extras.Count -gt 0) {
        Write-Host "Warning: unexpected sidecars still present:"
        $extras | ForEach-Object { Write-Host "  $($_.Name)" }
    } else {
        Write-Host "Distribute litty.exe alone - no unzip needed."
    }
}
