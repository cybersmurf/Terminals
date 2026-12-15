using System;
using System.IO;
using System.Text;

namespace Terminals.Plugins.Putty
{
    /// <summary>
    /// Temporary file with the password passed to PuTTY by -pwfile (PuTTY 0.77 and newer).
    /// Password on the command line ("-pw") is visible to all processes of the user (task manager, process list),
    /// the file is in the user's temp folder, which isn't accessible by other users, and is deleted
    /// right after PuTTY reads it at startup.
    /// </summary>
    internal sealed class PuttyPasswordFile : IDisposable
    {
        private PuttyPasswordFile(string path)
        {
            this.Path = path;
        }

        internal string Path { get; private set; }

        internal static string DefaultFolder
        {
            get { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Terminals"); }
        }

        /// <summary>
        /// Returns null, if there is no password to pass.
        /// </summary>
        internal static PuttyPasswordFile Create(string password)
        {
            return Create(password, DefaultFolder);
        }

        internal static PuttyPasswordFile Create(string password, string folder)
        {
            if (string.IsNullOrEmpty(password))
                return null;

            Directory.CreateDirectory(folder);
            string path = System.IO.Path.Combine(folder, "putty-" + Guid.NewGuid().ToString("N") + ".tmp");
            byte[] content = new UTF8Encoding(false).GetBytes(password);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(content, 0, content.Length);
            }

            File.SetAttributes(path, FileAttributes.Temporary | FileAttributes.NotContentIndexed);
            return new PuttyPasswordFile(path);
        }

        public void Dispose()
        {
            try
            {
                if (File.Exists(this.Path))
                    File.Delete(this.Path);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Logging.Warn("Unable to delete PuTTY password file: " + exception.Message);
            }
        }
    }
}
