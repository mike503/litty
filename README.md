# litty (LiTTY)

SecureCRT-inspired SSH client for Windows. Lightweight TTY (LiTTY) - a self-contained .NET 10 WPF app that covers a lot of the usual PuTTY gripes (sessions, reconnect, ZMODEM, a real connect UI).

I'm a big fan of SecureCRT and have been a paid user for decades, but some corporate policies or licensing don't allow it, and PuTTY is annoying to deal with. litty is the tool I want in those situations.

## Download

Grab the latest **single-file** build from [Releases](https://github.com/mike503/litty/releases): `litty-*-win-x64.exe`. Run it directly - no install, no unzip. (~80 MB; first launch may extract natives under `%TEMP%\.net\` once.)

## Features

- Main terminal window with SecureCRT-style **Connect** modal (tree, filter, New/Edit/Delete)
- Optional "Show dialog on startup"
- Password + public-key auth
- Host-key trust store (SHA-256)
- Master-password vault for saved session passwords (AES-GCM / PBKDF2)
- SSH keepalive (default 60s)
- Auto-reconnect with countdown
- ZMODEM (`rz`/`sz`) with transfer folder + progress
- Terminal: Consolas 10pt, UTF-8, 256-color xterm, 5000-line scrollback, scroll-on-keypress, resize
- Selection auto-copies; right-click / Shift+Insert paste
- Fat status bar (Ready / cipher / rows x cols / emulation / CAP/NUM)

## Requirements

- **Run**: Windows x64 (self-contained; no .NET install)
- **Build**: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.SDK.10`)

## Run

Download `litty-*-win-x64.exe` from Releases and double-click it. Session data lives under `%LocalAppData%\litty\`.

---

## Development

```powershell
cd litty
dotnet build litty.sln
dotnet run --project Litty.App
```

### Tests

Regression coverage targets **every listed feature** with pass and fail cases where practical (Connect tree/filter/editor validation, startup prefs, password + public-key auth, host-key trust, vault, keepalive, auto-reconnect countdown, ZMODEM, terminal defaults, clipboard gestures, status bar). Logic lives in `Litty.Core` so it can run headless; there is no full WPF UI automation harness yet. Releases refuse to publish unless this suite is green, and the HTML report is attached next to the exe.

```powershell
.\scripts\Run-Tests.ps1
```

Opens a two-pane report under `TestResults\litty-*-test-report.html` (sidebar list with pass/fail dots; detail pane explains what each check means).

### Publish

```powershell
.\publish.ps1
```

Output: `publish\litty\litty.exe` (single file). Tagged releases (`v*`) run tests first, then attach `litty-<version>-win-x64.exe` and `litty-<version>-test-report.html`.

### Data location

| File | Purpose |
|------|---------|
| `sessions.json` | Saved sessions (password ciphertext only) |
| `vault.bin` | Master-password verifier / key salt |
| `known_hosts.json` | Trusted host keys |
| `settings.json` | App prefs (`showConnectOnStartup`, `autoReconnect`, `transferFolder`, ...) |

### Versioning

Semver in `Litty.App.csproj` (`Version` / `InformationalVersion`). Title bar shows `litty x.y.z`.
