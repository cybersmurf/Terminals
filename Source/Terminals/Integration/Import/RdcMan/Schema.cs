using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Terminals.Common.Connections;

namespace Terminals.Integration.Import.RdcMan
{
    /// <summary>
    /// All constants and element resolution extension methods for RdcMan xml structure.
    /// Supports schema version 1 (RDCMan 2.2) and schema version 3 (RDCMan 2.7 and newer, Sysinternals).
    /// Schema 1 keeps all settings of a group in "group/properties", but the server values directly in "server".
    /// Schema 3 keeps name, display name and comment in "properties" and settings directly in the node.
    /// Schema 3 stores enumerations by name ("Remote"), schema 1 by number ("1").
    /// </summary>
    internal static class Schema
    {
        private const string VERSION = "version";
        private const string SCHEMA_VERSION = "schemaVersion";
        private const string FILE = "file";
        private const string SERVER = "server";
        private const string GROUP = "group";
        private const string PROPERTIES = "properties";
        private const string DISPLAYNAME = "displayName";
        private const string NAME = "name";
        private const string COMMENT = "comment";
        private const string LOGON_CREDENTIALS = "logonCredentials";
        private const string CONNECTION_SETTINGS = "connectionSettings";
        private const string GATEWAY_SETTINGS = "gatewaySettings";
        private const string REMOTE_DESKTOP = "remoteDesktop";
        private const string LOCAL_RESOURCES = "localResources";
        private const string INHERITS = "inherit";
        private const string FROMPARENT = "FromParent";
        private const string CONNECT_TO_CONSOLE = "connectToConsole";
        private const string PROFILE_NAME = "profileName";
        private const string CUSTOM_PROFILE = "Custom";
        private const string CREDENTIALS_PROFILES = "credentialsProfiles";
        private const string CREDENTIALS_PROFILE = "credentialsProfile";

        internal const string DEFAULT_SIZE = "1024 x 768";

        internal static IEnumerable<XElement> GetGroupElements(this XElement currenElement)
        {
            return currenElement.Elements(GROUP);
        }

        internal static IEnumerable<XElement> GetServerElements(this XElement currenElement)
        {
            return currenElement.Elements(SERVER);
        }

        internal static XElement GetVersionElement(this XElement currenElement)
        {
            return currenElement.ResolveChildElement(VERSION);
        }

        internal static string GetSchemaVersion(this XElement rootElement)
        {
            XAttribute attribute = rootElement.Attribute(SCHEMA_VERSION);
            return attribute != null ? attribute.Value : string.Empty;
        }

        internal static XElement GetFileElement(this XElement currenElement)
        {
            return currenElement.ResolveChildElement(FILE);
        }

        internal static string GetDisplayName(this XElement nodeElement)
        {
            return nodeElement.GetNodeValue(DISPLAYNAME);
        }

        internal static string GetName(this XElement nodeElement)
        {
            return nodeElement.GetNodeValue(NAME);
        }

        internal static string GetComment(this XElement nodeElement)
        {
            return nodeElement.GetNodeValue(COMMENT);
        }

        internal static XElement GetLogonCredentialsElement(this XElement nodeElement)
        {
            return nodeElement.GetSettingsElement(LOGON_CREDENTIALS);
        }

        internal static XElement GetConnectionSettingsElement(this XElement nodeElement)
        {
            return nodeElement.GetSettingsElement(CONNECTION_SETTINGS);
        }

        internal static XElement GetGatewaySettingsElement(this XElement nodeElement)
        {
            return nodeElement.GetSettingsElement(GATEWAY_SETTINGS);
        }

        internal static XElement GetRemoteDesktopElement(this XElement nodeElement)
        {
            return nodeElement.GetSettingsElement(REMOTE_DESKTOP);
        }

        internal static XElement GetLocalResourcesElement(this XElement nodeElement)
        {
            return nodeElement.GetSettingsElement(LOCAL_RESOURCES);
        }

        /// <summary>
        /// Name, display name and comment: in "properties" (groups in both schemas, servers in schema 3),
        /// or directly in the node (servers in schema 1).
        /// </summary>
        private static string GetNodeValue(this XElement nodeElement, string elementName)
        {
            XElement properties = nodeElement.Element(PROPERTIES);
            XElement found = properties != null ? properties.Element(elementName) : null;
            if (found == null)
                found = nodeElement.Element(elementName);

            return found != null ? found.Value : string.Empty;
        }

