# Run regression tests, emit TRX + HTML report. Non-zero exit if any test fails.
param(
    [string]$Configuration = "Release",
    [string]$ResultsDir = "",
    [string]$Version = "",
    [string]$ReportName = ""
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
if (-not $ResultsDir) { $ResultsDir = Join-Path $Root "TestResults" }
if (-not $Version) {
    $csproj = Join-Path $Root "Litty.App\Litty.App.csproj"
    $m = Select-String -Path $csproj -Pattern '<Version>([^<]+)</Version>' | Select-Object -First 1
    $Version = if ($m) { $m.Matches[0].Groups[1].Value } else { "0.0.0" }
}
if (-not $ReportName) { $ReportName = "litty-$Version-test-report.html" }

New-Item -ItemType Directory -Force -Path $ResultsDir | Out-Null
Get-ChildItem $ResultsDir -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "Running litty regression tests ($Configuration)..."
$trxName = "litty.trx"
dotnet test (Join-Path $Root "litty.sln") `
    -c $Configuration `
    --nologo `
    --logger "trx;LogFileName=$trxName" `
    --results-directory $ResultsDir

$testExit = $LASTEXITCODE
$trx = Get-ChildItem $ResultsDir -Filter *.trx -Recurse | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $trx) { throw "No TRX results written under $ResultsDir" }

$reportPath = Join-Path $ResultsDir $ReportName
& (Join-Path $PSScriptRoot "Generate-TestReport.ps1") `
    -TrxPath $trx.FullName `
    -CatalogPath (Join-Path $PSScriptRoot "test-catalog.json") `
    -OutputPath $reportPath `
    -Product "litty" `
    -Version $Version

Write-Host "HTML report: $reportPath"
if ($testExit -ne 0) { exit $testExit }
if ((Select-String -Path $reportPath -Pattern '"bad":\s*[1-9]' -Quiet)) { exit 1 }
exit 0
