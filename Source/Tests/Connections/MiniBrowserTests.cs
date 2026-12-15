using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Connections;

namespace Tests.Connections
{
    [STATestClass]
    public class MiniBrowserTests
    {
        private const string FAVORITE_URL = "https://intranet.example.com:8443/app";

        [TestMethod]
        public void Create_MissingUserOrPassword_ReturnsNull()
        {
            Assert.IsNull(BrowserCredentials.Create(null, "secret"), "Missing user name");
            Assert.IsNull(BrowserCredentials.Create("user", string.Empty), "Missing password");
            Assert.IsNotNull(BrowserCredentials.Create("user", "secret"), "Both values are present");
        }

        [TestMethod]
        public void ToBasicAuthorizationValue_SeparatesUserAndPasswordByColonOnly()
        {
            BrowserCredentials credentials = BrowserCredentials.Create("Aladdin", "open sesame");
            // RFC 7617 example
            Assert.AreEqual("Basic QWxhZGRpbjpvcGVuIHNlc2FtZQ==", credentials.ToBasicAuthorizationValue());
        }

        [TestMethod]
        public void ToBasicAuthorizationValue_NonAsciiCharacters_UsesUtf8()
        {
            BrowserCredentials credentials = BrowserCredentials.Create("uživatel", "heslo");
            string expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("uživatel:heslo"));
            Assert.AreEqual(expected, credentials.ToBasicAuthorizationValue());
        }

        [DataRow("https://intranet.example.com:8443/other/page?x=1", true)]
        [DataRow("https://INTRANET.example.com:8443/", true)]
        [DataRow("http://intranet.example.com:8443/app", false)]
        [DataRow("https://intranet.example.com/app", false)]
        [DataRow("https://evil.example.com:8443/app", false)]
        [DataRow("not an url", false)]
        [TestMethod]
        public void IsSameOrigin_ComparesSchemeHostAndPort(string requestUrl, bool expected)
        {
            Assert.AreEqual(expected, BrowserCredentials.IsSameOrigin(FAVORITE_URL, requestUrl));
        }

        [TestMethod]
        public void Navigate_ForwardsUrlAndCredentialsToBrowser()
        {
            var browser = new FakeBrowser();
            BrowserCredentials credentials = BrowserCredentials.Create("user", "secret");

            using (var miniBrowser = new MiniBrowser(browser))
            {
                miniBrowser.Navigate(FAVORITE_URL, credentials);
            }

            Assert.AreEqual(1, browser.Navigations.Count);
            Assert.AreEqual(FAVORITE_URL, browser.Navigations[0].Key);
            Assert.AreSame(credentials, browser.Navigations[0].Value);
        }

        [TestMethod]
        public void HomeButton_NavigatesToLastUrlWithCredentials()
        {
            var browser = new FakeBrowser();
            BrowserCredentials credentials = BrowserCredentials.Create("user", "secret");

            using (var miniBrowser = new MiniBrowser(browser))
            {
                miniBrowser.Navigate(FAVORITE_URL, credentials);
                ClickButton(miniBrowser, "homeButton");
            }

            Assert.AreEqual(2, browser.Navigations.Count);
            Assert.AreEqual(FAVORITE_URL, browser.Navigations[1].Key);
            Assert.AreSame(credentials, browser.Navigations[1].Value);
        }

        [TestMethod]
        public void BackAndForwardButtons_AreForwardedToBrowser()
        {
            var browser = new FakeBrowser();

            using (var miniBrowser = new MiniBrowser(browser))
            {
                ClickButton(miniBrowser, "backButton");
                ClickButton(miniBrowser, "forwardButton");
                ClickButton(miniBrowser, "forwardButton");
            }

            Assert.AreEqual(1, browser.BackCount, "Back");
            Assert.AreEqual(2, browser.ForwardCount, "Forward");
        }

        [TestMethod]
        public void Constructor_HostsBrowserControlFilled()
        {
            var browser = new FakeBrowser();

            using (var miniBrowser = new MiniBrowser(browser))
            {
                Assert.IsTrue(miniBrowser.Controls.Contains(browser.Control), "Browser control has to be hosted");
                Assert.AreEqual(DockStyle.Fill, browser.Control.Dock);
                Assert.IsFalse(miniBrowser.UsesWebView2, "Fake browser isn't WebView2");
            }
        }

        private static void ClickButton(MiniBrowser miniBrowser, string fieldName)
        {
            FieldInfo field = typeof(MiniBrowser).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            var button = (ToolStripButton)field.GetValue(miniBrowser);
            button.PerformClick();
        }

        private class FakeBrowser : IBrowser
        {
            private readonly Panel control = new Panel();

            internal List<KeyValuePair<string, BrowserCredentials>> Navigations { get; } = new List<KeyValuePair<string, BrowserCredentials>>();

            internal int BackCount { get; private set; }

            internal int ForwardCount { get; private set; }

            public Control Control
            {
                get { return this.control; }
            }

            public void Navigate(string url, BrowserCredentials credentials)
            {
                this.Navigations.Add(new KeyValuePair<string, BrowserCredentials>(url, credentials));
            }

            public void GoBack()
            {
                this.BackCount++;
            }

            public void GoForward()
            {
                this.ForwardCount++;
            }

            public void Dispose()
            {
                this.control.Dispose();
            }
        }
    }
}
