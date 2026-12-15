# Packs the .NET Framework 4.8 version of Terminals into portable zip without the installer.
# Files are taken from the list in PackageFiles.ps1, which has to reflect the application dependencies.
# Expects built solution in Release configuration (CI or Build.ps1).
param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$outputDir = Join-Path $PSScriptRoot "Output"
$binOutput = Join-Path $outputDir "$Configuration\net4.8"
$toZip = Join-Path $outputDir "net48-package"
$commonAssembly = Join-Path $PSScriptRoot "..\Source\Terminals\Properties\Common.AssemblyInfo.cs"

[string[]]$packageFiles = & (Join-Path $PSScriptRoot "PackageFiles.ps1")

# Extract the version from the Common.AssemblyInfo.cs
$versionLine = (Select-String -Path $commonAssembly "Version").Line
$versionStart = $versionLine.IndexOf("(""")
$versionEnd = $versionLine.IndexOf(".*")
$version = $versionLine.SubString($versionStart + 2, $versionEnd - $versionStart - 2)
$zipPath = Join-Path $outputDir "Terminals_v$version.zip"

if (Test-Path $toZip) { Remove-Item $toZip -Recurse -Force }
New-Item $toZip -ItemType Directory | Out-Null

foreach ($file in $packageFiles) {
    $source = Join-Path $binOutput $file
    if (-not (Test-Path $source)) { throw "Package file $file wasn't found in $binOutput, update PackageFiles.ps1." }
    $target = Join-Path $toZip $file
    $targetDir = Split-Path -Path $target
    if (-not (Test-Path $targetDir)) { New-Item $targetDir -ItemType Directory | Out-Null }
    Copy-Item $source $target
}

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $toZip "*") -DestinationPath $zipPath
Write-Output "Created $zipPath"
