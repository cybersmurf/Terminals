using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.CaptureManager
{
    internal static class CaptureManager
    {
        private static readonly Settings settings = Settings.Instance;

        public static string CaptureRoot
        {
            get
            {
                return settings.CaptureRoot;
            }
        }

        public static Captures LoadCaptures(string path)
        {
            var captures = new Captures();
            var dir = new DirectoryInfo(path);

            foreach (FileInfo cap in GetFiles(dir))
            {
                var newCap = new Capture(cap.FullName);
                captures.Add(newCap);
            }

            return captures;
        }

        private static FileInfo[] GetFiles(DirectoryInfo dir)
        {
            try
            {
                return dir.GetFiles("*.png");
            }
            catch (Exception)
            {
                return new FileInfo[0];
            }
        }

        internal static void PerformScreenCapture(Control control, IFavorite favorite)
        {
            string name = ResolveFileName(favorite);
            // 24 hours format, otherwise captures from morning and afternoon have the same name
            string formatedDate = DateTime.Now.ToString("yyyy_MM_dd_HH_mm_ss");
            string filename = String.Format("{0}{1}.png", name, formatedDate);
            string tempFile = Path.Combine(CaptureRoot, filename);
            var sc = new ScreenCapture();
            Bitmap bmp = sc.CaptureControl(control, tempFile, ImageFormatTypes.imgPNG);

            if (settings.EnableCaptureToClipboard)
                Clipboard.SetImage(bmp);
        }

        private static string ResolveFileName(IFavorite favorite)
        {
            if (favorite != null && !string.IsNullOrEmpty(favorite.Name))
                return favorite.Name + "-";

            return string.Empty;
        }

        /// <summary>
        /// Copies the capture files into the target folder, which is created when missing.
        /// Existing files aren't overwritten, the copy gets a number in its name instead.
        /// Returns full paths of the created copies.
        /// </summary>
        internal static List<string> CopyCaptures(IEnumerable<string> captureFiles, string targetFolder)
        {
            Directory.CreateDirectory(targetFolder);
            var copies = new List<string>();
            foreach (string captureFile in captureFiles)
            {
                string target = CreateUniqueFileName(targetFolder, Path.GetFileName(captureFile));
                File.Copy(captureFile, target);
                copies.Add(target);
            }

            return copies;
        }

        /// <summary>
        /// Returns full path of not existing file in the folder. If the file name is already used,
        /// adds the first free number in brackets, e.g. "capture (2).png".
        /// </summary>
        internal static string CreateUniqueFileName(string folder, string fileName)
        {
            string target = Path.Combine(folder, fileName);
            string name = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            int counter = 2;
            while (File.Exists(target))
            {
                target = Path.Combine(folder, String.Format("{0} ({1}){2}", name, counter, extension));
                counter++;
            }

            return target;
        }

        public static List<DirectoryInfo> LoadCaptureFolder(string path)
        {
            if (!Directory.Exists(path))
                return new List<DirectoryInfo>();

            DirectoryInfo dir = new DirectoryInfo(path);
            return new List<DirectoryInfo>(dir.GetDirectories());
        }

        internal static void EnsureRoot()
        {
            try
            {
                TryEnsureRoot();
            }
            catch (Exception exception)
            {
                string logMessage = String.Format("Capture root could not be created, set it to the default value : {0}", CaptureRoot);
                Logging.Error(logMessage, exception);
            }
        }

        private static void TryEnsureRoot()
        {
            string root = CaptureRoot;
            if (Directory.Exists(root))
                return;

            Logging.Info(String.Format("Capture root folder does not exist:{0}. Lets try to create it now.", root));
            Directory.CreateDirectory(root);
        }
    }
}
