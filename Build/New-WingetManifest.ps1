# Generates Windows Package Manager (winget) manifests for the portable zip package of Terminals.
# The output can be validated by "winget validate <dir>" and tested by "winget install --manifest <dir>".
# Submission to microsoft/winget-pkgs is a manual step (pull request), check first, if the package identifier exists.
#
# Example:
#   .\New-WingetManifest.ps1 -Version 5.0.0 -ZipPath .\Output\Terminals_v5.0.0.zip `
#       -InstallerUrl https://github.com/Terminals-Origin/Terminals/releases/download/v5.0.0/Terminals_v5.0.0.zip
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$InstallerUrl,
    # Local copy of the released zip to compute the hash, or the hash itself
    [string]$ZipPath,
    [string]$InstallerSha256,
    [ValidateSet("net48", "net10")][string]$Runtime = "net48",
    [string]$PackageIdentifier = "TerminalsOrigin.Terminals",
    [string]$Publisher = "Terminals Origin",
    [string]$RepositoryUrl = "https://github.com/Terminals-Origin/Terminals",
    [string]$OutputDir = (Join-Path $PSScriptRoot "Output\winget")
)

$ErrorActionPreference = "Stop"
$manifestVersion = "1.10.0"

if (-not $InstallerSha256) {
    if (-not $ZipPath) { throw "Provide ZipPath or InstallerSha256." }
    $InstallerSha256 = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash
}
$InstallerSha256 = $InstallerSha256.ToUpperInvariant()
if ($InstallerSha256 -notmatch '^[0-9A-F]{64}$') { throw "InstallerSha256 isn't valid SHA256 hash." }

$parts = $PackageIdentifier.Split('.')
$targetDir = Join-Path $OutputDir (Join-Path $PackageIdentifier.Substring(0, 1).ToLowerInvariant() (Join-Path ($parts -join '\') $Version))
if (Test-Path $targetDir) { Remove-Item $targetDir -Recurse -Force }
New-Item $targetDir -ItemType Directory | Out-Null

$dependencies = ""
if ($Runtime -eq "net10") {
    $dependencies = @"
Dependencies:
  PackageDependencies:
  - PackageIdentifier: Microsoft.DotNet.DesktopRuntime.10
"@
}

$versionManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$manifestVersion.schema.json
PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $manifestVersion
"@

$installerManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$manifestVersion.schema.json
PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
InstallerType: zip
NestedInstallerType: portable
NestedInstallerFiles:
- RelativeFilePath: Terminals.exe
  PortableCommandAlias: terminals
$dependencies
Installers:
- Architecture: neutral
  InstallerUrl: $InstallerUrl
  InstallerSha256: $InstallerSha256
ManifestType: installer
ManifestVersion: $manifestVersion
"@

$localeManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$manifestVersion.schema.json
PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
PackageLocale: en-US
Publisher: $Publisher
PublisherUrl: $RepositoryUrl
PublisherSupportUrl: $RepositoryUrl/issues
PackageName: Terminals
PackageUrl: $RepositoryUrl
License: MS-CL
LicenseUrl: $RepositoryUrl/blob/master/LICENSE.md
ShortDescription: Multi tab terminal services and remote desktop client.
Description: Terminals is a secure, multi tab terminal services/remote desktop client. It supports RDP, VNC, SSH, Telnet, ICA and web connections and stores connections in files or databases (SQL Server, SQLite, PostgreSQL, MySQL/MariaDB).
Tags:
- rdp
- remote-desktop
- ssh
- vnc
- telnet
ReleaseNotesUrl: $RepositoryUrl/releases/tag/v$Version
ManifestType: defaultLocale
ManifestVersion: $manifestVersion
"@

# winget requires UTF-8 without BOM
$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText((Join-Path $targetDir "$PackageIdentifier.yaml"), $versionManifest, $utf8)
[System.IO.File]::WriteAllText((Join-Path $targetDir "$PackageIdentifier.installer.yaml"), ($installerManifest -replace "(\r?\n){2,}", "`n"), $utf8)
[System.IO.File]::WriteAllText((Join-Path $targetDir "$PackageIdentifier.locale.en-US.yaml"), $localeManifest, $utf8)
Write-Output "Created winget manifests in $targetDir"
