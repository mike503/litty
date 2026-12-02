# Builds a self-contained two-pane HTML test report from a TRX file + test-catalog.json.
param(
    [Parameter(Mandatory = $true)][string]$TrxPath,
    [Parameter(Mandatory = $true)][string]$CatalogPath,
    [Parameter(Mandatory = $true)][string]$OutputPath,
    [string]$Product = "litty",
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"

function Get-MethodCore([string]$testName) {
    # Drop theory argument lists so dots inside paths do not confuse parsing.
    $core = $testName
    $idx = $core.IndexOf('(')
    if ($idx -ge 0) { $core = $core.Substring(0, $idx) }
    return $core.Trim()
}

function Get-PlainTitle([string]$testName) {
    $leaf = (Get-MethodCore $testName) -split '\.' | Select-Object -Last 1
    return ($leaf -replace '_', ' ').Trim()
}

function Get-ClassName([string]$testName) {
    $parts = (Get-MethodCore $testName) -split '\.'
    if ($parts.Length -lt 2) { return "Tests" }
    return $parts[-2]
}

function Get-CatalogKey([string]$testName) {
    return (Get-MethodCore $testName)
}

if (-not (Test-Path -LiteralPath $TrxPath)) { throw "TRX not found: $TrxPath" }
if (-not (Test-Path -LiteralPath $CatalogPath)) { throw "Catalog not found: $CatalogPath" }

[xml]$trx = Get-Content -LiteralPath $TrxPath -Raw
$catalog = Get-Content -LiteralPath $CatalogPath -Raw | ConvertFrom-Json

$ns = @{ t = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010" }
$results = Select-Xml -Xml $trx -XPath "//t:UnitTestResult" -Namespace $ns | ForEach-Object { $_.Node }
$defs = @{}
Select-Xml -Xml $trx -XPath "//t:UnitTest" -Namespace $ns | ForEach-Object {
    $n = $_.Node
    $defs[$n.id] = $n
}

$cases = @()
foreach ($r in $results) {
    $def = $defs[$r.testId]
    $fq = [string]$r.testName
    if ($def -and $def.TestMethod) {
        $className = [string]$def.TestMethod.className
        $methodName = [string]$def.TestMethod.name
        # TRX sometimes stores a short name; keep theory args from testName when present.
        if ($className -and $fq -notlike "Litty.Tests.*") {
            if ($fq -match '\(') {
                $fq = "$className.$fq"
            } elseif ($methodName) {
                $fq = "$className.$methodName"
            } else {
                $fq = "$className.$fq"
            }
        }
    }

    $outcome = [string]$r.outcome
    $verdict = switch ($outcome) {
        "Passed" { "ok" }
        "Failed" { "bad" }
        "Skipped" { "warn" }
        "NotExecuted" { "warn" }
        default { "bad" }
    }

    $elapsedMs = 0
    if ($r.duration) {
        try { $elapsedMs = [int]([TimeSpan]::Parse($r.duration).TotalMilliseconds) } catch { $elapsedMs = 0 }
    }

    $detail = ""
    if ($r.Output -and $r.Output.ErrorInfo) {
        $parts = @()
        if ($r.Output.ErrorInfo.Message) { $parts += [string]$r.Output.ErrorInfo.Message }
        if ($r.Output.ErrorInfo.StackTrace) { $parts += [string]$r.Output.ErrorInfo.StackTrace }
        $detail = ($parts -join "`n`n").Trim()
    } elseif ($r.Output -and $r.Output.StdOut) {
        $detail = ([string]$r.Output.StdOut).Trim()
    }

    $catKey = Get-CatalogKey $fq
    $cat = $null
    if ($catalog.cases.PSObject.Properties.Name -contains $catKey) {
        $cat = $catalog.cases.$catKey
    }

    $class = Get-ClassName $fq
    $groupTitle = $class
    $groupBlurb = ""
    if ($catalog.groups.PSObject.Properties.Name -contains $class) {
        $groupTitle = [string]$catalog.groups.$class.title
        $groupBlurb = [string]$catalog.groups.$class.blurb
    }

    $title = if ($cat -and $cat.title) { [string]$cat.title } else { Get-PlainTitle $fq }
    $plain = if ($cat -and $cat.plain) { [string]$cat.plain } else {
        "Automated check for $title.`n`nSee technical output below if this fails."
    }

    # Keep theory args visible in the nav label when present
    $navLabel = $title
    if ($fq -match '\((?<args>.+)\)\s*$') {
        $navLabel = "$title ($($Matches['args']))"
    }

    $cases += [ordered]@{
        id         = [Guid]::NewGuid().ToString("N")
        test       = $fq
        title      = $title
        nav_label  = $navLabel
        plain      = $plain
        group      = $groupTitle
        group_key  = $class
        group_blurb= $groupBlurb
        verdict    = $verdict
        outcome    = $outcome
        elapsed_ms = $elapsedMs
        detail     = $detail
    }
}

$cases = @($cases | Sort-Object { $_.group }, { $_.title }, { $_.test })
$ok = @($cases | Where-Object { $_.verdict -eq "ok" }).Count
$bad = @($cases | Where-Object { $_.verdict -eq "bad" }).Count
$warn = @($cases | Where-Object { $_.verdict -eq "warn" }).Count

if (-not $Version) {
    $Version = (Get-Date -Format "yyyy-MM-dd")
}

$report = [ordered]@{
    info = [ordered]@{
        product = $Product
        version = $Version
        generated_utc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss") + " UTC"
        trx = [IO.Path]::GetFileName($TrxPath)
        notes = [string]$catalog.notes
        total = $cases.Count
        ok = $ok
        bad = $bad
        warn = $warn
    }
    cases = $cases
}

$reportJson = $report | ConvertTo-Json -Depth 8 -Compress

$html = @"
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>$Product $Version test report</title>
<style>
  :root {
    --bg: #f4f6f8;
    --bg2: #ffffff;
    --panel: #f8fafc;
    --line: #d8dee6;
    --text: #1a2332;
    --muted: #5b6b7c;
    --ok: #1b7f4a;
    --warn: #9a6b00;
    --bad: #b42318;
    --ok-bg: #e8f6ee;
    --warn-bg: #fff6e0;
    --bad-bg: #fdecec;
    --accent: #2f6fed;
    --nav: 360px;
  }
  * { box-sizing: border-box; }
  html, body { margin: 0; height: 100%; overflow: hidden; background: var(--bg); color: var(--text);
    font: 14px/1.5 "Segoe UI", ui-sans-serif, system-ui, sans-serif; }
  body { display: flex; flex-direction: column; }
  header, footer {
    flex: 0 0 auto; padding: 18px 24px; background: var(--bg2);
    border-bottom: 1px solid var(--line);
  }
  footer { border-bottom: 0; border-top: 1px solid var(--line); }
  header h1 { margin: 0 0 4px; font-size: 22px; font-weight: 650; letter-spacing: -0.02em; }
  header h1 span { color: var(--accent); }
  .sub { color: var(--muted); }
  .score { display: flex; gap: 24px; margin-top: 12px; flex-wrap: wrap; }
  .score b { font-variant-numeric: tabular-nums; font-size: 18px; }
  .score .ok { color: var(--ok); } .score .warn { color: var(--warn); } .score .bad { color: var(--bad); }
  .layout { display: flex; flex: 1 1 auto; min-height: 0; }
  nav {
    width: var(--nav); flex: 0 0 var(--nav); background: var(--bg2);
    border-right: 1px solid var(--line); overflow-y: auto; min-height: 0; padding: 8px 0 20px;
  }
  .ghead {
    padding: 14px 16px 6px; font-size: 11px; letter-spacing: 0.08em;
    text-transform: uppercase; color: var(--muted); font-weight: 700;
  }
  button.case {
    display: flex; align-items: flex-start; gap: 10px; width: 100%; text-align: left;
    background: transparent; color: var(--text); border: 0; border-left: 3px solid transparent;
    padding: 8px 14px 8px 13px; cursor: pointer; font: inherit;
  }
  button.case:hover { background: #eef2f7; }
  button.case.active { background: #e8eefc; border-left-color: var(--accent); }
  .ball {
    width: 10px; height: 10px; border-radius: 50%; margin-top: 5px; flex: 0 0 10px;
    box-shadow: 0 0 0 3px color-mix(in srgb, currentColor 18%, transparent);
  }
  .ball.ok { background: var(--ok); color: var(--ok); }
  .ball.warn { background: var(--warn); color: var(--warn); }
  .ball.bad { background: var(--bad); color: var(--bad); }
  .cid { display: block; font-weight: 600; font-size: 13px; }
  .clab { display: block; color: var(--muted); font-size: 12px; margin-top: 2px; }
  main { flex: 1; min-width: 0; min-height: 0; overflow-y: auto; padding: 22px 28px 48px; background: var(--bg); }
  .kicker { color: var(--muted); font-size: 12px; text-transform: uppercase; letter-spacing: 0.06em; }
  h2 { margin: 4px 0 12px; font-size: 20px; }
  .badge {
    display: inline-block; padding: 2px 8px; border-radius: 999px;
    font-size: 12px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em;
  }
  .badge.ok { background: var(--ok-bg); color: var(--ok); }
  .badge.warn { background: var(--warn-bg); color: var(--warn); }
  .badge.bad { background: var(--bad-bg); color: var(--bad); }
  .meta { color: var(--muted); margin: 8px 0 16px; }
  pre {
    background: var(--bg2); border: 1px solid var(--line); border-radius: 8px;
    padding: 12px 14px; overflow-x: auto; white-space: pre-wrap; word-break: break-word;
    font: 12px/1.45 ui-monospace, SFMono-Regular, Consolas, monospace;
  }
  details { margin: 14px 0; }
  summary { cursor: pointer; font-weight: 600; }
  .whybox, .intentbox {
    margin: 0 0 16px; padding: 16px 18px; border-radius: 8px;
    border: 1px solid var(--line); background: var(--bg2);
  }
  .whybox.ok { border-color: #b7e0c7; background: var(--ok-bg); }
  .whybox.bad { border-color: #f0b4b0; background: var(--bad-bg); }
  .whybox.warn { border-color: #efd89a; background: var(--warn-bg); }
  .whybox h3, .intentbox h3 { margin: 0 0 10px; font-size: 15px; }
  .whybox p, .intentbox p { margin: 0 0 10px; font-size: 15px; line-height: 1.55; }
  .whybox p:last-child, .intentbox p:last-child { margin-bottom: 0; }
  .tech { margin-top: 28px; padding-top: 8px; border-top: 1px solid var(--line); }
  .tech > summary { color: var(--muted); font-weight: 700; font-size: 12px;
    text-transform: uppercase; letter-spacing: 0.06em; }
  button.case.info .ball { background: var(--accent); color: var(--accent); }
  .infolist { margin: 0 0 20px; }
  .infolist div {
    display: grid; grid-template-columns: 150px 1fr; gap: 8px 16px;
    padding: 8px 0; border-bottom: 1px solid var(--line);
  }
  .infolist dt { color: var(--muted); font-size: 11px; text-transform: uppercase;
    letter-spacing: 0.06em; font-weight: 700; padding-top: 2px; }
  .infolist dd { margin: 0; }
  code { font-family: ui-monospace, Consolas, monospace; font-size: 12px; }
</style>
</head>
<body>
<header>
  <h1><span>$Product</span> test report</h1>
  <div class="sub">Regression suite for core session, vault, host-key, and ZMODEM behavior. Open a case on the left for plain-English intent and technical detail.</div>
  <div class="score" id="score"></div>
</header>
<div class="layout">
  <nav id="nav"></nav>
  <main id="main"></main>
</div>
<footer>
  <div class="sub">Generated from <code>dotnet test</code> TRX + <code>scripts/test-catalog.json</code>. Version $Version.</div>
</footer>
<script>
const REPORT = $reportJson;

function ball(v) {
  if (v === 'ok') return 'ok';
  if (v === 'warn') return 'warn';
  return 'bad';
}
function esc(s) {
  return String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
}
function paras(s) {
  return String(s || '').split(/\n\n+/).filter(Boolean).map(p => '<p>' + esc(p) + '</p>').join('');
}
function renderNav() {
  const nav = document.getElementById('nav');
  nav.innerHTML = '';
  const b0 = document.createElement('button');
  b0.className = 'case info active';
  b0.innerHTML = '<span class="ball"></span><span><span class="cid">Test information</span><span class="clab">suite, counts, what ran</span></span>';
  b0.onclick = () => { setActive(b0); showInfo(); };
  nav.appendChild(b0);

  const groups = new Map();
  for (const c of REPORT.cases) {
    if (!groups.has(c.group)) groups.set(c.group, []);
    groups.get(c.group).push(c);
  }
  for (const [g, list] of groups) {
    const h = document.createElement('div');
    h.className = 'ghead';
    h.textContent = g;
    nav.appendChild(h);
    for (const c of list) {
      const b = document.createElement('button');
      b.className = 'case';
      b.innerHTML = '<span class="ball ' + ball(c.verdict) + '"></span>' +
        '<span><span class="cid">' + esc(c.nav_label || c.title) + '</span>' +
        '<span class="clab">' + esc(c.outcome) + (c.elapsed_ms ? (' · ' + c.elapsed_ms + ' ms') : '') + '</span></span>';
      b.onclick = () => { setActive(b); show(c.id); };
      nav.appendChild(b);
    }
  }
}
function setActive(btn) {
  document.querySelectorAll('button.case').forEach(x => x.classList.remove('active'));
  btn.classList.add('active');
}
function whyHtml(c) {
  const title = c.verdict === 'ok' ? 'Passed' : (c.verdict === 'warn' ? 'Skipped' : 'Failed');
  return '<div class="whybox ' + ball(c.verdict) + '"><h3>' + title + '</h3>' +
    '<p>' + esc(c.verdict === 'ok'
      ? 'This check behaved as expected.'
      : (c.verdict === 'warn' ? 'This check did not run.' : 'This check did not meet its expected result.')) +
    '</p></div>';
}
function showInfo() {
  const i = REPORT.info;
  document.getElementById('main').innerHTML =
    '<div class="kicker">session</div>' +
    '<h2>Test information</h2>' +
    '<div class="infolist">' +
      '<div><dt>Product</dt><dd>' + esc(i.product) + '</dd></div>' +
      '<div><dt>Version</dt><dd>' + esc(i.version) + '</dd></div>' +
      '<div><dt>Generated</dt><dd>' + esc(i.generated_utc) + '</dd></div>' +
      '<div><dt>Total</dt><dd>' + i.total + ' (' + i.ok + ' pass, ' + i.bad + ' fail, ' + i.warn + ' skip)</dd></div>' +
      '<div><dt>Source</dt><dd><code>' + esc(i.trx) + '</code></dd></div>' +
    '</div>' +
    '<div class="intentbox"><h3>About this run</h3>' + paras(i.notes || '') + '</div>';
}
function show(id) {
  const c = REPORT.cases.find(x => x.id === id);
  if (!c) return;
  const elapsed = c.elapsed_ms ? (' · ' + c.elapsed_ms + ' ms') : '';
  document.getElementById('main').innerHTML =
    '<div class="kicker">' + esc(c.group) + '</div>' +
    '<h2>' + esc(c.title) + '</h2>' +
    '<span class="badge ' + ball(c.verdict) + '">' + esc(c.outcome) + '</span>' +
    '<div class="meta"><code>' + esc(c.test) + '</code>' + elapsed + '</div>' +
    whyHtml(c) +
    '<div class="intentbox"><h3>What this checks</h3>' + paras(c.plain || '') + '</div>' +
    (c.group_blurb ? ('<div class="intentbox"><h3>Area</h3><p>' + esc(c.group_blurb) + '</p></div>') : '') +
    '<details class="tech"' + (c.verdict === 'bad' ? ' open' : '') + '>' +
      '<summary>Technical output</summary>' +
      '<pre>' + esc(c.detail || '(no additional output)') + '</pre>' +
    '</details>';
}
(function init() {
  const i = REPORT.info;
  document.getElementById('score').innerHTML =
    '<div class="ok"><b>' + i.ok + '</b> pass</div>' +
    '<div class="bad"><b>' + i.bad + '</b> fail</div>' +
    '<div class="warn"><b>' + i.warn + '</b> skip</div>';
  renderNav();
  showInfo();
})();
</script>
</body>
</html>
"@

$dir = Split-Path -Parent $OutputPath
if ($dir) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
Set-Content -LiteralPath $OutputPath -Value $html -Encoding UTF8
Write-Host "Wrote $OutputPath ($ok pass / $bad fail / $warn skip)"
if ($bad -gt 0) { exit 1 }
