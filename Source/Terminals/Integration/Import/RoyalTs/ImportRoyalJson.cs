using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terminals.Common.Connections;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.Integration.Import.RoyalTs
{
    /// <summary>
    /// Imports Royal TS connections from RoyalJSON (rJSON) document, the documented format of Royal TS
    /// dynamic folders and ".rjson" documents. The native ".rtsz" document format isn't documented.
    /// Root is an object with "Objects" array. Every object has "Type" and "Name", property names aren't case sensitive.
    /// Folders nest objects in "Objects", or objects define "Path" (folders delimited by "/" or "\"),
    /// which takes precedence. Nearest folder is imported as tag.
    /// Credentials are referenced by "CredentialID" or "CredentialName", or inherited from folder by "CredentialsFromParent".
    /// Connection types not supported by Terminals are skipped.
    /// </summary>
    internal class ImportRoyalJson : IImport
    {
        internal const string FILE_EXTENSION = ".rjson";

        internal const string PROVIDER_NAME = "Royal TS RoyalJSON document";

        private const string OBJECTS = "Objects";
        private const string FOLDER = "Folder";
        private const string CREDENTIAL = "Credential";

        private const string VNC = "VNC";
        private const string SSH = "SSH";
        private const string TELNET = "Telnet";

        private static readonly char[] pathSeparators = { '/', '\\' };

        private readonly IPersistence persistence;

        private readonly Dictionary<string, JObject> credentialsById = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, JObject> credentialsByName = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);

        public ImportRoyalJson(IPersistence persistence)
        {
            this.persistence = persistence;
        }

        public string Name { get { return PROVIDER_NAME; } }

        public string KnownExtension { get { return FILE_EXTENSION; } }

        /// <summary>
        /// Number of objects skipped during last import, because their type isn't supported.
        /// </summary>
        internal int SkippedConnections { get; private set; }

        public List<FavoriteConfigurationElement> ImportFavorites(string fileName)
        {
            try
            {
                return this.TryImport(fileName);
            }
            catch (Exception exception)
            {
                Logging.Error("Unable to import Royal TS RoyalJSON file", exception);
                return new List<FavoriteConfigurationElement>();
            }
        }

        private List<FavoriteConfigurationElement> TryImport(string fileName)
        {
            this.SkippedConnections = 0;
            this.credentialsById.Clear();
            this.credentialsByName.Clear();
            JObject root = LoadDocument(fileName);
            JArray objects = GetObjects(root);
            this.CollectCredentials(objects);

            var imported = new List<FavoriteConfigurationElement>();
            this.ImportObjects(objects, string.Empty, null, imported);
            if (this.SkippedConnections > 0)
                Logging.Warn(string.Format("Royal TS import skipped {0} objects with unsupported type.", this.SkippedConnections));

            return imported;
        }

        private static JObject LoadDocument(string fileName)
        {
            using (var reader = new JsonTextReader(File.OpenText(fileName)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                JToken token = JToken.ReadFrom(reader);
                var root = token as JObject;
                if (root == null)
                    throw new InvalidDataException("RoyalJSON root has to be an object.");

                return root;
            }
        }

        private static JArray GetObjects(JObject parent)
        {
            return parent.GetValue(OBJECTS, StringComparison.OrdinalIgnoreCase) as JArray ?? new JArray();
        }

        private void CollectCredentials(JArray objects)
        {
            foreach (JObject item in objects.OfType<JObject>())
            {
                if (IsType(item, CREDENTIAL))
                {
                    AddCredential(this.credentialsById, GetValue(item, "ID"), item);
                    AddCredential(this.credentialsByName, GetValue(item, "Name"), item);
                }

                this.CollectCredentials(GetObjects(item));
            }
        }

        private static void AddCredential(Dictionary<string, JObject> credentials, string key, JObject credential)
        {
            if (!string.IsNullOrEmpty(key) && !credentials.ContainsKey(key))
                credentials.Add(key, credential);
        }

        /// <param name="objects">Objects to import</param>
        /// <param name="folder">Nearest folder name used as tag</param>
        /// <param name="parentCredential">Credential of the folder, used by objects with CredentialsFromParent</param>
        /// <param name="imported">Collection to fill</param>
        private void ImportObjects(JArray objects, string folder, JObject parentCredential, List<FavoriteConfigurationElement> imported)
        {
            foreach (JObject item in objects.OfType<JObject>())
            {
                string itemFolder = ResolveFolder(item, folder);
                if (IsType(item, FOLDER))
                {
                    JObject folderCredential = this.ResolveCredential(item, parentCredential);
                    string folderName = GetValue(item, "Name");
                    string childFolder = string.IsNullOrEmpty(folderName) ? itemFolder : folderName;
                    this.ImportObjects(GetObjects(item), childFolder, folderCredential, imported);
                    continue;
                }

                if (IsType(item, CREDENTIAL))
                    continue;

                FavoriteConfigurationElement favorite = this.CreateFavorite(item, itemFolder, parentCredential);
                if (favorite != null)
                    imported.Add(favorite);
            }
        }

        /// <summary>
        /// Path takes precedence over folder nesting, the last folder of the path is used.
        /// </summary>
        internal static string ResolveFolder(JObject item, string currentFolder)
        {
            string path = GetValue(item, "Path");
            if (string.IsNullOrWhiteSpace(path))
                return currentFolder;

            string[] folders = path.Split(pathSeparators, StringSplitOptions.RemoveEmptyEntries);
            return folders.Length > 0 ? folders[folders.Length - 1].Trim() : string.Empty;
        }

        private JObject ResolveCredential(JObject item, JObject parentCredential)
        {
            if (IsTrue(GetValue(item, "CredentialsFromParent")))
                return parentCredential;

            JObject credential;
            string credentialId = GetValue(item, "CredentialID");
            if (!string.IsNullOrEmpty(credentialId) && this.credentialsById.TryGetValue(credentialId, out credential))
                return credential;

            string credentialName = GetValue(item, "CredentialName");
            if (!string.IsNullOrEmpty(credentialName) && this.credentialsByName.TryGetValue(credentialName, out credential))
                return credential;

            return null;
        }

        private FavoriteConfigurationElement CreateFavorite(JObject item, string folder, JObject parentCredential)
        {
            string protocol = ConvertProtocol(item);
            if (protocol == null)
            {
                this.SkippedConnections++;
                return null;
            }

            string computerName = GetValue(item, "ComputerName");
            if (string.IsNullOrEmpty(computerName))
                computerName = GetValue(item, "URL");

            string name = GetValue(item, "Name");
            var favorite = new FavoriteConfigurationElement();
            favorite.Name = string.IsNullOrEmpty(name) ? computerName : name;
            favorite.Protocol = protocol;
            favorite.ServerName = computerName;
            favorite.Port = ResolvePort(item, protocol);
            favorite.Notes = ResolveNotes(item);
            favorite.Tags = MRemoteNG.ImportMRemoteNG.ConvertFolderToTag(folder);

            if (protocol == KnownConnectionConstants.RDP)
                favorite.ConnectToConsole = IsTrue(GetValue(item, "ConsoleSession"));

            if (protocol == KnownConnectionConstants.HTTP || protocol == KnownConnectionConstants.HTTPS)
                ImportWeb(favorite);

            this.ImportCredentials(favorite, item, parentCredential);
            return favorite;
        }

        internal static string ConvertProtocol(JObject item)
        {
            string type = GetValue(item, "Type");
            switch (type.ToUpperInvariant())
            {
                case "REMOTEDESKTOPCONNECTION":
                    return KnownConnectionConstants.RDP;
                case "VNCCONNECTION":
                    return VNC;
                case "WEBCONNECTION":
                    return ResolveWebProtocol(item);
                case "TERMINALCONNECTION":
                    return ConvertTerminalType(GetValue(item, "TerminalConnectionType"));
                default:
                    return null;
            }
        }

        /// <summary>
        /// SSH is the default terminal connection type in Royal TS.
        /// Serial port and custom terminal aren't supported.
        /// </summary>
        private static string ConvertTerminalType(string terminalType)
        {
            switch (terminalType.ToUpperInvariant())
            {
                case "":
                case "SSH":
                    return SSH;
                case "TELNET":
                    return TELNET;
                default:
                    return null;
            }
        }

        private static string ResolveWebProtocol(JObject item)
        {
            string url = GetValue(item, "URL");
            if (string.IsNullOrEmpty(url))
                url = GetValue(item, "ComputerName");

            return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                ? KnownConnectionConstants.HTTP
                : KnownConnectionConstants.HTTPS;
        }

        private static int ResolvePort(JObject item, string protocol)
        {
            int port;
            string value = GetValue(item, "Port");
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port > 0)
                return port;

            return GetDefaultPort(protocol);
        }

        internal static int GetDefaultPort(string protocol)
        {
            switch (protocol)
            {
                case SSH: return 22;
                case TELNET: return 23;
                case VNC: return 5900;
                case KnownConnectionConstants.HTTP: return KnownConnectionConstants.HTTPPort;
                case KnownConnectionConstants.HTTPS: return 443;
                default: return KnownConnectionConstants.RDPPort;
            }
        }

        private static string ResolveNotes(JObject item)
        {
            string description = GetValue(item, "Description");
            return string.IsNullOrEmpty(description) ? GetValue(item, "Notes") : description;
        }

        private static void ImportWeb(FavoriteConfigurationElement favorite)
        {
            string address = favorite.ServerName;
            Uri uri;
            if (address.Contains("://") && Uri.TryCreate(address, UriKind.Absolute, out uri))
            {
                favorite.Url = uri.AbsoluteUri;
                favorite.ServerName = uri.Host;
                favorite.Port = uri.Port;
                return;
            }

            string scheme = favorite.Protocol.ToLowerInvariant();
            favorite.Url = string.Format(CultureInfo.InvariantCulture, "{0}://{1}:{2}/", scheme, address, favorite.Port);
        }

        /// <summary>
        /// Credentials set directly on the connection win over the referenced credential object.
        /// User name may contain the domain as "DOMAIN\user".
        /// </summary>
        private void ImportCredentials(FavoriteConfigurationElement favorite, JObject item, JObject parentCredential)
        {
            string userName = GetValue(item, "Username");
            string password = GetValue(item, "Password");
            if (string.IsNullOrEmpty(userName))
            {
                JObject credential = this.ResolveCredential(item, parentCredential);
                if (credential != null)
                {
                    userName = GetValue(credential, "Username");
                    password = GetValue(credential, "Password");
                }
            }

            string domain;
            favorite.UserName = SplitDomain(userName, out domain);
            favorite.DomainName = domain;
            if (!string.IsNullOrEmpty(password))
            {
                var security = new FavoriteConfigurationSecurity(this.persistence, favorite);
                security.Password = password;
            }
        }

        internal static string SplitDomain(string userName, out string domain)
        {
            int separator = userName.IndexOf('\\');
            if (separator > 0)
            {
                domain = userName.Substring(0, separator);
                return userName.Substring(separator + 1);
            }

            domain = string.Empty;
            return userName;
        }

        private static bool IsType(JObject item, string type)
        {
            return string.Equals(GetValue(item, "Type"), type, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetValue(JObject item, string name)
        {
            JToken token = item.GetValue(name, StringComparison.OrdinalIgnoreCase);
            if (token == null || token.Type == JTokenType.Null || token.Type == JTokenType.Object || token.Type == JTokenType.Array)
                return string.Empty;

            return Convert.ToString(((JValue)token).Value, CultureInfo.InvariantCulture).Trim();
        }

        private static bool IsTrue(string value)
        {
            return string.Equals(value, "True", StringComparison.OrdinalIgnoreCase);
        }
    }
}
