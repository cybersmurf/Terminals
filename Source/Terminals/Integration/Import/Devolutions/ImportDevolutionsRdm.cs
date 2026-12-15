using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Terminals.Common.Connections;
using Terminals.Integration.Import.RoyalTs;

namespace Terminals.Integration.Import.Devolutions
{
    /// <summary>
    /// Imports connections from Devolutions Remote Desktop Manager XML export (".rdm").
    /// Devolutions doesn't publish the schema; the format follows real exports:
    /// "RDMExport/Connections/Connection" (current) or "ArrayOfConnection/Connection" (older).
    /// Element names aren't compared case sensitive. Folder is "Group" with path delimited by "\",
    /// its last folder is imported as tag. Passwords are exported encrypted ("SafePassword") and aren't imported.
    /// User name and domain come from the connection, from referenced credential entry ("CredentialConnectionID")
    /// or from the parent folder, when the connection inherits its credentials.
    /// Export encrypted by master key isn't XML and can't be imported.
    /// </summary>
    internal class ImportDevolutionsRdm : IImport
    {
        internal const string FILE_EXTENSION = ".rdm";

        internal const string PROVIDER_NAME = "Devolutions Remote Desktop Manager";

        /// <summary>
        /// Credential reference meaning "inherit credentials from the parent folder".
        /// </summary>
        internal const string INHERITED_CREDENTIALS = "1310CF82-6FAB-4B7A-9EEA-3E2E451CA2CF";

        private const string VNC = "VNC";
        private const string SSH = "SSH";
        private const string TELNET = "Telnet";

        private static readonly char[] folderSeparators = { '\\', '/' };

        private readonly Dictionary<string, XElement> credentialsById = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, XElement> foldersByPath = new Dictionary<string, XElement>(StringComparer.OrdinalIgnoreCase);

        public string Name { get { return PROVIDER_NAME; } }

        public string KnownExtension { get { return FILE_EXTENSION; } }

        /// <summary>
        /// Number of entries skipped during last import, because their type isn't supported.
        /// </summary>
        internal int SkippedConnections { get; private set; }

        public List<FavoriteConfigurationElement> ImportFavorites(string fileName)
        {
            try
            {
                return this.TryImport(fileName);
            }
            catch (XmlException exception)
            {
                Logging.Error("Unable to import Remote Desktop Manager file, it isn't XML. Export it without master key.", exception);
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to import Remote Desktop Manager file", exception);
            }

            return new List<FavoriteConfigurationElement>();
        }

        private List<FavoriteConfigurationElement> TryImport(string fileName)
        {
            this.SkippedConnections = 0;
            this.credentialsById.Clear();
            this.foldersByPath.Clear();
            XDocument document = LoadDocument(fileName);
            List<XElement> connections = document.Root.Descendants()
                .Where(element => IsName(element, "Connection") && element.Parent != null &&
                                  (IsName(element.Parent, "Connections") || IsName(element.Parent, "ArrayOfConnection")))
                .ToList();
            this.CollectCredentialsAndFolders(connections);

            var imported = new List<FavoriteConfigurationElement>();
            foreach (XElement connection in connections)
            {
                FavoriteConfigurationElement favorite = this.CreateFavorite(connection);
                if (favorite != null)
                    imported.Add(favorite);
            }

            if (this.SkippedConnections > 0)
                Logging.Warn(string.Format("Remote Desktop Manager import skipped {0} entries with unsupported type.", this.SkippedConnections));

            return imported;
        }

        private static XDocument LoadDocument(string fileName)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (XmlReader reader = XmlReader.Create(fileName, settings))
            {
                return XDocument.Load(reader);
            }
        }

        private void CollectCredentialsAndFolders(List<XElement> connections)
        {
            foreach (XElement connection in connections)
            {
                string type = GetValue(connection, "ConnectionType");
                if (IsType(type, "Credential"))
                {
                    string id = NormalizeId(GetValue(connection, "ID"));
                    if (id.Length > 0 && !this.credentialsById.ContainsKey(id))
                        this.credentialsById.Add(id, connection);
                }
                else if (IsType(type, "Group", "25"))
                {
                    string path = NormalizePath(GetValue(connection, "Group"));
                    if (path.Length == 0)
                        path = GetValue(connection, "Name");

                    if (path.Length > 0 && !this.foldersByPath.ContainsKey(path))
                        this.foldersByPath.Add(path, connection);
                }
            }
        }

