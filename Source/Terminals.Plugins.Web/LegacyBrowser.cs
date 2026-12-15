using System;
using System.Windows.Forms;

namespace Terminals.Connections
{
    /// <summary>
    /// Internet Explorer based browser, used only when WebView2 Runtime isn't installed.
    /// </summary>
    internal class LegacyBrowser : IBrowser
    {
        private readonly WebBrowser webBrowser = new WebBrowser { MinimumSize = new System.Drawing.Size(20, 20) };

        public Control Control
        {
            get { return this.webBrowser; }
        }

        public void Navigate(string url, BrowserCredentials credentials)
        {
            if (credentials == null)
            {
                this.webBrowser.Navigate(url);
                return;
            }

            // IE control can't answer the authentication challenge, so the header is sent with the first request
            string additionalHeaders = "Authorization: " + credentials.ToBasicAuthorizationValue() + Environment.NewLine;
            this.webBrowser.Navigate(url, null, null, additionalHeaders);
        }

        public void GoBack()
        {
            this.webBrowser.GoBack();
        }

        public void GoForward()
        {
            this.webBrowser.GoForward();
        }

        public void Dispose()
        {
            this.webBrowser.Dispose();
        }
    }
}
