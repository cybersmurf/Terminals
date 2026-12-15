using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Terminals.Updates
{
    /// <summary>
    /// Replaces portable installation by downloaded and verified release package.
    /// The package is extracted into staging folder, then PowerShell script waits until Terminals exit,
    /// backs up replaced files, copies the new ones and starts Terminals again. If copying fails,
    /// the backup is restored. User data aren't part of the package, so they stay untouched.
    /// Installation into Program Files (MSI) isn't replaced, the user runs the installer.
    /// </summary>
    internal class PortableUpdate
    {
        internal const string APPLICATION_FILE = "Terminals.exe";

        internal const string SCRIPT_NAME = "Update-Terminals.ps1";

        /// <summary>
        /// Runs in Windows PowerShell 5.1, which is part of every supported Windows.
        /// </summary>
        internal const string SCRIPT = @"param(
    [int]$ProcessId,
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Target,
    [Parameter(Mandatory = $true)][string]$Backup,
    [string]$Restart,
    [Parameter(Mandatory = $true)][string]$Log,
    [int]$TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'

function Write-Log([string]$message) {
    Add-Content -LiteralPath $Log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $message) -Encoding UTF8
}

function Copy-WithRetry([string]$from, [string]$to) {
    $directory = Split-Path -Path $to
    if (-not (Test-Path -LiteralPath $directory)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }
    for ($attempt = 1; $attempt -le 10; $attempt++) {
        try {
            Copy-Item -LiteralPath $from -Destination $to -Force
            return
        }
        catch {
            if ($attempt -eq 10) { throw }
            Start-Sleep -Milliseconds 500
        }
    }
}

$exited = $true
$Source = $Source.TrimEnd('\')
$Target = $Target.TrimEnd('\')
$replaced = New-Object System.Collections.Generic.List[string]
try {
    if ($ProcessId -gt 0) {
        $process = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
        if ($process -ne $null) {
            Write-Log ""Waiting for Terminals process $ProcessId to exit.""
            if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
                $exited = $false
                throw 'Terminals did not exit, the update was canceled.'
            }
        }
    }

    # the same path form as returned by Get-ChildItem, temp path may be in short 8.3 form
    $Source = (Get-Item -LiteralPath $Source).FullName.TrimEnd('\')
    $files = Get-ChildItem -LiteralPath $Source -Recurse -File
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Source.Length + 1)
        $destination = Join-Path $Target $relative
        if (Test-Path -LiteralPath $destination) {
            Copy-WithRetry $destination (Join-Path $Backup $relative)
        }
    }

    foreach ($file in $files) {
        $relative = $file.FullName.Substring($Source.Length + 1)
        Copy-WithRetry $file.FullName (Join-Path $Target $relative)
        $replaced.Add($relative)
    }

    Write-Log ""Terminals were updated, $($files.Count) files replaced, backup in $Backup.""
}
catch {
    Write-Log ""Update failed: $($_.Exception.Message)""
    foreach ($relative in $replaced) {
        $saved = Join-Path $Backup $relative
        if (Test-Path -LiteralPath $saved) {
            try { Copy-WithRetry $saved (Join-Path $Target $relative) }
            catch { Write-Log ""Unable to restore $($relative): $($_.Exception.Message)"" }
        }
    }

    if ($replaced.Count -gt 0) { Write-Log 'Previous version was restored from backup.' }
}

Remove-Item -LiteralPath $Source -Recurse -Force -ErrorAction SilentlyContinue
if ($exited -and $Restart) {
    Start-Process -FilePath $Restart -WorkingDirectory $Target
}
";

        private readonly string installDirectory;

        private readonly string workDirectory;

        /// <param name="installDirectory">Folder with running Terminals.exe</param>
        /// <param name="workDirectory">Folder for staging files, backup, script and log</param>
        internal PortableUpdate(string installDirectory, string workDirectory)
        {
            this.installDirectory = Path.GetFullPath(installDirectory);
            this.workDirectory = Path.GetFullPath(workDirectory);
        }

        internal string StagingDirectory
        {
            get { return Path.Combine(this.workDirectory, "staging"); }
        }

        internal string BackupDirectory { get; private set; }

        internal string LogFile
        {
            get { return Path.Combine(this.workDirectory, "update.log"); }
        }

        internal string ScriptFile
        {
            get { return Path.Combine(this.workDirectory, SCRIPT_NAME); }
        }

        /// <summary>
        /// Default work folder in user temp, outside of the installation.
        /// </summary>
        internal static string DefaultWorkDirectory
        {
            get { return Path.Combine(Path.GetTempPath(), "Terminals", "Update"); }
        }

        /// <summary>
        /// Portable installation is the one, which user can write to and isn't in Program Files.
        /// </summary>
        internal static bool IsPortableInstallation(string installDirectory)
        {
            string directory = AppendSeparator(Path.GetFullPath(installDirectory));
            foreach (Environment.SpecialFolder folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string programFiles = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(programFiles) && directory.StartsWith(AppendSeparator(programFiles), StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return File.Exists(Path.Combine(directory, APPLICATION_FILE)) && CanWrite(directory);
        }

        private static bool CanWrite(string directory)
        {
            string probe = Path.Combine(directory, "WriteAccessCheck-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>
        /// Extracts the package into clean staging folder. Entries pointing outside of the folder are rejected.
        /// </summary>
        /// <exception cref="InvalidDataException">The package is unsafe or doesn't contain Terminals.exe.</exception>
        internal void Extract(string packageFile)
        {
            string staging = this.StagingDirectory;
            if (Directory.Exists(staging))
                Directory.Delete(staging, true);

            Directory.CreateDirectory(staging);
            string stagingRoot = AppendSeparator(Path.GetFullPath(staging));
            using (FileStream stream = File.OpenRead(packageFile))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string destination = Path.GetFullPath(Path.Combine(stagingRoot, entry.FullName));
                    if (!destination.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Release package contains file outside of the package folder: " + entry.FullName);

                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                    {
                        Directory.CreateDirectory(destination);
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (Stream source = entry.Open())
                    using (FileStream target = File.Create(destination))
                    {
                        source.CopyTo(target);
                    }
                }
            }

            if (!File.Exists(Path.Combine(staging, APPLICATION_FILE)))
                throw new InvalidDataException("Release package doesn't contain " + APPLICATION_FILE + ".");
        }

        /// <summary>
        /// Writes the script and starts it hidden. The caller has to exit the application.
        /// </summary>
        /// <param name="processId">Process to wait for, 0 to not wait</param>
        /// <param name="restart">Application to start after update, null to not start anything</param>
        internal Process Start(int processId, string restart)
        {
            this.BackupDirectory = Path.Combine(this.workDirectory,
                "backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            File.WriteAllText(this.ScriptFile, SCRIPT, new UTF8Encoding(true));
            var arguments = new StringBuilder("-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File ");
            arguments.Append(Quote(this.ScriptFile))
                .Append(" -ProcessId ").Append(processId.ToString(CultureInfo.InvariantCulture))
                .Append(" -Source ").Append(Quote(this.StagingDirectory))
                .Append(" -Target ").Append(Quote(this.installDirectory))
                .Append(" -Backup ").Append(Quote(this.BackupDirectory))
                .Append(" -Log ").Append(Quote(this.LogFile));
            if (!string.IsNullOrEmpty(restart))
                arguments.Append(" -Restart ").Append(Quote(restart));

            var startInfo = new ProcessStartInfo(GetPowerShellPath(), arguments.ToString())
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = this.workDirectory
            };
            return Process.Start(startInfo);
        }

        private static string GetPowerShellPath()
        {
            string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            return Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        }

        /// <summary>
        /// Paths can't end by backslash inside quotes, it would escape the quote.
        /// </summary>
        private static string Quote(string path)
        {
            return "\"" + path.TrimEnd('\\') + "\"";
        }

        private static string AppendSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ? path : path + Path.DirectorySeparatorChar;
        }
    }
}
