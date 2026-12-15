using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using Terminals.Common.Connections;
using Terminals.Configuration;
using Terminals.Data;
using Terminals.Forms;

namespace Terminals.Integration.Import.MRemoteNG
{
    /// <summary>
    /// Imports mRemoteNG connection file (confCons.xml), versions 2.x.
    /// Containers are imported as tags (nearest folder name), "Inherit*" attributes
    /// take the value from parent container. Passwords are decrypted using the default
    /// mRemoteNG password or the password provided by user.
    /// Protocols not supported by Terminals (Rlogin, RAW, PowerShell, ...) are skipped.
    /// </summary>
    internal class ImportMRemoteNG : IImport
    {
        internal const string FILE_EXTENSION = ".xml";

        internal const string PROVIDER_NAME = "mRemoteNG connections";

        private const string ROOT_ELEMENT = "Connections";
        private const string NODE_ELEMENT = "Node";
        private const string CONTAINER = "Container";
        private const string INHERIT_PREFIX = "Inherit";
        private const string NOT_PROTECTED = "ThisIsNotProtected";
        private const string PROTECTED = "ThisIsProtected";
        private const int MAX_PASSWORD_ATTEMPTS = 3;

        private const string VNC = "VNC";
        private const string SSH = "SSH";
        private const string TELNET = "Telnet";
        private const string ICA = "ICA Citrix";

        /// <summary>
        /// Attributes, which inheritance flag doesn't follow the "Inherit" + name convention.
        /// </summary>
        private static readonly Dictionary<string, string> inheritanceNames = new Dictionary<string, string>
        {
            { "ConnectToConsole", "InheritUseConsoleSession" }
        };

        private static readonly Regex resolutionPattern = new Regex(@"^Res(\d+)x(\d+)$", RegexOptions.Compiled);

        private readonly IPersistence persistence;

        private readonly Func<string> askPassword;

        public ImportMRemoteNG(IPersistence persistence)
            : this(persistence, AskForPassword)
        {
        }

        /// <param name="persistence">Used to store imported passwords.</param>
        /// <param name="askPassword">Asks user for the file password, returns null if user cancels.</param>
        internal ImportMRemoteNG(IPersistence persistence, Func<string> askPassword)
        {
            this.persistence = persistence;
            this.askPassword = askPassword;
        }

        public string Name { get { return PROVIDER_NAME; } }

        public string KnownExtension { get { return FILE_EXTENSION; } }

        /// <summary>
        /// Number of connections skipped during last import, because their protocol isn't supported.
        /// </summary>
        internal int SkippedConnections { get; private set; }

