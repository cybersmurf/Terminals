using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terminals.Common.Connections;
using Terminals.Integration.Import.RoyalTs;

namespace Terminals.Integration.Import.JumpDesktop
{
    /// <summary>
    /// Imports Jump Desktop connections documented in "Jump Desktop file formats":
    /// ".jump" is JSON object of one entry, ".jdz" is zip archive with ".jump" files in "servers" folder.
    /// Entry "TypeCode" 1 is computer, 2 SSH server and 3 RD Gateway. Computers are imported,
    /// "ProtocolTypeCode" 0 is RDP, 1 VNC; Fluid and other protocols are skipped.
    /// RD Gateway referenced by "RDGatewayUniqueId" in the same archive is assigned to the RDP connection.
    /// Tags are imported as tags. Jump Desktop doesn't store passwords in these files.
    /// </summary>
    internal class ImportJumpDesktop : IImport
    {
        internal const string FILE_EXTENSION = ".jump";

        internal const string ARCHIVE_EXTENSION = ".jdz";

        private const int COMPUTER = 1;
        private const int RD_GATEWAY = 3;
        private const int RDP_PROTOCOL = 0;
        private const int VNC_PROTOCOL = 1;
        private const string VNC = "VNC";

        /// <summary>
        /// Single entry is small JSON, larger archive entries are ignored.
        /// </summary>
        private const long MAX_ENTRY_SIZE = 1024 * 1024;

        // archive with many small entries cant exhaust memory either
        internal const int MAX_ENTRIES = 10000;

        internal const long MAX_TOTAL_SIZE = 64L * 1024 * 1024;

        private readonly string extension;

        public ImportJumpDesktop()
            : this(FILE_EXTENSION)
        {
        }

        public ImportJumpDesktop(string extension)
        {
            this.extension = extension;
        }

        public string Name
        {
            get { return this.extension == ARCHIVE_EXTENSION ? "Jump Desktop archive" : "Jump Desktop connection"; }
        }

        public string KnownExtension { get { return this.extension; } }

        /// <summary>
        /// Number of computers skipped during last import, because their protocol isn't supported.
        /// </summary>
        internal int SkippedConnections { get; private set; }

        public List<FavoriteConfigurationElement> ImportFavorites(string fileName)
        {
            try
            {
                this.SkippedConnections = 0;
                List<JObject> entries = LoadEntries(fileName);
                List<FavoriteConfigurationElement> imported = this.ImportEntries(entries);
                if (this.SkippedConnections > 0)
                    Logging.Warn(string.Format("Jump Desktop import skipped {0} computers with unsupported protocol.", this.SkippedConnections));

                return imported;
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to import Jump Desktop file", exception);
                return new List<FavoriteConfigurationElement>();
            }
        }

        private static List<JObject> LoadEntries(string fileName)
        {
            if (string.Equals(Path.GetExtension(fileName), ARCHIVE_EXTENSION, StringComparison.OrdinalIgnoreCase))
                return LoadArchive(fileName);

            return new List<JObject> { ParseEntry(File.ReadAllText(fileName)) };
        }

        private static List<JObject> LoadArchive(string fileName)
        {
            var entries = new List<JObject>();
            long totalSize = 0;
            using (var archive = new ZipArchive(File.OpenRead(fileName), ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (!entry.FullName.EndsWith(FILE_EXTENSION, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (entries.Count >= MAX_ENTRIES || totalSize >= MAX_TOTAL_SIZE)
                    {
                        Logging.Warn("Jump Desktop import stopped, the archive contains too many entries.");
                        break;
                    }

                    // the size in the archive header may lie, the data are read up to the limit only
                    byte[] content = entry.Length > MAX_ENTRY_SIZE ? null : ReadLimited(entry, MAX_ENTRY_SIZE);
                    if (content == null)
                    {
                        Logging.Warn("Jump Desktop import skipped too large entry " + entry.FullName);
                        continue;
                    }

                    totalSize += content.Length;
                    try
                    {
                        // the reader removes byte order mark
                        using (var reader = new StreamReader(new MemoryStream(content), Encoding.UTF8))
                            entries.Add(ParseEntry(reader.ReadToEnd()));
                    }
                    catch (JsonException exception)
                    {
                        Logging.Warn("Jump Desktop import skipped invalid entry " + entry.FullName + ": " + exception.Message);
                    }
                }
            }

            return entries;
        }

        /// <summary>
        /// Returns null, if the entry is longer than the limit.
        /// </summary>
        private static byte[] ReadLimited(ZipArchiveEntry entry, long limit)
        {
            using (Stream stream = entry.Open())
            using (var content = new MemoryStream())
            {
                var buffer = new byte[16 * 1024];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    content.Write(buffer, 0, read);
                    if (content.Length > limit)
                        return null;
                }

                return content.ToArray();
            }
        }

        /// <summary>
        /// Examples in Jump Desktop documentation contain trailing commas, Json.NET accepts them.
        /// </summary>
        internal static JObject ParseEntry(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                var entry = JToken.ReadFrom(reader) as JObject;
                if (entry == null)
                    throw new JsonReaderException("Jump Desktop entry has to be JSON object.");

                return entry;
            }
        }