        /// <summary>
        /// Settings: directly in the node (servers in both schemas, groups in schema 3),
        /// or in "properties" (file and groups in schema 1).
        /// </summary>
        private static XElement GetSettingsElement(this XElement nodeElement, string elementName)
        {
            XElement found = nodeElement.Element(elementName);
            if (found != null)
                return found;

            XElement properties = nodeElement.Element(PROPERTIES);
            if (properties != null)
                found = properties.Element(elementName);

            return found ?? CreateDummy();
        }

        private static XElement ResolveChildElement(this XElement currenElement, string elementName)
        {
            return currenElement.Element(elementName) ?? CreateDummy();
        }

        private static XElement CreateDummy()
        {
            return new XElement("Dummmy");
        }

        private static string GetChildValue(this XElement currenElement, string elementName)
        {
            XElement element = currenElement.Element(elementName);
            return element != null ? element.Value.Trim() : string.Empty;
        }

        internal static bool Inherits(this XElement currentElement)
        {
            XAttribute inheritAttribute = currentElement.Attribute(INHERITS);
            return inheritAttribute == null || inheritAttribute.Value == FROMPARENT;
        }

        internal static bool GetConnectToConsole(this XElement currenElement)
        {
            return currenElement.GetBoolean(CONNECT_TO_CONSOLE, false);
        }

        internal static string GetWorkingDir(this XElement currenElement)
        {
            return currenElement.GetChildValue("workingDir");
        }

        internal static string GetStartProgram(this XElement currenElement)
        {
            return currenElement.GetChildValue("startProgram");
        }

        internal static int GetPort(this XElement currenElement)
        {
            return currenElement.GetInteger("port", KnownConnectionConstants.RDPPort);
        }

        internal static string GetLoadBalanceInfo(this XElement currenElement)
        {
            return currenElement.GetChildValue("loadBalanceInfo");
        }

        internal static string GetUserName(this XElement currenElement)
        {
            return currenElement.ResolveCredentialsElement().GetChildValue("userName");
        }

        internal static string GetDomain(this XElement currenElement)
        {
            return currenElement.ResolveCredentialsElement().GetChildValue("domain");
        }

        /// <summary>
        /// Schema 1 can store the password as clear text. Otherwise it is protected by DPAPI
        /// of the user (or machine), who saved the file, so it can be decrypted only on the same account.
        /// Returns empty string, if the password can't be decrypted.
        /// </summary>
        internal static string GetPassword(this XElement currenElement)
        {
            XElement element = currenElement.ResolveCredentialsElement().Element("password");
            if (element == null || string.IsNullOrEmpty(element.Value))
                return string.Empty;

            return element.IsClearText() ? element.Value : DecryptPassword(element.Value);
        }

        private static bool IsClearText(this XElement currenElement)
        {
            var attribute = currenElement.Attribute("storeAsClearText");
            return attribute != null && ParseBoolean(attribute.Value, false);
        }

        internal static string DecryptPassword(string encrypted)
        {
            try
            {
                byte[] cipherText = Convert.FromBase64String(encrypted.Trim());
                byte[] plainText = ProtectedData.Unprotect(cipherText, null, DataProtectionScope.CurrentUser);
                return Encoding.Unicode.GetString(plainText).TrimEnd('\0');
            }
            catch (FormatException)
            {
                return string.Empty;
            }
            catch (CryptographicException exception)
            {
                Logging.Info("Unable to decrypt RdcMan password, it was saved by other user or computer: " + exception.Message);
                return string.Empty;
            }
        }

        /// <summary>
        /// Schema 3 credentials may point to a profile stored in the file ("credentialsProfiles").
        /// Profiles stored in RDCMan settings of the user (Global scope) aren't available.
        /// </summary>
        private static XElement ResolveCredentialsElement(this XElement credentialsElement)
        {
            string profileName = credentialsElement.GetChildValue(PROFILE_NAME);
            if (string.IsNullOrEmpty(profileName) || profileName == CUSTOM_PROFILE)
                return credentialsElement;

            XElement file = credentialsElement.AncestorsAndSelf(FILE).FirstOrDefault();
            XElement profiles = file != null ? file.Element(CREDENTIALS_PROFILES) : null;
            if (profiles == null)
                return credentialsElement;

            XElement profile = profiles.Elements(CREDENTIALS_PROFILE)
                .FirstOrDefault(candidate => candidate.GetChildValue(PROFILE_NAME) == profileName);
            return profile ?? credentialsElement;
        }

        internal static bool IsEnabled(this XElement currenElement)
        {
            return currenElement.GetBoolean("enabled", false);
        }

        internal static string GetTsGwHostName(this XElement currenElement)
        {
            return currenElement.GetChildValue("hostName");
        }

