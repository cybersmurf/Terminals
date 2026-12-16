# Changelog

All notable changes to Terminals are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased] - 5.0.0

Version 5.0 is developed in the branch `feature/db-providers` of the fork [cybersmurf/Terminals](https://github.com/cybersmurf/Terminals). It isn't released yet. The release workflow creates a draft GitHub release when a tag `v5.0.0` is pushed.

### Platform

- Terminals is built for **.NET Framework 4.8 and .NET 10** side by side. Both versions have a zip package and an MSI installer. The .NET 10 version needs the .NET 10 Desktop Runtime (x64).
- All projects use the SDK project format and central package management.
- **High-DPI:** Terminals are system DPI aware, so Windows doesn't stretch them as a blurred bitmap. Remote desktop sessions get the scale of the local display.
- **Dark mode** in the .NET 10 version: Options > Interface > Theme > Color mode (Classic, System, Dark). It is experimental in WinForms, the default is Classic.
- **Web connections use WebView2** (Microsoft Edge, Chromium). When the WebView2 Runtime is missing, the Internet Explorer control is used.
- The connection dialog and the Options dialog scale with the system font on .NET 10. Before, pages of the connection dialog cut off fields like Port, the group buttons and RDP options.
- Own tab control replaces the TabControl library: tab header height follows the font, colors follow the theme, dragging a tab changes the order, dropping it outside detaches it, middle click closes it.

### Data store

- **New databases: SQLite, PostgreSQL and MariaDB/MySQL**, next to SQL Server and the XML files. SQLite is a local file and creates its schema itself. Server databases get the schema by the button **Create schema** in Options > Data store.
- The SQL layer is rewritten from Entity Framework 5 to Dapper. Existing SQL Server databases keep working.
- Versioned schema migrations. A database newer than the application is refused.
- **Copy data between stores** (File menu): connections, groups, credentials and icons, between the files and any database, in both directions. Passwords are decrypted by the source and encrypted again by the target.
- **Optimistic locking:** when somebody else changed the same connection, a dialog shows who, when, from where and which values differ, and lets you overwrite or discard your changes.
- **Incremental refresh:** every 30 seconds only changed connections are loaded again.
- **Audit:** connections keep who changed them and from which computer, history keeps the user and computer.
- **Team features:** private connections, folders and credentials, and permissions per folder (Read, Edit, Manage) for Windows accounts and Active Directory groups. Users and groups can be searched in Active Directory. Passwords of private items are encrypted by the owner's Windows account (DPAPI).
- **Backup to folder:** a daily zip of configuration, favorites, credentials, history, toolbars, icons and a consistent copy of the SQLite database, and the button **Back up now**. The number of kept backups is configurable.
- **Backup to the cloud:** the backup panel offers synchronized folders found on the computer: OneDrive (all accounts), Google Drive for desktop, Dropbox, iCloud Drive, Box, Nextcloud and ownCloud. The desktop client of the service sends the backup, Terminals doesn't need any account. The panel warns, when no master password protects the saved passwords.

### Security

- The key from the master password is derived by **PBKDF2-HMAC-SHA256 with 600 000 iterations** (before PBKDF2-HMAC-SHA1, 2121 iterations). Saved data are converted after the first sign-in.
- **Authenticated encryption** of saved passwords: AES-256-CBC with HMAC-SHA256 (encrypt-then-MAC). A changed or forged password is refused. Databases can opt in, because older versions can't read the new format.
- The master password can be remembered in Windows Credential Manager.
- **Passwords from external vaults:** instead of a password, a credential can hold a reference `vault:<provider>:<reference>`. The password is read only when connecting and Terminals don't store it. Providers:
  - Windows Credential Manager (`wincred`)
  - Bitwarden (`bitwarden`, Bitwarden CLI)
  - Vaultwarden (`vaultwarden`, separate Bitwarden CLI profile)
  - KeePass (`keepass`, KeePassXC CLI)
  - HashiCorp Vault (`hashicorp`)
  - Azure Key Vault (`azurekeyvault`, Azure CLI token)
- The RD Gateway password can also be a vault reference.
- PuTTY gets the password by a temporary file (`-pwfile`), not on the command line, where every process could see it.
- The plain text Flickr token is removed from the configuration.

### Protocols

- **RDP:**
  - Use all monitors in full screen, or only the selected monitors.
  - Sign in with Microsoft Entra ID.
  - Protect credentials by Restricted Admin mode or Remote Credential Guard.
  - KDC proxy.
  - Redirection of the microphone and location.
  - Hardware graphics decoding.
  - Automatic reconnect with a number of attempts, and keep alive interval.
  - Keep drawing in an inactive tab, and a view only mode (switchable from the toolbar).
  - Option to keep the screen updated in a minimized window (`RemoteDesktop_SuppressWhenMinimized`).
  - `.rdp` import and export keep the new values.
- **VNC:** own RFB client (RFC 6143, versions 3.3, 3.7 and 3.8) replaces VncSharp. It supports ZRLE, Hextile, CopyRect, Raw and desktop resizing, a VNC password or no security, keyboard with Unicode, mouse wheel and the clipboard in both directions.
- **SSH and Telnet:** PuTTY 0.85 (fixes CVE-2024-31497 of versions 0.68-0.80), new option for an SSH private key (`.ppk`).

### Import

- mRemoteNG (`confCons.xml` 2.x, including encrypted files)
- Remote Desktop Connection Manager 2.7 and newer (schema version 3), including credential profiles and RD Gateway
- Royal TS documents (RoyalJSON `.rjson`)
- Devolutions Remote Desktop Manager (`.rdm`)
- Jump Desktop (`.jump`, `.jdz`)

### Tools

- **Packet capture** uses SharpPcap 6 with Npcap and writes real `.pcap` files, which Wireshark opens. Npcap has to be installed separately. Before, the 32-bit WinPcap library didn't load in 64-bit Terminals.
- **Port scanner** uses TCP connect and doesn't need administrator rights. The raw socket scanner didn't work since Windows XP SP2.
- **Capture Manager:** copy captures to the clipboard as files or to a folder.

### Distribution

- **Release workflow:** a tag `v<version>` builds and tests both versions, packs zips and installers, writes `SHA256SUMS.txt`, creates a draft release and a winget manifest.
- **Updates:** the check reads GitHub Releases, downloads the package for the running version, verifies its size and SHA256, and replaces a portable installation automatically (with a backup and rollback).
- Installer moved to **WiX 5**. There is an installer for .NET Framework 4.8 and for .NET 10, one replaces the other.

### Removed

- Flickr upload of captures and the Amazon S3 backup. Both services stopped working years ago.
- Dial-up connections (RAS). The code was already disabled.
- Old libraries from the .NET 2.0 times: Entity Framework 5, VncSharp, zlib.net, Metro, HexEditor, TabControl, TransPort2006, the embedded SharpPcap 1.x and WinPcap.

### Fixed

- HTTP basic authentication of web connections sent a wrong header.
- Editing a connection without loaded protocol properties overwrote its RDP settings with defaults.
- A connection added by import lost its stored credentials in the SQL store.
- Changing the master password lost the default domain and user name.
- Copy of a favorite swapped encryption and compression and missed some RDP options.
- Captures taken in the morning and in the afternoon got the same file name.
- Closing a detached tab didn't release its connection.
- Arguments of PuTTY with spaces broke into more arguments.
- Data of a shared connection over 4 KB were cut.

## Branch 46-putty (2017 - 2026)

Work of the upstream branch `46-putty`, on which version 5.0 is based.

- Upgrade to .NET Framework 4.8 and SDK style projects, MSTest, GitHub Actions build.
- PuTTY menu in the toolbar and Tools menu, PuTTY 0.78.
- Warning when no master password is set, confirmation before running a command before connect.
- log4net 2.0.8, log files have the right extension.

## [4.0.1] - 2017-06-25

Last version supported by Windows Vista. See the [release](https://github.com/Terminals-Origin/Terminals/releases/tag/4.0.1).

## 4.0.0 - 2017-04-02

New options to disable protocol plugins.

[Unreleased]: https://github.com/cybersmurf/Terminals/compare/master...feature/db-providers
[4.0.1]: https://github.com/Terminals-Origin/Terminals/releases/tag/4.0.1
