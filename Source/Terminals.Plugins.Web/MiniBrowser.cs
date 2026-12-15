using System;
using System.Windows.Forms;

namespace Terminals.Connections
{
    internal partial class MiniBrowser : UserControl
    {
        private static readonly Lazy<bool> webView2Available = new Lazy<bool>(WebView2Browser.IsAvailable);

        private readonly IBrowser browser;
        private string homeUrl;
        private BrowserCredentials credentials;

        public MiniBrowser()
            : this(CreateBrowser())
        {
        }

        internal MiniBrowser(IBrowser browser)
        {
            InitializeComponent();
            this.browser = browser;
            Control browserControl = browser.Control;
            browserControl.Dock = DockStyle.Fill;
            this.Controls.Add(browserControl);
            // docking is resolved from the back, the tool strip has to stay above the browser
            browserControl.BringToFront();
        }

        /// <summary>
        /// Gets true, if the Chromium based WebView2 is used instead of the Internet Explorer control.
        /// </summary>
        internal bool UsesWebView2
        {
            get { return this.browser is WebView2Browser; }
        }

        private static IBrowser CreateBrowser()
        {
            if (webView2Available.Value)
                return new WebView2Browser();

            Logging.Warn("WebView2 Runtime isn't installed, web connections use Internet Explorer control.");
            return new LegacyBrowser();
        }

        private void BackButton_Click(object sender, EventArgs e)
        {
            this.browser.GoBack();
        }

        private void HomeButton_Click(object sender, EventArgs e)
        {
            this.browser.Navigate(this.homeUrl, this.credentials);
        }

        private void ForwardButton_Click(object sender, EventArgs e)
        {
            this.browser.GoForward();
        }

        internal void Navigate(string url, BrowserCredentials credentials)
        {
            this.homeUrl = url;
            this.credentials = credentials;
            this.browser.Navigate(url, credentials);
        }
    }
}
