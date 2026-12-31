# Winget packaging

Package id: **mike503.litty**

Manifests for the current release live under `winget/manifests/m/mike503/litty/<version>/`.
Releases publish both an Inno Setup installer and a portable exe; the winget package prefers the installer and also offers the portable build.
Community manifests use schema `1.28.0`. The locale file sets `PrivacyUrl` to https://github.com/mike503/litty/blob/main/PRIVACY.md.

## One-time setup (you)

1. Create a **classic** GitHub PAT with `public_repo` scope (needed to fork `microsoft/winget-pkgs` and open PRs).
2. In the litty repo: **Settings → Secrets and variables → Actions → New repository secret**
   - Name: `WINGET_PAT`
   - Value: that PAT
3. Sign the Microsoft CLA the first time a bot asks on your winget-pkgs PR.

## First submission (manual, once)

Until `mike503.litty` exists in the community repo, auto-update cannot run. Submit 0.5.2 once:

```powershell
winget install Microsoft.WingetCreate

# From the litty repo root:
wingetcreate submit --token <YOUR_GITHUB_PAT> .\winget\manifests\m\mike503\litty\0.5.2\

# Or validate locally first:
winget validate --manifest .\winget\manifests\m\mike503\litty\0.5.2\
winget settings --enable LocalManifestFiles
winget install --manifest .\winget\manifests\m\mike503\litty\0.5.2\
```

Manual alternative: fork [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs), copy the `0.5.2` folder to `manifests/m/mike503/litty/0.5.2/`, open one PR for that version only.

## After the first merge (automatic)

The `.github/workflows/winget.yml` workflow runs when a GitHub Release is published (and can be run manually). It uses `wingetcreate update` to bump the version from the new `litty-*-win-x64-setup.exe` URL and opens a PR on `winget-pkgs`.

```text
wingetcreate update mike503.litty --version <x.y.z> --urls "<setup-url>|x64|user" --submit
```

The `|x64|user` suffix matters: Inno's setup EXE is often sniffed as x86, and installs are per-user by default.

## Local publish reminder

```powershell
.\publish.ps1
```

Produces standalone + setup; tagging `v*` attaches them to the GitHub Release that winget consumes.
