# litty (LiTTY)

SecureCRT-inspired SSH client for Windows that fixes a lot of the usual PuTTY gripes. Lightweight TTY (LiTTY) as a self-contained .NET 10 WPF app: copy the publish folder and run.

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

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build (`winget install Microsoft.DotNet.SDK.10`)
- Target machines only need the published folder (self-contained) - no admin / no install

## Build and run

```powershell
cd litty
dotnet build litty.sln
dotnet run --project Litty.App
```

## Publish (portable)

```powershell
.\publish.ps1
```

Run: `publish\litty\litty.exe`

## Data location

Flat files under `%LocalAppData%\litty\`:

| File | Purpose |
|------|---------|
| `sessions.json` | Saved sessions (password ciphertext only) |
| `vault.bin` | Master-password verifier / key salt |
| `known_hosts.json` | Trusted host keys |
| `settings.json` | App prefs (`showConnectOnStartup`, `autoReconnect`, `transferFolder`, ...) |

## Versioning

Semver in `Litty.App.csproj` (`Version` / `InformationalVersion`). Title bar shows `litty x.y.z`.

## Tests

```powershell
dotnet test litty.sln -c Release
```