        /// <summary>
        /// Detects the mRemoteNG file by its root element, because Terminals use the same file extension.
        /// </summary>
        internal static bool IsMRemoteNGFile(string fileName)
        {
            try
            {
                using (XmlReader reader = XmlReader.Create(fileName, CreateReaderSettings()))
                {
                    if (reader.MoveToContent() != XmlNodeType.Element)
                        return false;

                    return reader.LocalName == ROOT_ELEMENT && reader.GetAttribute("ConfVersion") != null;
                }
            }
            catch (Exception exception) when (exception is XmlException || exception is IOException ||
                                              exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public List<FavoriteConfigurationElement> ImportFavorites(string fileName)
        {
            try
            {
                return this.TryImport(fileName);
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to import mRemoteNG file", exception);
                return new List<FavoriteConfigurationElement>();
            }
        }

        private List<FavoriteConfigurationElement> TryImport(string fileName)
        {
            this.SkippedConnections = 0;
            XmlDocument document = LoadDocument(fileName);
            XmlElement root = document.DocumentElement;
            if (root == null || root.LocalName != ROOT_ELEMENT)
                throw new InvalidDataException("File isn't mRemoteNG connections file.");

            if (!string.IsNullOrEmpty(root.GetAttribute("KeyProtection")))
                throw new NotSupportedException("Import of mRemoteNG file protected by Windows account (DPAPI) isn't supported.");

            double version = ParseVersion(root.GetAttribute("ConfVersion"));
            MRemoteNGCrypto crypto = this.CreateAuthenticCrypto(root, version);
            if (crypto == null)
            {
                Logging.Warn("mRemoteNG import canceled, the file password wasn't provided.");
                return new List<FavoriteConfigurationElement>();
            }

            if (version >= 2.6 && IsTrue(root.GetAttribute("FullFileEncryption")))
                root.InnerXml = crypto.Decrypt(root.InnerText);

            var imported = new List<FavoriteConfigurationElement>();
            this.ImportNodes(root, null, string.Empty, crypto, imported);
            if (this.SkippedConnections > 0)
                Logging.Warn(string.Format("mRemoteNG import skipped {0} connections with unsupported protocol.", this.SkippedConnections));

            return imported;
        }

        private static XmlDocument LoadDocument(string fileName)
        {
            var document = new XmlDocument { XmlResolver = null };
            using (XmlReader reader = XmlReader.Create(fileName, CreateReaderSettings()))
            {
                document.Load(reader);
            }

            return document;
        }

        private static XmlReaderSettings CreateReaderSettings()
        {
            return new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true
            };
        }

        private static double ParseVersion(string value)
        {
            double version;
            if (double.TryParse((value ?? string.Empty).Replace(",", "."), NumberStyles.Float, CultureInfo.InvariantCulture, out version))
                return version;

            return 0;
        }

        private MRemoteNGCrypto CreateAuthenticCrypto(XmlElement root, double version)
        {
            Func<string, MRemoteNGCrypto> createCrypto = CreateCryptoFactory(root, version);
            MRemoteNGCrypto defaultCrypto = createCrypto(MRemoteNGCrypto.DEFAULT_PASSWORD);
            string protectedValue = root.GetAttribute("Protected");
            if (version <= 1.3 || string.IsNullOrEmpty(protectedValue) || IsAuthentic(defaultCrypto, protectedValue))
                return defaultCrypto;

            for (int attempt = 0; attempt < MAX_PASSWORD_ATTEMPTS; attempt++)
            {
                string password = this.askPassword();
                if (password == null)
                    return null;

                MRemoteNGCrypto crypto = createCrypto(password);
                if (IsAuthentic(crypto, protectedValue))
                    return crypto;
            }

            throw new UnauthorizedAccessException("Invalid mRemoteNG file password.");
        }

        private static Func<string, MRemoteNGCrypto> CreateCryptoFactory(XmlElement root, double version)
        {
            if (version < 2.6)
                return MRemoteNGCrypto.CreateLegacy;

            string engine = root.GetAttribute("EncryptionEngine");
            string mode = root.GetAttribute("BlockCipherMode");
            if (!IsEmptyOrEqual(engine, "AES") || !IsEmptyOrEqual(mode, "GCM"))
                throw new NotSupportedException(string.Format("mRemoteNG encryption {0}/{1} isn't supported, only AES/GCM.", engine, mode));

            int iterations;
            if (!int.TryParse(root.GetAttribute("KdfIterations"), NumberStyles.Integer, CultureInfo.InvariantCulture, out iterations))
                iterations = MRemoteNGCrypto.DEFAULT_ITERATIONS;

            return password => MRemoteNGCrypto.CreateAead(password, iterations);
        }

        private static bool IsAuthentic(MRemoteNGCrypto crypto, string protectedValue)
        {
            try
            {
                string decrypted = crypto.Decrypt(protectedValue);
                return decrypted == NOT_PROTECTED || decrypted == PROTECTED;
            }
            catch (Exception exception) when (exception is CryptographicException || exception is FormatException)
            {
                return false;
            }
        }

        private void ImportNodes(XmlElement parent, Dictionary<string, string> parentValues, string folder,
            MRemoteNGCrypto crypto, List<FavoriteConfigurationElement> imported)
        {
            foreach (XmlNode child in parent.ChildNodes)
            {
                var element = child as XmlElement;
                if (element == null || element.LocalName != NODE_ELEMENT)
                    continue;

                Dictionary<string, string> values = ResolveValues(element, parentValues);
                if (string.Equals(element.GetAttribute("Type"), CONTAINER, StringComparison.OrdinalIgnoreCase))
                {
                    this.ImportNodes(element, values, GetValue(values, "Name"), crypto, imported);
                    continue;
                }

                FavoriteConfigurationElement favorite = this.CreateFavorite(values, folder, crypto);
                if (favorite != null)
                    imported.Add(favorite);
            }
        }

        private static Dictionary<string, string> ResolveValues(XmlElement element, Dictionary<string, string> parentValues)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlAttribute attribute in element.Attributes)
            {
                string name = attribute.LocalName;
                if (name.StartsWith(INHERIT_PREFIX, StringComparison.Ordinal))
                    continue;

                string parentValue;
                if (parentValues != null && IsInherited(element, name) && parentValues.TryGetValue(name, out parentValue))
                    values[name] = parentValue;
                else
                    values[name] = attribute.Value;
            }

