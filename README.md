# litty (LiTTY)

SecureCRT-inspired SSH client for Windows. Lightweight TTY (LiTTY) - a self-contained .NET 10 WPF app that covers a lot of the usual PuTTY gripes (sessions, reconnect, ZMODEM, a real connect UI).

I'm a big fan of SecureCRT and have been a paid user for decades, but some corporate policies or licensing don't allow it, and PuTTY is annoying to deal with. litty is the tool I want in those situations.

## Download

Grab the latest build from [Releases](https://github.com/mike503/litty/releases):

| Asset | What it is |
|-------|------------|
| `litty-*-win-x64-setup.exe` | **Installer** - Start Menu shortcut, Add/Remove Programs, silent flags for automation |
| `litty-*-win-x64.exe` | **Standalone** - copy/run anywhere, no install |

Both are self-contained (~80 MB). First launch may extract natives under `%TEMP%\.net\` once.

Installer silent example:

```text
litty-0.5.2-win-x64-setup.exe /VERYSILENT /NORESTART /SUPPRESSMSGBOXES
```

Default install location is per-user: `%LocalAppData%\Programs\litty\` (no admin required).

Winget: package id `mike503.litty` (first submit + auto-PR notes in [WINGET.md](WINGET.md)).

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
- **Installer build** (optional locally): [Inno Setup](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`)

## Run

- **Installer**: run the setup exe, then launch litty from the Start Menu.
- **Standalone**: download `litty-*-win-x64.exe` and double-click it.

Session data lives under `%LocalAppData%\litty\` (kept if you uninstall the installed copy). Privacy policy: [PRIVACY.md](PRIVACY.md).

---

## Development

```powershell
cd litty
dotnet build litty.sln
dotnet run --project Litty.App
```

### Tests

Regression coverage targets **every listed feature** with pass and fail cases where practical (Connect tree/filter/editor validation, startup prefs, password + public-key auth, host-key trust, vault, keepalive, auto-reconnect countdown, ZMODEM, terminal defaults, clipboard gestures, status bar). Logic lives in `Litty.Core` so it can run headless; there is no full WPF UI automation harness yet. Releases refuse to publish unless this suite is green, and the HTML report is attached next to the binaries.

```powershell
.\scripts\Run-Tests.ps1
```

Opens a two-pane report under `TestResults\litty-*-test-report.html` (sidebar list with pass/fail dots; detail pane explains what each check means).

### Publish

```powershell
.\publish.ps1
```

Outputs:

- `publish\litty\litty.exe` - standalone single-file
- `publish\installer\litty-<version>-win-x64-setup.exe` - Inno Setup installer (requires ISCC on PATH / typical install location)

Tagged releases (`v*`) run tests first, then attach the setup exe, standalone exe, and HTML test report.

### Data location

| File | Purpose |
|------|---------|
| `sessions.json` | Saved sessions (password ciphertext only) |
| `vault.bin` | Master-password verifier / key salt |
| `known_hosts.json` | Trusted host keys |
| `settings.json` | App prefs (`showConnectOnStartup`, `autoReconnect`, `transferFolder`, ...) |

### Versioning

Semver in `Litty.App.csproj` (`Version` / `InformationalVersion`). Title bar shows `litty x.y.z`.
