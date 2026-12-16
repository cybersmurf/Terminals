# Terminals

[![CI](https://github.com/cybersmurf/Terminals/actions/workflows/main.yml/badge.svg?branch=feature/db-providers)](https://github.com/cybersmurf/Terminals/actions/workflows/main.yml)

Terminals is a multi tab client for remote desktops and terminals on Windows. It keeps many connections open side by side: RDP, VNC, VMRC, SSH, Telnet, ICA Citrix and web pages. Connections, groups and credentials are stored in files or in a database shared by a team.

This fork continues the [original project](https://github.com/Terminals-Origin/Terminals) with version 5.0: .NET 10, new databases, team features, password vaults and current RDP options. See the [changelog](CHANGELOG.md) for all changes.

> **Version 5.0 isn't released yet.** It is developed in the branch `feature/db-providers`. Builds of every commit are attached to the [CI runs](https://github.com/cybersmurf/Terminals/actions/workflows/main.yml) as artifacts. The last released version is [4.0.1](https://github.com/Terminals-Origin/Terminals/releases/tag/4.0.1) from 2017.

## Features

### Connections

- **RDP** by the Windows Remote Desktop ActiveX control (mstscax.dll):
  - full screen on all monitors or on selected monitors;
  - RD Gateway, KDC proxy, Microsoft Entra ID sign-in;
  - Restricted Admin mode and Remote Credential Guard;
  - automatic reconnect, keep alive, view only mode;
  - redirection of drives, devices, microphone and location.
- **VNC** by its own RFB client: ZRLE, Hextile, CopyRect, clipboard in both directions.
- **SSH and Telnet** by the bundled PuTTY 0.85, with SSH private keys.
- **Web pages** in Microsoft Edge WebView2.
- **ICA Citrix** and **VMRC**.

### Data store

- XML files, **SQLite**, **SQL Server**, **PostgreSQL** or **MariaDB/MySQL**.
- Copying of all data between stores, with passwords encrypted again for the target.
- For teams: private items, permissions per folder for Windows accounts and Active Directory groups, conflict detection when two people change the same connection, audit of changes.
- Backup to a folder every day. When the folder is synchronized by OneDrive, Google Drive, Dropbox, iCloud, Box, Nextcloud or ownCloud, the backup goes to the cloud too.

### Security

- Master password with PBKDF2-HMAC-SHA256 (600 000 iterations) and authenticated encryption of saved passwords.
- Passwords from external vaults, read only when connecting: Windows Credential Manager, Bitwarden, Vaultwarden, KeePass (KeePassXC), HashiCorp Vault and Azure Key Vault.

### Import and export

- Import from mRemoteNG, Remote Desktop Connection Manager, Royal TS (`.rjson`), Devolutions Remote Desktop Manager, Jump Desktop, `.rdp` files, vRD and muRD.
- Export to Terminals XML and `.rdp` files.

### Tools

- Screen captures with a capture manager.
- Network tools: ping, trace route, port scanner, packet capture by Npcap (`.pcap` for Wireshark), WMI, DNS and Whois lookup.

### Platform

- .NET Framework 4.8 and .NET 10 versions, High-DPI, dark mode in the .NET 10 version.
- Zip packages and MSI installers, automatic update of a portable installation.

See [Features and screen shots](Docs/Features-and-Screen-shots.md) for more.

## Requirements

- .NET Framework 4.8 version: Windows 7 SP1 to Windows 11, Windows Server 2008 R2 SP1 to Windows Server 2022, with .NET Framework 4.8.
- .NET 10 version: 64-bit Windows 10 or 11 with the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0).
- Optional: [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) on older Windows 10, [Npcap](https://npcap.com/) for packet capture, the CLI of the password vault you use.

Details are in [System requirements](Docs/System-Requirements.md).

## Build

You need Visual Studio 2026 (or MSBuild 18) with the .NET desktop workload and the .NET 10 SDK.

```powershell
msbuild Source\Terminals.sln -restore -m -p:Configuration=Release "-p:Platform=Mixed Platforms"
```

The output is in `Build\Output\Release\net4.8` and `Build\Output\Release\net10.0-windows`. `Build\Build.ps1` also creates the zip packages and the installers.

Tests use MSTest. SQL Server tests need SQL LocalDB. PostgreSQL, MySQL and MariaDB tests run when the variables `TERMINALS_TEST_POSTGRESQL`, `TERMINALS_TEST_MYSQL` and `TERMINALS_TEST_MARIADB` hold a connection string, otherwise they are skipped. More is in the [Developer guide](Docs/Developer-guide.md).

## Documentation

- [User documentation](Docs/User-documentation.md)
- [Application options](Docs/Application-Options.md)
- [Store data in SQL database](Docs/Store-data-in-SQL-database.md)
- [Backup and restore settings files](Docs/Backup-and-restore-settings-files.md)
- [Command line arguments](Docs/Command-line-arguments.md)
- [Developer guide](Docs/Developer-guide.md) and [writing a new plugin](Docs/WriteNewPlugin.md)
- [Analysis, vision and development plan](Docs/Vize-a-plan-rozvoje.md) (in Czech)

## License

[Microsoft Shared Source Community License (MS-CL)](LICENSE.md). PuTTY is bundled under its own MIT license.
