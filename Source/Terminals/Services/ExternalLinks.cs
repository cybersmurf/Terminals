using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Data;
using Terminals.Forms;
using Terminals.Updates;

namespace Terminals.Services
{
    internal class ExternalLinks : Common.Forms.ExternalLinks
    {
        internal static string TerminalsReleasesUrl
        {
            get { return Program.Resources.GetString("TerminalsURL"); }
        }

        internal static void ShowNpcapPage()
        {
            const string MESSAGE = "Packet capture requires Npcap, which isn't installed.\r\n" +
                "Install it with the default options and restart Terminals.\r\n\r\nDo you want to open the Npcap download page?";
            if (MessageBox.Show(MESSAGE, "Npcap required", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                OpenPath(Network.Tools.Pcap.NpcapLibrary.DOWNLOAD_URL);
            }
        }

        internal static void ShowFileInExplorer(string file)
        {
            Process.Start("explorer.exe", "/select,\"" + file + "\"");
        }

        internal static void AskIfShowReleasePage(Settings settings, ReleaseInfo releaseInfo)
        {
            ReleaseAsset package = releaseInfo.Package;
            string question = package != null
                ? string.Format("Do you want to download the package {0} ({1:0.0} MB) to your Downloads folder?",
                                package.Name, package.Size / (1024.0 * 1024.0))
                : "Do you want to show the release page?";
            string message = string.Format("Version:{0}\r\nPublished:{1}\r\n{2}", releaseInfo.Version, releaseInfo.Published, question);
            YesNoDisableResult answer = YesNoDisableForm.ShowDialog("New release is available", message);
            if (answer.Result == DialogResult.Yes)
            {
                if (package != null)
                    DownloadRelease(releaseInfo);
                else
                    ShowReleasePage(releaseInfo);
            }

            if (answer.Disable)
                settings.NeverShowTerminalsWindow = true;
        }

        internal static void ShowReleasePage(ReleaseInfo releaseInfo = null)
        {
            string url = releaseInfo != null && !string.IsNullOrEmpty(releaseInfo.PageUrl) ? releaseInfo.PageUrl : TerminalsReleasesUrl;
            OpenPath(url);
        }

        /// <summary>
        /// Downloads the package in background. When finished, offers to replace portable installation,
        /// otherwise shows the file in Explorer.
        /// Has to be called from GUI thread, the continuation returns to it.
        /// </summary>
        private static async void DownloadRelease(ReleaseInfo releaseInfo)
        {
            try
            {
                var downloader = new UpdateDownloader(UpdateManager.HttpClient);
                string folder = UpdateDownloader.GetDownloadsFolder();
                string file = await downloader.DownloadAsync(releaseInfo.Package, folder, System.Threading.CancellationToken.None);
                if (!TryReplacePortableInstallation(releaseInfo, file))
                    Process.Start("explorer.exe", "/select,\"" + file + "\"");
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to download the new release package", exception);
                string message = string.Format("Unable to download the new release:\r\n{0}\r\nDo you want to show the release page?", exception.Message);
                if (MessageBox.Show(message, "Terminals", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    ShowReleasePage(releaseInfo);
            }
        }

        /// <summary>
        /// Returns false, if the installation isn't portable, user doesn't want to replace it now,
        /// or the replacement can't be started.
        /// </summary>
        private static bool TryReplacePortableInstallation(ReleaseInfo releaseInfo, string packageFile)
        {
            string installDirectory = Program.Info.Location;
            if (!PortableUpdate.IsPortableInstallation(installDirectory))
                return false;

            string message = string.Format("Version {0} was downloaded and verified.\r\n\r\n" +
                "Do you want to install it now? Terminals will close, replace the application files and start again. " +
                "Your data and settings are kept.\r\n\r\nChoose No to show the downloaded package.", releaseInfo.Version);
            if (MessageBox.Show(message, "Terminals update", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return false;

            try
            {
                var update = new PortableUpdate(installDirectory, PortableUpdate.DefaultWorkDirectory);
                update.Extract(packageFile);
                string application = Path.Combine(installDirectory, PortableUpdate.APPLICATION_FILE);
                update.Start(Process.GetCurrentProcess().Id, application);
                Logging.Info("Portable installation update started, log: " + update.LogFile);
                Application.Exit();
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException ||
                                              exception is UnauthorizedAccessException || exception is System.ComponentModel.Win32Exception)
            {
                Logging.Error("Unable to start the portable installation update", exception);
                MessageBox.Show("Unable to install the update automatically:\r\n" + exception.Message +
                    "\r\nExtract the downloaded package over the installation folder manually.", "Terminals update",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        internal static void OpenAuthorPage()
        {
            OpenPath("http://weblogs.asp.net/rchartier/");
        }

        internal static void OpenLogsFolder()
        {
            OpenPath(FileLocations.LogDirectory);
        }

        internal static void CallExecuteBeforeConnected(IBeforeConnectExecuteOptions executeOptions, Func<IBeforeConnectExecuteOptions, bool> userConfirm)
        {
            if (executeOptions.Execute && !string.IsNullOrEmpty(executeOptions.Command))
            {
                if (!userConfirm(executeOptions))
                    return;

                ExecuteProcess(executeOptions);
            }
        }

        private static void ExecuteProcess(IBeforeConnectExecuteOptions executeOptions)
        {
            var processStartInfo = new ProcessStartInfo(executeOptions.Command, executeOptions.CommandArguments);
            processStartInfo.WorkingDirectory = executeOptions.InitialDirectory;
            Process process = Process.Start(processStartInfo);
            if (executeOptions.WaitForExit)
            {
                process.WaitForExit();
            }
        }

        internal static void Launch(SpecialCommandConfigurationElement command)
        {
            try
            {
                TryLaunch(command);
            }
            catch (Exception ex)
            {
                string message = String.Format("Could not Launch the shortcut application: '{0}'", command.Name);
                MessageBox.Show(message);
                Logging.Error(message, ex);
            }
        }

        private static void TryLaunch(SpecialCommandConfigurationElement command)
        {
            string exe = command.Executable;
            if (exe.Contains("%"))
                exe = exe.Replace("%systemroot%", Environment.GetEnvironmentVariable("systemroot"));

            var startInfo = new ProcessStartInfo(exe, command.Arguments);
            startInfo.WorkingDirectory = command.WorkingFolder;
            Process.Start(startInfo);
        }

        internal static void StartMsManagementConsole(IFavorite favorite)
        {
            if (favorite != null)
                Process.Start("mmc.exe", "compmgmt.msc /a /computer=" + favorite.ServerName);
        }

        internal static void OpenLocalComputerManagement()
        {
            Process.Start("mmc.exe", "compmgmt.msc /a /computer=.");
        }

        internal static void StartMsInfo32(IFavorite favorite)
        {
            if (favorite != null)
            {
                String programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                //if(programFiles.Contains("(x86)")) programFiles = programFiles.Replace(" (x86)","");
                String path = String.Format(@"{0}\common files\Microsoft Shared\MSInfo\msinfo32.exe", programFiles);
                if (File.Exists(path))
                {
                    Process.Start(String.Format("\"{0}\"", path), String.Format("/computer {0}", favorite.ServerName));
                }
            }
        }

        internal static void OpenTerminalServiceCommandPrompt(IConnectionExtra terminal, string psexecLocation)
        {
            String sessionId = String.Empty;
            if (!terminal.ConnectToConsole)
            {
                sessionId = TSManager.GetCurrentSession(terminal.Server,
                    terminal.UserName,
                    terminal.Domain,
                    Environment.MachineName).Id.ToString();
            }

            var process = new Process();
            String args = String.Format(" \\\\{0} -i {1} -d cmd", terminal.Server, sessionId);
            var startInfo = new ProcessStartInfo(psexecLocation, args);
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            process.StartInfo = startInfo;
            process.Start();
        }
    }
}
