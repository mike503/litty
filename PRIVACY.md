# LiTTY privacy policy

Effective: 31 December 2026

This policy describes how the LiTTY desktop SSH client (package `mike503.litty`, published as litty) handles data. LiTTY runs on your Windows PC. It does not operate a LiTTY account, cloud service, advertising network, or telemetry backend.

Questions: [GitHub issues](https://github.com/mike503/litty/issues).

## Data LiTTY accesses

LiTTY accesses only the data needed to open and run SSH sessions you start:

- Session details you enter or save: session name, folder, host, port, username, authentication method, private-key file path, keepalive, terminal type, and whether a password should be saved.
- Credentials you type: SSH passwords, private-key passphrases, and the local master password used to unlock saved secrets.
- Private-key files you point at on disk. LiTTY reads the selected key file to authenticate. It does not copy the key into the vault.
- SSH host-key fingerprints presented by the hosts you connect to.
- Terminal traffic for those sessions: keystrokes you send, and text the remote host sends back.
- Files you choose to send or receive with ZMODEM, and the local transfer folder you configure.
- Clipboard text when you copy a terminal selection or paste into a session.
- Local preferences such as whether the Connect window opens at startup, auto-reconnect, and the transfer folder.

LiTTY does not collect location, contacts, browsing history, advertising identifiers, or a LiTTY user profile.

## Local persistence

Saved data stays on the PC under `%LocalAppData%\litty\`:

| File | What it holds |
|------|----------------|
| `sessions.json` | Saved session metadata. Passwords are stored only as ciphertext when you choose to save them. |
| `vault.bin` | Master-password verifier and key salt used to unlock saved session passwords. |
| `known_hosts.json` | Hosts and ports whose SSH host keys you accepted and saved, with algorithm and SHA-256 fingerprint. |
| `settings.json` | Local app preferences. |

ZMODEM downloads go to the transfer folder, which defaults to `%UserProfile%\Downloads\litty\`.

The installer places the program under `%LocalAppData%\Programs\litty\`. Uninstalling LiTTY removes the program files and leaves `%LocalAppData%\litty\` in place so saved sessions are not deleted by accident.

The portable executable uses the same `%LocalAppData%\litty\` folder.

## Transmission

LiTTY transmits data only when you connect or transfer:

- To the SSH hosts you configure: username, the password or key-based authentication material needed for that login, and the terminal session traffic for that connection.
- For ZMODEM: the file contents of the transfer, over the same SSH session.
- To those hosts only. LiTTY does not send credentials, session files, or terminal traffic to the publisher, GitHub, or any other LiTTY-operated service.

GitHub is contacted only if you download LiTTY, open project pages, or file an issue. The published 0.5.2 client does not check for updates on its own.

The remote SSH server, and anyone who can observe that server, is chosen by you. Their logging and retention are outside this policy.

## Retention and deletion

Saved sessions, the vault, trusted host keys, and preferences remain until you delete them.

You can:

- Delete a saved session in the Connect window.
- Clear a saved password by editing the session and turning off save-password, or by deleting the session.
- Remove trusted host keys by editing or deleting `known_hosts.json`.
- Wipe all LiTTY local data by deleting `%LocalAppData%\litty\` after closing the app.
- Delete received files from the transfer folder.

The master password cannot be recovered from `vault.bin`. If you forget it, delete `vault.bin` (and the sealed passwords in `sessions.json` if you want a clean vault) and set a new master password on next launch. Session host and username settings in `sessions.json` remain unless you delete that file too.

Uninstalling the app does not delete `%LocalAppData%\litty\` or the transfer folder.

## User controls

- Connect only to hosts you enter or save.
- Leave “Save password” off so the password is used for that login and not written to `sessions.json`.
- Choose whether to accept a new or changed host key, and whether to save that trust decision.
- Copy and paste through the terminal clipboard gestures.
- Change the transfer folder in settings.
- Delete sessions, host-key records, transfer files, or the whole `%LocalAppData%\litty\` folder.

## Safeguards

- Saved session passwords are sealed with AES-GCM. The vault key is derived from the master password with PBKDF2 (200,000 iterations) and a random salt. The master password itself is not stored.
- `sessions.json` holds password ciphertext only, not plaintext passwords.
- SSH connections use the SSH protocol to the host you selected. Host-key fingerprints are checked against `known_hosts.json`. A missing or changed key is shown for your decision; a mismatch is not trusted silently.
- Installer and portable builds run in the current Windows user profile by default. `%LocalAppData%\litty\` is inside that profile and is subject to Windows account permissions.
- LiTTY does not send saved data to a publisher server, so there is no LiTTY-side copy to breach or retain.

These safeguards protect local files at rest and the SSH channel in transit. They do not replace Windows account security, disk encryption, or the security of the hosts you connect to.

## Changes

If this policy changes, the updated text will be published at this same URL. The effective date at the top will change with the revision.