        private FavoriteConfigurationElement CreateFavorite(XElement connection)
        {
            string type = GetValue(connection, "ConnectionType");
            if (IsType(type, "Group", "25") || IsType(type, "Credential"))
                return null;

            string protocol = ConvertProtocol(type, connection);
            if (protocol == null)
            {
                this.SkippedConnections++;
                return null;
            }

            string host;
            int port;
            ResolveAddress(connection, protocol, out host, out port);
            string name = GetValue(connection, "Name");
            string folder = NormalizePath(GetValue(connection, "Group"));
            var favorite = new FavoriteConfigurationElement();
            favorite.Name = string.IsNullOrEmpty(name) ? host : name;
            favorite.Protocol = protocol;
            favorite.ServerName = host;
            favorite.Port = port;
            favorite.Notes = GetValue(connection, "Description");
            favorite.Tags = MRemoteNG.ImportMRemoteNG.ConvertFolderToTag(LastFolder(folder));
            if (protocol == KnownConnectionConstants.HTTP || protocol == KnownConnectionConstants.HTTPS)
                favorite.Url = ResolveUrl(connection);

            this.ImportCredentials(favorite, connection, protocol, folder);
            return favorite;
        }

        internal static string ConvertProtocol(string type, XElement connection)
        {
            switch (type.ToUpperInvariant())
            {
                case "RDPCONFIGURED":
                case "RDPFILENAME":
                case "1":
                    return KnownConnectionConstants.RDP;
                case "VNC":
                case "4":
                    return VNC;
                case "SSHSHELL":
                case "77":
                    return SSH;
                case "TELNET":
                    return TELNET;
                case "WEBBROWSER":
                    return ResolveUrl(connection).StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                        ? KnownConnectionConstants.HTTP
                        : KnownConnectionConstants.HTTPS;
                default:
                    return null;
            }
        }

