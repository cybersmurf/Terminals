using Microsoft.Win32;

namespace Terminals.Configuration
{
    /// <summary>
    /// Windows setting of the Remote Desktop client for current user. When the client window is minimized,
    /// the client asks the server to stop sending the screen (Suppress Output PDU) and the remote session isn't drawn,
    /// so UI tests running in it fail. Value 2 of RemoteDesktop_SuppressWhenMinimized keeps the session drawing.
    /// The setting is shared by all Remote Desktop clients of the user (mstsc and Terminals).
    /// </summary>
    internal class RdpMinimizedDrawing
    {
        internal const string KEY_PATH = @"Software\Microsoft\Terminal Server Client";

        internal const string VALUE_NAME = "RemoteDesktop_SuppressWhenMinimized";

        internal const int KEEP_DRAWING = 2;

        private readonly RegistryKey root;

        private readonly string keyPath;

        public RdpMinimizedDrawing()
            : this(Registry.CurrentUser, KEY_PATH)
        {
        }

        internal RdpMinimizedDrawing(RegistryKey root, string keyPath)
        {
            this.root = root;
            this.keyPath = keyPath;
        }

        /// <summary>
        /// Gets true, if the remote session is drawn also in minimized client window.
        /// </summary>
        internal bool KeepDrawing
        {
            get
            {
                using (RegistryKey key = this.root.OpenSubKey(this.keyPath))
                {
                    object value = key == null ? null : key.GetValue(VALUE_NAME);
                    return value is int && (int)value == KEEP_DRAWING;
                }
            }
        }

        /// <summary>
        /// Writes the value only if the state changes. Switching off deletes the value,
        /// any other value written by somebody else stays untouched.
        /// </summary>
        internal void Save(bool keepDrawing)
        {
            if (keepDrawing == this.KeepDrawing)
                return;

            if (keepDrawing)
            {
                using (RegistryKey key = this.root.CreateSubKey(this.keyPath))
                {
                    key.SetValue(VALUE_NAME, KEEP_DRAWING, RegistryValueKind.DWord);
                }
            }
            else
            {
                using (RegistryKey key = this.root.OpenSubKey(this.keyPath, true))
                {
                    if (key != null)
                        key.DeleteValue(VALUE_NAME, false);
                }
            }
        }
    }
}
