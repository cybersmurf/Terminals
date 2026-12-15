using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Terminals.Network.Tools.Pcap
{
    /// <summary>
    /// Packet capture uses Npcap installed by the user, its license doesn't allow to ship it with Terminals.
    /// Npcap installs its libraries into System32\Npcap, which isn't in the DLL search path
    /// (only optional "WinPcap API-compatible mode" copies them to System32).
    /// </summary>
    internal static class NpcapLibrary
    {
        internal const string DOWNLOAD_URL = "https://npcap.com/#download";

        private const string LIBRARY_NAME = "wpcap.dll";

        private const uint LOAD_WITH_ALTERED_SEARCH_PATH = 0x00000008;

        private static readonly object loadLock = new object();

        private static bool loaded;

        internal static string NpcapFolder
        {
            get { return Path.Combine(Environment.SystemDirectory, "Npcap"); }
        }

        /// <summary>
        /// Loads wpcap.dll from Npcap folder, so the SharpPcap imports bind to it.
        /// Returns false, if Npcap isn't installed.
        /// </summary>
        internal static bool EnsureLoaded()
        {
            lock (loadLock)
            {
                if (loaded)
                    return true;

                string library = Path.Combine(NpcapFolder, LIBRARY_NAME);
                if (!File.Exists(library))
                    return false;

                // altered search path resolves Packet.dll next to wpcap.dll
                IntPtr handle = LoadLibraryEx(library, IntPtr.Zero, LOAD_WITH_ALTERED_SEARCH_PATH);
                if (handle == IntPtr.Zero)
                {
                    Logging.Error("Unable to load Npcap library " + library, new Win32Exception(Marshal.GetLastWin32Error()));
                    return false;
                }

                loaded = true;
                return true;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);
    }
}
