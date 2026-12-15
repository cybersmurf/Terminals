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

        private const string TAGS = "Tags";

        private const int MAX_TAGS = 100;

        /// <summary>
        /// Longer texts aren't valid host names, user names nor identifiers; they are ignored,
        /// so they can't be copied to many connections (e.g. gateway host name).
        /// </summary>
        private const int MAX_VALUE_LENGTH = 1024;

        /// <summary>
        /// Used properties by any letter case, the value is the name stored in the parsed entry.
        /// </summary>
        private static readonly Dictionary<string, string> USED_PROPERTIES = new[]
            {
                "TypeCode", "UniqueId", "ProtocolTypeCode", "TcpHostName", "DisplayName", "TcpPort",
                "Domain", "Username", "UseAllMonitors", "RDGatewayUniqueId", "SshServerUniqueId", TAGS
            }
            .ToDictionary(name => name, name => name, StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Single entry is small JSON, larger archive entries are ignored.
        /// </summary>
        private const long MAX_ENTRY_SIZE = 1024 * 1024;

        // archive with many small entries cant exhaust memory either
        internal const int MAX_ENTRIES = 10000;

        internal const long MAX_TOTAL_SIZE = 64L * 1024 * 1024;

        /// <summary>
        /// Average size of name, extra field and comment of one central directory record.
        /// </summary>
        private const int MAX_DIRECTORY_RECORD = 512;

        private const int END_OF_DIRECTORY_LENGTH = 22;

        private const uint END_OF_DIRECTORY_SIGNATURE = 0x06054b50;

        private const int ZIP64_LOCATOR_LENGTH = 20;

        private const uint ZIP64_LOCATOR_SIGNATURE = 0x07064b50;

        /// <summary>
        /// Fixed part of central directory record, followed by name, extra field and comment.
        /// </summary>
        private const int DIRECTORY_RECORD_LENGTH = 46;

        private const uint DIRECTORY_RECORD_SIGNATURE = 0x02014b50;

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

            if (new FileInfo(fileName).Length > MAX_ENTRY_SIZE)
                throw new InvalidDataException("Jump Desktop file is too large.");

            return new List<JObject> { ParseEntry(File.ReadAllText(fileName)) };
        }

        private static List<JObject> LoadArchive(string fileName)
        {
            return LoadArchive(fileName, MAX_ENTRIES, MAX_TOTAL_SIZE);
        }

        /// <summary>
        /// The size of the central directory is checked before the archive is opened, because ZipArchive
        /// loads all entries of the directory. Every decompressed byte counts to the total size,
        /// also of skipped entries, and no entry is read beyond the remaining size.
        /// </summary>
        internal static List<JObject> LoadArchive(string fileName, int maxEntries, long maxTotalSize)
        {
            var entries = new List<JObject>();
            using (FileStream file = File.OpenRead(fileName))
            {
                if (!IsDirectoryAllowed(file, maxEntries))
                {
                    Logging.Warn("Jump Desktop import refused the archive, it contains too many entries.");
                    return entries;
                }

                file.Position = 0;
                using (var archive = new ZipArchive(file, ZipArchiveMode.Read, true))
                {
                    long remaining = maxTotalSize;
                    int examined = 0;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (++examined > maxEntries)
                            break;

                        if (!entry.FullName.EndsWith(FILE_EXTENSION, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (entry.Length > MAX_ENTRY_SIZE)
                        {
                            Logging.Warn("Jump Desktop import skipped too large entry " + entry.FullName);
                            continue;
                        }

                        // the size in the archive header may lie, the data are read up to the limit only
                        long read;
                        byte[] content = ReadLimited(entry, Math.Min(MAX_ENTRY_SIZE, remaining), out read);
                        remaining -= read;
                        if (content == null)
                        {
                            if (remaining <= 0)
                            {
                                Logging.Warn("Jump Desktop import stopped, the archive contains too much data.");
                                break;
                            }

                            Logging.Warn("Jump Desktop import skipped too large entry " + entry.FullName);
                            continue;
                        }

                        AddEntry(entries, entry.FullName, content);
                    }
                }
            }

            return entries;
        }

        private static void AddEntry(List<JObject> entries, string entryName, byte[] content)
        {
            try
            {
                // the reader removes byte order mark
                using (var reader = new StreamReader(new MemoryStream(content), Encoding.UTF8))
                    entries.Add(ParseEntry(reader.ReadToEnd()));
            }
            catch (JsonException exception)
            {
                Logging.Warn("Jump Desktop import skipped invalid entry " + entryName + ": " + exception.Message);
            }
        }

        /// <summary>
        /// Checks the real records of the central directory, the same way ZipArchive reads them:
        /// from the directory offset while the record signature matches. Declared count and size
        /// in the end record aren't trusted. Refused are archives without end record in the last 64 KB,
        /// split archives and ZIP64 archives; Jump Desktop doesn't create them.
        /// </summary>
        internal static bool IsDirectoryAllowed(Stream file, int maxEntries)
        {
            int tailLength = (int)Math.Min(file.Length, END_OF_DIRECTORY_LENGTH + ushort.MaxValue);
            long tailStart = file.Length - tailLength;
            byte[] tail = ReadAt(file, tailStart, tailLength);
            if (tail == null)
                return false;

            for (int index = tailLength - END_OF_DIRECTORY_LENGTH; index >= 0; index--)
            {
                if (BitConverter.ToUInt32(tail, index) != END_OF_DIRECTORY_SIGNATURE)
                    continue;

                int disk = BitConverter.ToUInt16(tail, index + 4);
                int directoryDisk = BitConverter.ToUInt16(tail, index + 6);
                int diskEntries = BitConverter.ToUInt16(tail, index + 8);
                int entries = BitConverter.ToUInt16(tail, index + 10);
                uint directorySize = BitConverter.ToUInt32(tail, index + 12);
                uint directoryOffset = BitConverter.ToUInt32(tail, index + 16);
                if (disk != 0 || directoryDisk != 0 || diskEntries != entries || entries == ushort.MaxValue ||
                    directorySize == uint.MaxValue || directoryOffset == uint.MaxValue || HasZip64Locator(file, tailStart + index))
                    return false;

                return IsDirectorySmall(file, directoryOffset, maxEntries);
            }

            return false;
        }

        private static bool HasZip64Locator(Stream file, long endOfDirectoryPosition)
        {
            byte[] locator = ReadAt(file, endOfDirectoryPosition - ZIP64_LOCATOR_LENGTH, ZIP64_LOCATOR_LENGTH);
            return locator != null && BitConverter.ToUInt32(locator, 0) == ZIP64_LOCATOR_SIGNATURE;
        }

        /// <summary>
        /// Limits both the number of records and the size of their names, extra fields and comments,
        /// which ZipArchive keeps in memory.
        /// </summary>
        private static bool IsDirectorySmall(Stream file, long offset, int maxEntries)
        {
            long maxVariableBytes = (long)maxEntries * MAX_DIRECTORY_RECORD;
            long variableBytes = 0;
            int count = 0;
            while (true)
            {
                byte[] header = ReadAt(file, offset, DIRECTORY_RECORD_LENGTH);
                if (header == null || BitConverter.ToUInt32(header, 0) != DIRECTORY_RECORD_SIGNATURE)
                    return true;

                count++;
                int variableLength = BitConverter.ToUInt16(header, 28) + BitConverter.ToUInt16(header, 30) + BitConverter.ToUInt16(header, 32);
                variableBytes += variableLength;
                if (count > maxEntries || variableBytes > maxVariableBytes)
                    return false;

                offset += DIRECTORY_RECORD_LENGTH + variableLength;
            }
        }

        /// <summary>
        /// Returns null, if the stream doesn't contain the whole requested part.
        /// </summary>
        private static byte[] ReadAt(Stream file, long position, int length)
        {
            if (position < 0 || position + length > file.Length)
                return null;

            var buffer = new byte[length];
            file.Position = position;
            int offset = 0;
            while (offset < length)
            {
                int read = file.Read(buffer, offset, length - offset);
                if (read <= 0)
                    return null;

                offset += read;
            }

            return buffer;
        }

        /// <summary>
        /// Returns null, if the entry is longer than the limit; reads at most one byte more than the limit.
        /// </summary>
        private static byte[] ReadLimited(ZipArchiveEntry entry, long limit, out long read)
        {
            read = 0;
            using (Stream stream = entry.Open())
            using (var content = new MemoryStream())
            {
                var buffer = new byte[16 * 1024];
                while (true)
                {
                    int count = (int)Math.Min(buffer.Length, limit + 1 - read);
                    int part = stream.Read(buffer, 0, count);
                    if (part <= 0)
                        return content.ToArray();

                    read += part;
                    if (read > limit)
                        return null;

                    content.Write(buffer, 0, part);
                }
            }
        }

        /// <summary>
        /// Examples in Jump Desktop documentation contain trailing commas, Json.NET accepts them.
        /// Only the properties used by the import are kept, other values are skipped without creating
        /// objects, so a large archive can't fill the memory by deeply nested or long JSON arrays.
        /// </summary>
        internal static JObject ParseEntry(string json)
        {
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
                    throw new JsonReaderException("Jump Desktop entry has to be JSON object.");

                var entry = new JObject();
                while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
                {
                    string name;
                    bool used = USED_PROPERTIES.TryGetValue((string)reader.Value, out name);
                    if (!reader.Read())
                        break;

                    if (!used)
                    {
                        reader.Skip();
                        continue;
                    }

                    // the last value wins like in Json.NET, not supported value removes the previous one
                    JToken value = name == TAGS ? ReadTags(reader) : ReadScalar(reader);
                    if (value != null)
                        entry[name] = value;
                    else
                        entry.Remove(name);
                }

                if (reader.TokenType != JsonToken.EndObject)
                    throw new JsonReaderException("Jump Desktop entry isn't complete JSON object.");

                return entry;
            }
        }

        private static JToken ReadScalar(JsonTextReader reader)
        {
            if (reader.TokenType == JsonToken.StartObject || reader.TokenType == JsonToken.StartArray)
            {
                reader.Skip();
                return null;
            }

            var text = reader.Value as string;
            if (text != null && text.Length > MAX_VALUE_LENGTH)
                return null;

            return new JValue(reader.Value);
        }

        private static JToken ReadTags(JsonTextReader reader)
        {
            if (reader.TokenType != JsonToken.StartArray)
                return ReadScalar(reader) == null ? null : new JArray();

            // empty and repeated tags don't count to the limit
            var tags = new JArray();
            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                if (reader.TokenType == JsonToken.StartObject || reader.TokenType == JsonToken.StartArray)
                {
                    reader.Skip();
                    continue;
                }

                string tag = Convert.ToString(reader.Value, CultureInfo.InvariantCulture);
                if (tags.Count < MAX_TAGS && !string.IsNullOrWhiteSpace(tag) && tag.Length <= MAX_VALUE_LENGTH && known.Add(tag.Trim()))
                    tags.Add(new JValue(tag));
            }

            return tags;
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
            var tags = entry.GetValue(TAGS, StringComparison.OrdinalIgnoreCase) as JArray;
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
