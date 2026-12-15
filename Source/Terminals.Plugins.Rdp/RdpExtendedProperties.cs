using System;
using System.Collections.Generic;
using Terminals.Data;

namespace Terminals.Connections
{
    /// <summary>
    /// Options of newer Remote Desktop clients assigned through IMsRdpExtendedSettings before the connection starts.
    /// </summary>
    internal static class RdpExtendedProperties
    {
        /// <summary>
        /// Monitor identifiers where to show the session, the first one is primary (selectedmonitors in rdp files).
        /// </summary>
        internal const string SELECTED_MONITORS = "SelectedMonitors";

        /// <summary>
        /// Sign in by Microsoft Entra ID account (enablerdsaadauth in rdp files).
        /// </summary>
        internal const string ENABLE_RDS_AAD_AUTH = "EnableRdsAadAuth";

        /// <summary>
        /// Remote Credential Guard, the signed-in account is used and its credentials aren't sent.
        /// </summary>
        internal const string REDIRECTED_AUTHENTICATION = "RedirectedAuthentication";

        /// <summary>
        /// Restricted Admin mode, credentials aren't delegated to the remote computer.
        /// </summary>
        internal const string RESTRICTED_LOGON = "RestrictedLogon";

        /// <summary>
        /// Kerberos Key Distribution Center proxy (kdcproxyname in rdp files).
        /// </summary>
        internal const string KDC_PROXY_NAME = "KDCProxyName";

        /// <summary>
        /// Audio capture device redirected to the session, "default" or "none" (audiocapturemode in rdp files).
        /// </summary>
        internal const string AUDIO_CAPTURE_DEVICE = "AudioCaptureDevice";

        /// <summary>
        /// Location of this computer used in the session (redirectlocation in rdp files).
        /// </summary>
        internal const string ENABLE_LOCATION_REDIRECTION = "EnableLocationRedirection";

        /// <summary>
        /// Hardware assisted graphics decoding.
        /// </summary>
        internal const string ENABLE_HARDWARE_MODE = "EnableHardwareMode";

        internal const string DEFAULT_AUDIO_CAPTURE_DEVICE = "default";

        internal const string NO_AUDIO_CAPTURE_DEVICE = "none";

        private static readonly char[] MONITOR_SEPARATORS = { ',', ';', ' ' };

        /// <summary>
        /// Returns extended properties of security, redirection and graphics options in order they have to be assigned.
        /// Options which are switched off aren't assigned, except microphone, which is switched off explicitly.
        /// </summary>
        internal static List<KeyValuePair<string, object>> GetSessionProperties(RdpOptions options)
        {
            var properties = new List<KeyValuePair<string, object>>();
            RdpSecurityOptions security = options.Security;
            if (security.RemoteCredentialGuard)
                properties.Add(new KeyValuePair<string, object>(REDIRECTED_AUTHENTICATION, true));
            else if (security.RestrictedAdmin)
                properties.Add(new KeyValuePair<string, object>(RESTRICTED_LOGON, true));

            string kdcProxyName = security.KdcProxyName == null ? string.Empty : security.KdcProxyName.Trim();
            if (kdcProxyName.Length > 0)
                properties.Add(new KeyValuePair<string, object>(KDC_PROXY_NAME, kdcProxyName));

            string captureDevice = options.Redirect.Microphone ? DEFAULT_AUDIO_CAPTURE_DEVICE : NO_AUDIO_CAPTURE_DEVICE;
            properties.Add(new KeyValuePair<string, object>(AUDIO_CAPTURE_DEVICE, captureDevice));

            if (options.Redirect.Location)
                properties.Add(new KeyValuePair<string, object>(ENABLE_LOCATION_REDIRECTION, true));

            if (options.UserInterface.HardwareGraphics)
                properties.Add(new KeyValuePair<string, object>(ENABLE_HARDWARE_MODE, true));

            return properties;
        }

        /// <summary>
        /// Property switching on Remote Credential Guard or Restricted Admin mode.
        /// </summary>
        internal static bool IsCredentialProtection(string propertyName)
        {
            return propertyName == REDIRECTED_AUTHENTICATION || propertyName == RESTRICTED_LOGON;
        }

        /// <summary>
        /// Remote Credential Guard and Restricted Admin mode need network level authentication (CredSSP).
        /// </summary>
        internal static bool RequiresNetworkLevelAuthentication(RdpSecurityOptions security)
        {
            return security.RemoteCredentialGuard || security.RestrictedAdmin;
        }

        /// <summary>
        /// Returns monitor identifiers separated by comma, empty string for no monitors
        /// or null, if the text contains anything else than not negative numbers.
        /// </summary>
        internal static string NormalizeSelectedMonitors(string monitors)
        {
            if (string.IsNullOrWhiteSpace(monitors))
                return string.Empty;

            var identifiers = new List<int>();
            foreach (string part in monitors.Split(MONITOR_SEPARATORS, StringSplitOptions.RemoveEmptyEntries))
            {
                int identifier;
                if (!int.TryParse(part, out identifier) || identifier < 0)
                    return null;

                if (!identifiers.Contains(identifier))
                    identifiers.Add(identifier);
            }

            return string.Join(",", identifiers);
        }

        /// <summary>
        /// Shows the session only on configured monitors. Returns false, if the client doesn't support it.
        /// Fails with ArgumentException, if the monitors aren't valid.
        /// </summary>
        internal static bool ApplySelectedMonitors(object clientOcx, string monitors)
        {
            string normalized = NormalizeSelectedMonitors(monitors);
            if (normalized == null)
                throw new ArgumentException("Selected monitors have to be numbers separated by comma.", nameof(monitors));

            if (normalized.Length == 0)
                return true;

            return SetProperty(clientOcx, SELECTED_MONITORS, normalized);
        }

        /// <summary>
        /// Uses Microsoft Entra ID authentication. Returns false, if the client doesn't support it.
        /// </summary>
        internal static bool ApplyEntraIdAuthentication(object clientOcx)
        {
            return SetProperty(clientOcx, ENABLE_RDS_AAD_AUTH, true);
        }

        /// <summary>
        /// Returns false, if the client doesn't support extended settings. Fails with COMException,
        /// if the client doesn't know the property.
        /// </summary>
        internal static bool SetProperty(object clientOcx, string name, object value)
        {
            var settings = clientOcx as IMsRdpExtendedSettings;
            if (settings == null)
                return false;

            settings.set_Property(name, ref value);
            return true;
        }
    }
}
