using System;
using System.Collections.Generic;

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

        private static readonly char[] MONITOR_SEPARATORS = { ',', ';', ' ' };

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

        private static bool SetProperty(object clientOcx, string name, object value)
        {
            var settings = clientOcx as IMsRdpExtendedSettings;
            if (settings == null)
                return false;

            settings.set_Property(name, ref value);
            return true;
        }
    }
}
