using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Terminals.Updates
{
    /// <summary>
    /// Downloads release package and verifies its size and SHA256 hash published by GitHub.
    /// The package isn't extracted, user replaces the portable installation.
    /// </summary>
    internal class UpdateDownloader
    {
        private const string SHA256_PREFIX = "sha256:";

        private readonly HttpClient client;

        internal UpdateDownloader(HttpClient client)
        {
            this.client = client;
        }

        /// <summary>
        /// Downloads the package into target directory, returns full path of downloaded file.
        /// Existing file isn't overwritten, the name gets number suffix.
        /// </summary>
        /// <exception cref="InvalidDataException">Downloaded file doesn't match published size or hash.</exception>
        internal async Task<string> DownloadAsync(ReleaseAsset package, string targetDirectory, CancellationToken cancellationToken)
        {
            if (package == null)
                throw new ArgumentNullException(nameof(package));

            string fileName = ValidateFileName(package.Name);
            Directory.CreateDirectory(targetDirectory);
            string targetFile = CreateUniqueFileName(targetDirectory, fileName);
            string temporaryFile = targetFile + ".download";

            try
            {
                byte[] hash = await this.DownloadToFileAsync(package, temporaryFile, cancellationToken).ConfigureAwait(false);
                Verify(package, temporaryFile, hash);
                File.Move(temporaryFile, targetFile);
                return targetFile;
            }
            catch
            {
                DeleteQuietly(temporaryFile);
                throw;
            }
        }

        private async Task<byte[]> DownloadToFileAsync(ReleaseAsset package, string targetFile, CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, package.DownloadUrl))
            {
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
                using (HttpResponseMessage response = await this.client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var target = new FileStream(targetFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                    using (SHA256 sha = SHA256.Create())
                    {
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await source.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                        {
                            sha.TransformBlock(buffer, 0, read, null, 0);
                            await target.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                        }

                        sha.TransformFinalBlock(buffer, 0, 0);
                        return sha.Hash;
                    }
                }
            }
        }

        private static void Verify(ReleaseAsset package, string file, byte[] hash)
        {
            long size = new FileInfo(file).Length;
            if (package.Size > 0 && size != package.Size)
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture,
                    "Downloaded package has {0} bytes, but {1} bytes were expected.", size, package.Size));

            string expected = ParseSha256(package.Digest);
            if (expected == null)
            {
                Logging.Warn("Release package doesn't publish SHA256 digest, only its size was verified.");
                return;
            }

            string actual = ToHex(hash);
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA256 hash of downloaded package doesn't match the published digest.");
        }

        /// <summary>
        /// Returns hex encoded hash from "sha256:hex" digest or null, if the digest isn't SHA256.
        /// </summary>
        internal static string ParseSha256(string digest)
        {
            if (string.IsNullOrEmpty(digest) || !digest.StartsWith(SHA256_PREFIX, StringComparison.OrdinalIgnoreCase))
                return null;

            string hex = digest.Substring(SHA256_PREFIX.Length).Trim();
            return hex.Length == 64 ? hex : null;
        }

        private static string ToHex(byte[] bytes)
        {
            var chars = new char[bytes.Length * 2];
            for (int index = 0; index < bytes.Length; index++)
            {
                string pair = bytes[index].ToString("x2", CultureInfo.InvariantCulture);
                chars[index * 2] = pair[0];
                chars[index * 2 + 1] = pair[1];
            }

            return new string(chars);
        }

        /// <summary>
        /// The name comes from network, it can't contain path.
        /// </summary>
        internal static string ValidateFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.StartsWith(".", StringComparison.Ordinal))
                throw new InvalidDataException("Release package has invalid file name.");

            return name;
        }

        private static string CreateUniqueFileName(string directory, string fileName)
        {
            string candidate = Path.Combine(directory, fileName);
            string name = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            for (int index = 1; File.Exists(candidate) || File.Exists(candidate + ".download"); index++)
            {
                candidate = Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "{0} ({1}){2}", name, index, extension));
            }

            return candidate;
        }

        private static void DeleteQuietly(string file)
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
            catch (IOException exception)
            {
                Logging.Error("Unable to delete incomplete download " + file, exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                Logging.Error("Unable to delete incomplete download " + file, exception);
            }
        }

        /// <summary>
        /// Resolves the user Downloads folder, also when it was moved by user.
        /// </summary>
        internal static string GetDownloadsFolder()
        {
            var downloadsFolderId = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            IntPtr pathPointer;
            if (NativeMethods.SHGetKnownFolderPath(downloadsFolderId, 0, IntPtr.Zero, out pathPointer) == 0)
            {
                try
                {
                    return Marshal.PtrToStringUni(pathPointer);
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pathPointer);
                }
            }

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        private static class NativeMethods
        {
            [DllImport("shell32.dll")]
            internal static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr pszPath);
        }
    }
}