        private List<FavoriteConfigurationElement> ImportEntries(List<JObject> entries)
        {
            Dictionary<string, JObject> gateways = entries
                .Where(entry => GetInt(entry, "TypeCode", COMPUTER) == RD_GATEWAY)
                .GroupBy(entry => GetValue(entry, "UniqueId"), StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Key.Length > 0)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            var imported = new List<FavoriteConfigurationElement>();
            foreach (JObject entry in entries.Where(candidate => GetInt(candidate, "TypeCode", COMPUTER) == COMPUTER))
            {
                FavoriteConfigurationElement favorite = this.CreateFavorite(entry, gateways);
                if (favorite != null)
                    imported.Add(favorite);
            }

            return imported;
        }

        private FavoriteConfigurationElement CreateFavorite(JObject entry, Dictionary<string, JObject> gateways)
        {
            string protocol = ConvertProtocol(GetInt(entry, "ProtocolTypeCode", RDP_PROTOCOL));
            if (protocol == null)
            {
                this.SkippedConnections++;
                return null;
            }

            string host = GetValue(entry, "TcpHostName");
            string name = GetValue(entry, "DisplayName");
            var favorite = new FavoriteConfigurationElement();
            favorite.Name = string.IsNullOrEmpty(name) ? host : name;
            favorite.Protocol = protocol;
            favorite.ServerName = host;
            int port = GetInt(entry, "TcpPort", 0);
            favorite.Port = port > 0 && port <= 65535 ? port : ImportRoyalJson.GetDefaultPort(protocol);
            favorite.Tags = ConvertTags(entry);

            string domain = GetValue(entry, "Domain");
            string userName = GetValue(entry, "Username");
            if (string.IsNullOrEmpty(domain))
                userName = ImportRoyalJson.SplitDomain(userName, out domain);

            favorite.UserName = userName;
            favorite.DomainName = domain;

            if (protocol == KnownConnectionConstants.RDP)
            {
                favorite.UseMultimon = IsTrue(entry, "UseAllMonitors");
                ImportGateway(favorite, entry, gateways);
            }

            if (!string.IsNullOrEmpty(GetValue(entry, "SshServerUniqueId")))
                Logging.Warn(string.Format("Jump Desktop SSH tunnel of '{0}' isn't imported.", favorite.Name));

            return favorite;
        }

        internal static string ConvertProtocol(int protocolCode)
        {
            switch (protocolCode)
            {
                case RDP_PROTOCOL:
                    return KnownConnectionConstants.RDP;
                case VNC_PROTOCOL:
                    return VNC;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Tags are separated by comma in Terminals, so every Jump Desktop tag is converted separately.
        /// </summary>
        private static string ConvertTags(JObject entry)
        {
            var tags = entry.GetValue("Tags", StringComparison.OrdinalIgnoreCase) as JArray;
            if (tags == null)
                return string.Empty;

            IEnumerable<string> converted = tags.OfType<JValue>()
                .Select(tag => MRemoteNG.ImportMRemoteNG.ConvertFolderToTag(Convert.ToString(tag.Value, CultureInfo.InvariantCulture) ?? string.Empty))
                .Where(tag => tag.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            return string.Join(",", converted);
        }

        /// <summary>
        /// Gateway user name is used only, when it differs from the computer login.
        /// </summary>
        private static void ImportGateway(FavoriteConfigurationElement favorite, JObject entry, Dictionary<string, JObject> gateways)
        {
            JObject gateway;
            string gatewayId = GetValue(entry, "RDGatewayUniqueId");
            if (string.IsNullOrEmpty(gatewayId) || !gateways.TryGetValue(gatewayId, out gateway))
                return;

            string host = GetValue(gateway, "TcpHostName");
            if (string.IsNullOrEmpty(host))
                return;

            int port = GetInt(gateway, "TcpPort", 0);
            favorite.TsgwHostname = port > 0 && port != 443 ? host + ":" + port.ToString(CultureInfo.InvariantCulture) : host;
            // 1 = always use the gateway
            favorite.TsgwUsageMethod = 1;
            string userName = GetValue(gateway, "Username");
            if (!string.IsNullOrEmpty(userName))
            {
                string domain = GetValue(gateway, "Domain");
                if (string.IsNullOrEmpty(domain))
                    userName = ImportRoyalJson.SplitDomain(userName, out domain);

                favorite.TsgwSeparateLogin = true;
                favorite.TsgwUsername = userName;
                favorite.TsgwDomain = string.IsNullOrEmpty(domain) ? favorite.DomainName : domain;
            }
        }

        private static string GetValue(JObject entry, string name)
        {
            JToken token = entry.GetValue(name, StringComparison.OrdinalIgnoreCase);
            var value = token as JValue;
            if (value == null || value.Value == null)
                return string.Empty;

            return Convert.ToString(value.Value, CultureInfo.InvariantCulture).Trim();
        }

        private static int GetInt(JObject entry, string name, int defaultValue)
        {
            int value;
            return int.TryParse(GetValue(entry, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        private static bool IsTrue(JObject entry, string name)
        {
            return string.Equals(GetValue(entry, name), "True", StringComparison.OrdinalIgnoreCase);
        }
    }
}
