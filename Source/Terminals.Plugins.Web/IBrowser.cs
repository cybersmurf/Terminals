using System;
using System.Text;
using System.Windows.Forms;

namespace Terminals.Connections
{
    /// <summary>
    /// Browser engine hosted by <see cref="MiniBrowser"/>.
    /// </summary>
    internal interface IBrowser : IDisposable
    {
        Control Control { get; }

        /// <summary>
        /// Navigates to the url, credentials are used for HTTP basic authentication, when the server asks for them.
        /// </summary>
        void Navigate(string url, BrowserCredentials credentials);

        void GoBack();

        void GoForward();
    }

    /// <summary>
    /// User name and password used for HTTP basic authentication of the favorite web site.
    /// </summary>
    internal class BrowserCredentials
    {
        internal BrowserCredentials(string userName, string password)
        {
            this.UserName = userName;
            this.Password = password;
        }

        internal string UserName { get; private set; }

        internal string Password { get; private set; }

        internal static BrowserCredentials Create(string userName, string password)
        {
            if (string.IsNullOrEmpty(userName) || string.IsNullOrEmpty(password))
                return null;

            return new BrowserCredentials(userName, password);
        }

        /// <summary>
        /// Value of the "Authorization" header (RFC 7617), user name and password are separated by colon only.
        /// </summary>
        internal string ToBasicAuthorizationValue()
        {
            string userPassword = this.UserName + ":" + this.Password;
            return "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(userPassword));
        }

        /// <summary>
        /// Credentials are provided only to the same host and port as the favorite url,
        /// so they aren't sent to other sites, the page navigates to.
        /// </summary>
        internal static bool IsSameOrigin(string favoriteUrl, string requestUrl)
        {
            Uri favorite;
            Uri request;
            if (!Uri.TryCreate(favoriteUrl, UriKind.Absolute, out favorite) || !Uri.TryCreate(requestUrl, UriKind.Absolute, out request))
                return false;

            return string.Equals(favorite.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(favorite.Host, request.Host, StringComparison.OrdinalIgnoreCase) &&
                   favorite.Port == request.Port;
        }
    }
}