        /// <summary>
        /// values: 0 or NTLM = ask for password, 1 or SmartCard, 4 or Any = select later.
        /// The same values as our TsgwCredsSource.
        /// </summary>
        internal static int GetLogonMethod(this XElement currenElement)
        {
            string value = currenElement.GetChildValue("logonMethod");
            return ParseEnumeration(value, 0, "NTLM", "SmartCard", null, null, "Any");
        }

        internal static bool GetLocalBypass(this XElement currenElement)
        {
            return currenElement.GetBoolean("localBypass", false);
        }

        /// <summary>
        /// Schema 1 uses "credSharing", newer files may use "credentialSharing".
        /// </summary>
        internal static bool GetCredentialSharing(this XElement currenElement)
        {
            return currenElement.GetBoolean("credSharing", false) ||
                   currenElement.GetBoolean("credentialSharing", false);
        }

        /// <summary>
        /// Gets all possible sizes as two numbers delimetd by "x" and spaces, eg. "1024 x 576".
        /// If custom is selected, the numbers dont have to fit to our enum values.
        /// </summary>
        internal static string GetSize(this XElement currenElement)
        {
            string size = currenElement.GetChildValue("size");
            return string.IsNullOrEmpty(size) ? DEFAULT_SIZE : size;
        }

        internal static bool GetSameSizeAsClientArea(this XElement currenElement)
        {
            return currenElement.GetBoolean("sameSizeAsClientArea", false);
        }

        internal static bool GetFullScreen(this XElement currenElement)
        {
            return currenElement.GetBoolean("fullScreen", false);
        }

        /// <summary>
        /// Possible values 8,15,16,24,32
        /// </summary>
        internal static int GetColorDepth(this XElement currenElement)
        {
            return currenElement.GetInteger("colorDepth", 16);
        }

        /// <summary>
        /// values: 0 or Client, 1 or Remote, 2 or NoSound. Compatible with our RemoteSounds.
        /// </summary>
        internal static int GetAudioRedirection(this XElement currenElement)
        {
            string value = currenElement.GetChildValue("audioRedirection");
            return ParseEnumeration(value, 0, "Client", "Remote", "NoSound");
        }

        /// <summary>
        /// values: 0 or Client (local), 1 or Remote, 2 or FullScreenClient (in full screen only)
        /// </summary>
        internal static int GetKeyboardHook(this XElement currenElement)
        {
            string value = currenElement.GetChildValue("keyboardHook");
            return ParseEnumeration(value, 2, "Client", "Remote", "FullScreenClient");
        }

        internal static bool GetRedirectClipboard(this XElement currenElement)
        {
            return currenElement.GetBoolean("redirectClipboard", true);
        }

        internal static bool GetRedirectPorts(this XElement currenElement)
        {
            return currenElement.GetBoolean("redirectPorts", false);
        }

        internal static bool GetRedirectPrinters(this XElement currenElement)
        {
            return currenElement.GetBoolean("redirectPrinters", false);
        }

        internal static bool GetRedirectSmartCards(this XElement currenElement)
        {
            return currenElement.GetBoolean("redirectSmartCards", false);
        }

        internal static bool GetRedirectDrives(this XElement currenElement)
        {
            return currenElement.GetBoolean("redirectDrives", false);
        }

        /// <summary>
        /// Schema 3 only, drive roots like "C:\". Empty, if all drives are redirected.
        /// </summary>
        internal static List<string> GetRedirectDrivesList(this XElement currenElement)
        {
            XElement list = currenElement.Element("redirectDrivesList");
            if (list == null)
                return new List<string>();

            return list.Elements("item")
                .Select(item => item.Value.Trim().TrimEnd('\\'))
                .Where(drive => !string.IsNullOrEmpty(drive))
                .ToList();
        }

        private static bool GetBoolean(this XElement currenElement, string elementName, bool defaultValue)
        {
            string value = currenElement.GetChildValue(elementName);
            return ParseBoolean(value, defaultValue);
        }

        private static bool ParseBoolean(string value, bool defaultValue)
        {
            bool parsed;
            return bool.TryParse(value, out parsed) ? parsed : defaultValue;
        }

        private static int GetInteger(this XElement currenElement, string elementName, int defaultValue)
        {
            string value = currenElement.GetChildValue(elementName);
            int parsed;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : defaultValue;
        }

        /// <summary>
        /// Resolves number (schema 1) or name (schema 3). Index of the name is its number.
        /// </summary>
        internal static int ParseEnumeration(string value, int defaultValue, params string[] names)
        {
            int parsed;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;

            for (int index = 0; index < names.Length; index++)
            {
                if (string.Equals(names[index], value, StringComparison.OrdinalIgnoreCase))
                    return index;
            }

            return defaultValue;
        }
    }
}
