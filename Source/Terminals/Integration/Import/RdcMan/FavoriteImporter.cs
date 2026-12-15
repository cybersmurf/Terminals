using System;
using System.Collections.Generic;
using System.Drawing;
using Terminals.Configuration;
using Terminals.Data;

namespace Terminals.Integration.Import.RdcMan
{
    internal class FavoriteImporter
    {
        private readonly Server server;

        private readonly FavoriteConfigurationElement favorite;

        private readonly IPersistence persistence;

        public FavoriteImporter(IPersistence persistence, Server server)
        {
            this.server = server;
            this.persistence = persistence;
            this.favorite = new FavoriteConfigurationElement();
        }

        internal FavoriteConfigurationElement ImportServer()
        {
            this.ImportGeneralProperties();
            this.ImportConnectionSettings();
            this.ImportLocalResources();
            this.ImportCredentials();
            this.ImportGatewaySettings();
            this.ImportDesktopSettings();
            return this.favorite;
        }

        private void ImportGeneralProperties()
        {
            string displayName = this.server.DisplayName;
            this.favorite.Name = string.IsNullOrWhiteSpace(displayName) ? this.server.Name : displayName;
            this.favorite.ServerName = this.server.Name;
            this.favorite.Notes = this.server.Comment;
        }

        private void ImportConnectionSettings()
        {
            ConnectionSettings connectionSettings = this.server.ConnectionSettings;
            this.favorite.ConnectToConsole = connectionSettings.ConnectToConsole;
            this.favorite.Port =  connectionSettings.Port;
            this.favorite.SecurityWorkingFolder = connectionSettings.StartDir;
            this.favorite.SecurityStartProgram = connectionSettings.StartProgram;
            this.favorite.LoadBalanceInfo = connectionSettings.LoadBalanceInfo;
        }

        private void ImportLocalResources()
        {
            LocalResources localResources = this.server.LocalResources;
            this.favorite.RedirectSmartCards = localResources.RedirectSmartCards;
            this.favorite.RedirectPrinters = localResources.RedirectPrinters;
            this.favorite.RedirectPorts = localResources.RedirectPorts;
            this.favorite.RedirectClipboard = localResources.RedirectClipboard;
            this.favorite.Sounds = (RemoteSounds)localResources.AudioRedirect;
            this.favorite.GrabFocusOnConnect = localResources.KeyboardHook == 0;
            this.favorite.redirectedDrives = ConvertRedirectedDrives(localResources);
        }

        /// <summary>
        /// "true" redirects all drives, otherwise drive names delimited by semicolon.
        /// </summary>
        private static string ConvertRedirectedDrives(LocalResources localResources)
        {
            if (!localResources.RedirectDrives)
                return string.Empty;

            List<string> drives = localResources.RedirectDrivesList;
            return drives.Count > 0 ? string.Join(";", drives) : "true";
        }

        private void ImportCredentials()
        {
            LogonCredentials credentials = this.server.LogonCredentials;
            this.favorite.DomainName = credentials.Domain;
            this.favorite.UserName = credentials.UserName;
            var favoriteSecurity = new FavoriteConfigurationSecurity(this.persistence, this.favorite);
            favoriteSecurity.Password = credentials.Password;
        }

        /// <summary>
        /// RDCMan gateway has always its own credentials, if the user name is empty the server credentials are used.
        /// Credential sharing uses the gateway credentials also for the server.
        /// </summary>
        private void ImportGatewaySettings()
        {
            GatewaySettings tsgwSettings = this.server.GatewaySettings;
            bool enabled = tsgwSettings.IsEnabled;
            this.favorite.TsgwUsageMethod = ConvertGatewayUsageMethod(enabled, tsgwSettings.LocalBypass);
            this.favorite.TsgwCredsSource = tsgwSettings.LogonMethod;
            this.favorite.TsgwHostname = tsgwSettings.HostName;
            if (!enabled)
                return;

            string userName = tsgwSettings.UserName;
            this.favorite.TsgwSeparateLogin = !string.IsNullOrEmpty(userName);
            this.favorite.TsgwDomain = tsgwSettings.Domain;
            this.favorite.TsgwUsername = userName;
            var favoriteSecurity = new FavoriteConfigurationSecurity(this.persistence, this.favorite);
            string password = tsgwSettings.Password;
            favoriteSecurity.TsgwPassword = password;

            if (tsgwSettings.CredentialSharing && string.IsNullOrEmpty(this.favorite.UserName))
            {
                this.favorite.UserName = userName;
                this.favorite.DomainName = tsgwSettings.Domain;
                favoriteSecurity.Password = password;
            }
        }

        /// <summary>
        /// Values used by RDP: 0 = don't use, 1 = always, 2 = bypass for local addresses
        /// </summary>
        internal static int ConvertGatewayUsageMethod(bool enabled, bool localBypass)
        {
            if (!enabled)
                return 0;

            return localBypass ? 2 : 1;
        }

        private void ImportDesktopSettings()
        {
            RemoteDesktop desktopSettings = this.server.RemoteDesktop;
            this.favorite.Colors = this.ConvertColorDepthToColors(desktopSettings.ColorDept);
            this.favorite.DesktopSize = this.ConvertDeskopSize(desktopSettings);
            Size screenSize = ConvertSize(desktopSettings.Size);
            this.favorite.DesktopSizeHeight = screenSize.Height;
            this.favorite.DesktopSizeWidth = screenSize.Width;
        }

        private Colors ConvertColorDepthToColors(int colorDept)
        {
            switch (colorDept)
            {
                case 32: return Colors.Bits32;
                case 24: return Colors.Bits24;
                case 8: return Colors.Bits8;
                default: return Colors.Bit16;
            }
        }

        private DesktopSize ConvertDeskopSize(RemoteDesktop desktopSettings)
        {
            if (desktopSettings.FullScreen)
                return DesktopSize.FullScreen;

            if (desktopSettings.SameSizeAsClientArea)
                return DesktopSize.FitToWindow;

            return this.ResolveConcreateSize(desktopSettings.Size);
        }

        private DesktopSize ResolveConcreateSize(string size)
        {
            switch (size) // compatible values only
            {
                case "800 x 600": return DesktopSize.x800;
                case "1024 x 768": return DesktopSize.x1024;
                case "1280 x 1024": return DesktopSize.x1280;
            }

            // Other applicable, but handled as custom:
            // 1280 x 800, 1440 x 900, 1600 x 1200, 1680 x 1050, 1920 x 1200
            return DesktopSize.Custom;
        }

        internal static Size ConvertSize(string size)
        {
            var sizeParts = size.Split(new[] { 'x', 'X' }, StringSplitOptions.RemoveEmptyEntries);
            int width;
            int height;
            if (sizeParts.Length == 2 && int.TryParse(sizeParts[0].Trim(), out width) && int.TryParse(sizeParts[1].Trim(), out height))
                return new Size(width, height);

            return new Size(1024, 768);
        }
    }
}