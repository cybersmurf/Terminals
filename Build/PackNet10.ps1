# Publishes the .NET 10 version of Terminals including plugins and packs it into zip.
# The package is framework dependent, it needs .NET 10 Desktop Runtime (x64) installed.
# Expects restored and built solution (Build.ps1 or CI). Doesn't touch the .NET Framework 4.8 output.
param(
    [string]$Configuration = "Release",
    [string]$MSBuild = "msbuild"
)

$ErrorActionPreference = "Stop"
$framework = "net10.0-windows"
$sourceDir = Join-Path $PSScriptRoot "..\Source"
$outputDir = Join-Path $PSScriptRoot "Output"
$publishDir = Join-Path $outputDir "net10-publish"
$commonAssembly = Join-Path $sourceDir "Terminals\Properties\Common.AssemblyInfo.cs"

function Publish-Project([string]$project, [string]$targetDir) {
    # forward slash at the end, backslash before the quote would escape it
    & $MSBuild $project -t:Publish -nologo -verbosity:minimal "-p:Configuration=$Configuration" `
        "-p:TargetFramework=$framework" "-p:PublishDir=$targetDir/"
    if ($LASTEXITCODE -ne 0) { throw "Publish of $project failed." }
}

# Extract the version from the Common.AssemblyInfo.cs
$versionLine = (Select-String -Path $commonAssembly "Version").Line
$versionStart = $versionLine.IndexOf("(""")
$versionEnd = $versionLine.IndexOf(".*")
$version = $versionLine.SubString($versionStart + 2, $versionEnd - $versionStart - 2)
$zipPath = Join-Path $outputDir "Terminals_v$($version)_net10.zip"

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item $publishDir -ItemType Directory | Out-Null

Publish-Project (Join-Path $sourceDir "Terminals\Terminals.csproj") $publishDir

$pluginsDir = Join-Path $publishDir "Plugins"
foreach ($plugin in Get-ChildItem $sourceDir -Directory -Filter "Terminals.Plugins.*") {
    $name = $plugin.Name.Substring("Terminals.Plugins.".Length)
    $project = Join-Path $plugin.FullName "$($plugin.Name).csproj"
    Publish-Project $project (Join-Path $pluginsDir $name)
}

# User data are created by the application, the package must not overwrite them, when extracted over portable installation.
# Thumbs and Resources aren't part of the .NET Framework package nor the installer.
foreach ($folder in "Data", "Thumbs", "Resources") {
    $path = Join-Path $publishDir $folder
    if (Test-Path $path) { Remove-Item $path -Recurse -Force }
}

# Only Windows native libraries are needed
Get-ChildItem (Join-Path $publishDir "runtimes") -Directory |
    Where-Object { $_.Name -notlike "win*" } |
    Remove-Item -Recurse -Force

Get-ChildItem $publishDir -Recurse -Filter "*.pdb" | Remove-Item -Force

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $zipPath
Write-Output "Created $zipPath"