            return values;
        }

        private static bool IsInherited(XmlElement element, string attributeName)
        {
            string inheritanceName;
            if (!inheritanceNames.TryGetValue(attributeName, out inheritanceName))
                inheritanceName = INHERIT_PREFIX + attributeName;

            return IsTrue(element.GetAttribute(inheritanceName));
        }

        private FavoriteConfigurationElement CreateFavorite(Dictionary<string, string> values, string folder, MRemoteNGCrypto crypto)
        {
            string sourceProtocol = GetValue(values, "Protocol");
            string protocol = ConvertProtocol(sourceProtocol);
            if (protocol == null)
            {
                this.SkippedConnections++;
                return null;
            }

            string hostName = GetValue(values, "Hostname");
            string name = GetValue(values, "Name");
            var favorite = new FavoriteConfigurationElement();
            favorite.Name = string.IsNullOrEmpty(name) ? hostName : name;
            favorite.Protocol = protocol;
            favorite.ServerName = hostName;
            favorite.Notes = GetValue(values, "Descr");
            favorite.UserName = GetValue(values, "Username");
            favorite.DomainName = GetValue(values, "Domain");
            favorite.Tags = ConvertFolderToTag(folder);

            int port;
            if (int.TryParse(GetValue(values, "Port"), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port > 0)
                favorite.Port = port;

            ImportProtocolSpecific(favorite, sourceProtocol, values);
            this.ImportPassword(favorite, values, crypto);
            return favorite;
        }

        /// <summary>
        /// Tags are separated by comma, so the comma can't be part of the tag name.
        /// </summary>
        internal static string ConvertFolderToTag(string folder)
        {
            string[] words = folder.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", words);
        }

        private static string ConvertProtocol(string sourceProtocol)
        {
            switch ((sourceProtocol ?? string.Empty).ToUpperInvariant())
            {
                case "RDP": return KnownConnectionConstants.RDP;
                case "VNC": return VNC;
                case "SSH1":
                case "SSH2": return SSH;
                case "TELNET": return TELNET;
                case "HTTP": return KnownConnectionConstants.HTTP;
                case "HTTPS": return KnownConnectionConstants.HTTPS;
                case "ICA": return ICA;
                default: return null;
            }
        }

        private static void ImportProtocolSpecific(FavoriteConfigurationElement favorite, string sourceProtocol, Dictionary<string, string> values)
        {
            switch (favorite.Protocol)
            {
                case KnownConnectionConstants.RDP:
                    ImportRdp(favorite, values);
                    break;
                case SSH:
                    favorite.SshVersion = (byte)(string.Equals(sourceProtocol, "SSH1", StringComparison.OrdinalIgnoreCase) ? 1 : 2);
                    break;
                case KnownConnectionConstants.HTTP:
                case KnownConnectionConstants.HTTPS:
                    ImportWeb(favorite);
                    break;
            }
        }

        private static void ImportRdp(FavoriteConfigurationElement favorite, Dictionary<string, string> values)
        {
            favorite.ConnectToConsole = IsTrue(GetValue(values, "ConnectToConsole"));
            favorite.Colors = ConvertColors(GetValue(values, "Colors"));
            ImportResolution(favorite, GetValue(values, "Resolution"));
            favorite.Sounds = ConvertSounds(GetValue(values, "RedirectSound"));
            favorite.RedirectPrinters = IsTrue(GetValue(values, "RedirectPrinters"));
            favorite.RedirectPorts = IsTrue(GetValue(values, "RedirectPorts"));
            favorite.RedirectSmartCards = IsTrue(GetValue(values, "RedirectSmartCards"));
            // files older than 2.7 don't contain the clipboard attribute and mRemoteNG redirects the clipboard
            string clipboard;
            favorite.RedirectClipboard = !values.TryGetValue("RedirectClipboard", out clipboard) || IsTrue(clipboard);
            ImportGateway(favorite, values);
        }

        private static Colors ConvertColors(string colors)
        {
            switch (colors)
            {
                case "Colors256": return Colors.Bits8;
                case "Colors24Bit": return Colors.Bits24;
                case "Colors32Bit": return Colors.Bits32;
                default: return Colors.Bit16;
            }
        }

        private static void ImportResolution(FavoriteConfigurationElement favorite, string resolution)
        {
            switch (resolution)
            {
                case "Fullscreen":
                    favorite.DesktopSize = DesktopSize.FullScreen;
                    return;
                case "SmartSize":
                    favorite.DesktopSize = DesktopSize.AutoScale;
                    return;
                case "FitToWindow":
                case "":
                case null:
                    favorite.DesktopSize = DesktopSize.FitToWindow;
                    return;
            }

            Match match = resolutionPattern.Match(resolution);
            if (!match.Success)
            {
                favorite.DesktopSize = DesktopSize.FitToWindow;
                return;
            }

            int width = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            int height = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            favorite.DesktopSize = ConvertDesktopSize(width, height);
            favorite.DesktopSizeWidth = width;
            favorite.DesktopSizeHeight = height;
        }

        private static DesktopSize ConvertDesktopSize(int width, int height)
        {
            if (width == 640 && height == 480) return DesktopSize.x640;
            if (width == 800 && height == 600) return DesktopSize.x800;
            if (width == 1024 && height == 768) return DesktopSize.x1024;
            if (width == 1152 && height == 864) return DesktopSize.x1152;
            if (width == 1280 && height == 1024) return DesktopSize.x1280;
            return DesktopSize.Custom;
        }

        private static RemoteSounds ConvertSounds(string sounds)
        {
            switch (sounds)
            {
                case "LeaveAtRemoteComputer": return RemoteSounds.PlayOnServer;
                case "DoNotPlay": return RemoteSounds.DontPlay;
                default: return RemoteSounds.Redirect;
            }
        }

        private static void ImportGateway(FavoriteConfigurationElement favorite, Dictionary<string, string> values)
        {
            switch (GetValue(values, "RDGatewayUsageMethod"))
            {
                case "Always":
                    favorite.TsgwUsageMethod = 1;
                    break;
                case "Detect":
                    favorite.TsgwUsageMethod = 2;
                    break;
                default:
                    favorite.TsgwUsageMethod = 0;
                    return;
            }

            favorite.TsgwHostname = GetValue(values, "RDGatewayHostname");
            favorite.TsgwSeparateLogin = GetValue(values, "RDGatewayUseConnectionCredentials") == "No";
            favorite.TsgwUsername = GetValue(values, "RDGatewayUsername");
            favorite.TsgwDomain = GetValue(values, "RDGatewayDomain");
        }

        private static void ImportWeb(FavoriteConfigurationElement favorite)
        {
            string hostName = favorite.ServerName;
            Uri uri;
            if (hostName.Contains("://") && Uri.TryCreate(hostName, UriKind.Absolute, out uri))
            {
                favorite.Url = uri.AbsoluteUri;
                favorite.ServerName = uri.Host;
                favorite.Port = uri.Port;
                return;
            }

            string scheme = favorite.Protocol.ToLowerInvariant();
            favorite.Url = string.Format(CultureInfo.InvariantCulture, "{0}://{1}:{2}/", scheme, hostName, favorite.Port);
        }

        private void ImportPassword(FavoriteConfigurationElement favorite, Dictionary<string, string> values, MRemoteNGCrypto crypto)
        {
            string encrypted = GetValue(values, "Password");
            if (string.IsNullOrEmpty(encrypted))
                return;

            try
            {
                var security = new FavoriteConfigurationSecurity(this.persistence, favorite);
                security.Password = crypto.Decrypt(encrypted);
            }
            catch (Exception exception) when (exception is CryptographicException || exception is FormatException)
            {
                Logging.Error(string.Format("Unable to decrypt mRemoteNG password of connection '{0}'", favorite.Name), exception);
            }
        }

        private static string GetValue(Dictionary<string, string> values, string name)
        {
            string value;
            return values.TryGetValue(name, out value) ? value : string.Empty;
        }

        private static bool IsTrue(string value)
        {
            return string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsEmptyOrEqual(string value, string expected)
        {
            return string.IsNullOrEmpty(value) || string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static string AskForPassword()
        {
            InputBoxResult result = InputBox.Show("Password:", "Enter mRemoteNG file password", '*');
            return result.ReturnCode == DialogResult.OK ? result.Text : null;
        }
    }
}