        /// <summary>
        /// RDP uses "Url" with optional port, terminal connections "Terminal/Host" and "Terminal/HostPort",
        /// VNC "VNC/Host" and "VNC/Port". "Url" is the fallback for all of them.
        /// </summary>
        private static void ResolveAddress(XElement connection, string protocol, out string host, out int port)
        {
            string url = GetValue(connection, "Url");
            string portValue = string.Empty;
            host = string.Empty;
            if (protocol == SSH || protocol == TELNET)
            {
                XElement terminal = GetElement(connection, "Terminal");
                host = GetValue(terminal, "Host");
                portValue = GetValue(terminal, "HostPort");
            }
            else if (protocol == VNC)
            {
                XElement vnc = GetElement(connection, "VNC");
                host = GetValue(vnc, "Host");
                portValue = GetValue(vnc, "Port");
            }
            else if (protocol == KnownConnectionConstants.HTTP || protocol == KnownConnectionConstants.HTTPS)
            {
                Uri uri;
                if (Uri.TryCreate(ResolveUrl(connection), UriKind.Absolute, out uri))
                {
                    host = uri.Host;
                    port = uri.Port;
                    return;
                }
            }
            else
            {
                portValue = GetValue(GetElement(connection, "RDP"), "Port");
            }

            if (string.IsNullOrEmpty(host))
            {
                string urlPort;
                host = SplitHostPort(url, out urlPort);
                if (string.IsNullOrEmpty(portValue))
                    portValue = urlPort;
            }

            if (!int.TryParse(portValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port <= 0 || port > 65535)
                port = ImportRoyalJson.GetDefaultPort(protocol);
        }

        /// <summary>
        /// Splits "host", "host:port" and "[IPv6]:port". IPv6 address without brackets is returned as host.
        /// </summary>
        internal static string SplitHostPort(string address, out string port)
        {
            port = string.Empty;
            string value = (address ?? string.Empty).Trim();
            if (value.StartsWith("[", StringComparison.Ordinal))
            {
                int end = value.IndexOf(']');
                if (end > 0)
                {
                    if (end + 1 < value.Length && value[end + 1] == ':')
                        port = value.Substring(end + 2);

                    return value.Substring(1, end - 1);
                }
            }

            int separator = value.LastIndexOf(':');
            if (separator > 0 && value.IndexOf(':') == separator)
            {
                port = value.Substring(separator + 1);
                return value.Substring(0, separator);
            }

            return value;
        }

        private static string ResolveUrl(XElement connection)
        {
            string url = GetValue(connection, "WebBrowserUrl");
            return string.IsNullOrEmpty(url) ? GetValue(connection, "Url") : url;
        }

        private void ImportCredentials(FavoriteConfigurationElement favorite, XElement connection, string protocol, string folder)
        {
            XElement settings = protocol == SSH || protocol == TELNET
                ? GetElement(connection, "Terminal")
                : GetElement(connection, protocol == VNC ? "VNC" : "RDP");
            string userName = GetValue(settings, "UserName");
            string domain = GetValue(settings, "Domain");
            if (string.IsNullOrEmpty(userName))
                this.ResolveReferencedCredentials(connection, folder, out userName, out domain);

            if (string.IsNullOrEmpty(domain))
                userName = ImportRoyalJson.SplitDomain(userName, out domain);

            favorite.UserName = userName;
            favorite.DomainName = domain;
        }

        private void ResolveReferencedCredentials(XElement connection, string folder, out string userName, out string domain)
        {
            userName = string.Empty;
            domain = string.Empty;
            string reference = NormalizeId(GetValue(connection, "CredentialConnectionID"));
            if (reference.Length == 0)
                return;

            XElement credentials = string.Equals(reference, INHERITED_CREDENTIALS, StringComparison.OrdinalIgnoreCase)
                ? this.FindFolderCredentials(folder)
                : this.FindCredentialEntry(reference);
            userName = GetValue(credentials, "UserName");
            domain = GetValue(credentials, "Domain");
        }

        private XElement FindCredentialEntry(string id)
        {
            XElement credential;
            if (!this.credentialsById.TryGetValue(id, out credential))
                return null;

            return GetElement(credential, "Credentials");
        }

        /// <summary>
        /// The nearest folder with user name in its details wins.
        /// </summary>
        private XElement FindFolderCredentials(string folder)
        {
            string path = folder;
            while (path.Length > 0)
            {
                XElement folderEntry;
                if (this.foldersByPath.TryGetValue(path, out folderEntry))
                {
                    XElement details = GetElement(folderEntry, "GroupDetails");
                    if (!string.IsNullOrEmpty(GetValue(details, "UserName")))
                        return details;
                }

                int separator = path.LastIndexOfAny(folderSeparators);
                path = separator > 0 ? path.Substring(0, separator) : string.Empty;
            }

            return null;
        }

        private static string NormalizePath(string path)
        {
            string[] folders = path.Split(folderSeparators, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Trim())
                .Where(part => part.Length > 0)
                .ToArray();
            return string.Join("\\", folders);
        }

        private static string LastFolder(string path)
        {
            int separator = path.LastIndexOf('\\');
            return separator >= 0 ? path.Substring(separator + 1) : path;
        }

        private static string NormalizeId(string id)
        {
            return id.Trim().TrimStart('{').TrimEnd('}');
        }

        private static bool IsType(string type, params string[] expected)
        {
            return expected.Any(candidate => string.Equals(type, candidate, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsName(XElement element, string name)
        {
            return string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);
        }

        private static XElement GetElement(XElement parent, string name)
        {
            return parent == null ? null : parent.Elements().FirstOrDefault(element => IsName(element, name));
        }

        private static string GetValue(XElement parent, string name)
        {
            XElement element = GetElement(parent, name);
            return element == null ? string.Empty : element.Value.Trim();
        }
    }
}
