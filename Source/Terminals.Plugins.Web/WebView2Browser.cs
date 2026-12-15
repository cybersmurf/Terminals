using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Terminals.Connections
{
    /// <summary>
    /// Chromium (Microsoft Edge WebView2) based browser.
    /// Browser data (cookies, cache) are stored in user local application data, not next to the application,
    /// which may be read only (Program Files).
    /// </summary>
    internal class WebView2Browser : IBrowser
    {
        private static readonly object loaderLock = new object();
        private static bool loaderConfigured;
        private static Task<CoreWebView2Environment> sharedEnvironment;

        private readonly WebView2 webView = new WebView2();
        private Task initialization;
        private string favoriteUrl;
        private BrowserCredentials credentials;
        private bool credentialsProvided;

        public Control Control
        {
            get { return this.webView; }
        }

        internal static string UserDataFolder
        {
            get
            {
                string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localData, "Terminals", "WebView2");
            }
        }

        /// <summary>
        /// Returns true, if WebView2 Runtime is installed and the loader library is available.
        /// </summary>
        internal static bool IsAvailable()
        {
            try
            {
                ConfigureLoader();
                return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
            }
            catch (WebView2RuntimeNotFoundException)
            {
                return false;
            }
            catch (DllNotFoundException exception)
            {
                Logging.Error("WebView2 loader library wasn't found", exception);
                return false;
            }
            catch (BadImageFormatException exception)
            {
                Logging.Error("WebView2 loader library has wrong platform", exception);
                return false;
            }
        }

        public void Navigate(string url, BrowserCredentials credentials)
        {
            this.favoriteUrl = url;
            this.credentials = credentials;
            this.credentialsProvided = false;
            this.EnsureInitialized().ContinueWith(task => this.NavigateInitialized(task, url), TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void NavigateInitialized(Task initializationTask, string url)
        {
            if (initializationTask.IsFaulted)
            {
                Logging.Error("WebView2 initialization failed", initializationTask.Exception);
                return;
            }

            if (this.webView.IsDisposed || this.webView.CoreWebView2 == null)
                return;

            this.webView.CoreWebView2.Navigate(url);
        }

        public void GoBack()
        {
            if (this.webView.CoreWebView2 != null && this.webView.CanGoBack)
                this.webView.GoBack();
        }

        public void GoForward()
        {
            if (this.webView.CoreWebView2 != null && this.webView.CanGoForward)
                this.webView.GoForward();
        }

        private Task EnsureInitialized()
        {
            if (this.initialization == null)
                this.initialization = this.InitializeAsync();

            return this.initialization;
        }

        private async Task InitializeAsync()
        {
            CoreWebView2Environment environment = await GetEnvironment();
            await this.webView.EnsureCoreWebView2Async(environment);
            this.webView.CoreWebView2.BasicAuthenticationRequested += this.CoreWebView2_BasicAuthenticationRequested;
        }

        /// <summary>
        /// All web connections share one environment (one browser process) and one user data folder.
        /// </summary>
        private static Task<CoreWebView2Environment> GetEnvironment()
        {
            lock (loaderLock)
            {
                if (sharedEnvironment == null || sharedEnvironment.IsFaulted)
                {
                    ConfigureLoader();
                    Directory.CreateDirectory(UserDataFolder);
                    sharedEnvironment = CoreWebView2Environment.CreateAsync(null, UserDataFolder);
                }

                return sharedEnvironment;
            }
        }

        private void CoreWebView2_BasicAuthenticationRequested(object sender, CoreWebView2BasicAuthenticationRequestedEventArgs e)
        {
            // provide stored credentials only once, if they are wrong, let the browser ask the user
            if (this.credentials == null || this.credentialsProvided || !BrowserCredentials.IsSameOrigin(this.favoriteUrl, e.Uri))
                return;

            this.credentialsProvided = true;
            e.Response.UserName = this.credentials.UserName;
            e.Response.Password = this.credentials.Password;
        }

        /// <summary>
        /// The plugin is loaded from its own folder, where the native loader isn't found by default search.
        /// </summary>
        private static void ConfigureLoader()
        {
            lock (loaderLock)
            {
                if (loaderConfigured)
                    return;

                loaderConfigured = true;
                string pluginFolder = Path.GetDirectoryName(typeof(WebView2Browser).Assembly.Location);
                if (string.IsNullOrEmpty(pluginFolder))
                    return;

                string loaderFolder = Path.Combine(pluginFolder, "runtimes", "win-" + GetArchitecture(), "native");
                if (File.Exists(Path.Combine(loaderFolder, "WebView2Loader.dll")))
                    CoreWebView2Environment.SetLoaderDllFolderPath(loaderFolder);
            }
        }

        private static string GetArchitecture()
        {
            switch (RuntimeInformation.ProcessArchitecture)
            {
                case Architecture.X86: return "x86";
                case Architecture.Arm64: return "arm64";
                default: return "x64";
            }
        }

        public void Dispose()
        {
            if (this.webView.CoreWebView2 != null)
                this.webView.CoreWebView2.BasicAuthenticationRequested -= this.CoreWebView2_BasicAuthenticationRequested;

            this.webView.Dispose();
        }
    }
}
