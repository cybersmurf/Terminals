using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Terminals.Properties;

namespace Terminals.Updates
{
    internal class UpdateManager
    {
        private readonly Func<string> readReleases;

        public UpdateManager() : this(DownloadReleases)
        {
        }

        internal UpdateManager(Func<string> readReleases)
        {
            this.readReleases = readReleases;
        }

        /// <summary>
        /// Shared, because HttpClient is designed to be reused for whole application lifetime.
        /// </summary>
        private static readonly Lazy<HttpClient> httpClient = new Lazy<HttpClient>(CreateHttpClient);

        /// <summary>
        /// Shared client with Terminals user agent, also used to download the release packages.
        /// </summary>
        internal static HttpClient HttpClient
        {
            get { return httpClient.Value; }
        }

        /// <summary>
        /// Gets true, if this process runs the .NET (not .NET Framework) version of Terminals.
        /// </summary>
        internal static bool IsDotNetVersion
        {
            get
            {
#if NETFRAMEWORK
                return false;
#else
                return true;
#endif
            }
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            // GitHub API refuses requests without user agent
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Terminals", Program.Info.Version.ToString()));
            return client;
        }

        /// <summary>
        /// Called from background task, so it is safe to wait for the result.
        /// </summary>
        private static string DownloadReleases()
        {
            return httpClient.Value.GetStringAsync(Settings.Default.ReleasesUrl).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Check for available application updates.
        /// </summary>
        internal Task<ReleaseInfo> CheckForUpdates(bool automaticallyUpdate)
        {
            return Task<ReleaseInfo>.Factory.StartNew(autoUpdate => this.PerformCheck((bool)autoUpdate), automaticallyUpdate);
        }

        private ReleaseInfo PerformCheck(bool automaticallyUpdate)
        {
            ReleaseInfo downLoaded = this.CheckForPublishedRelease(Program.Info.Version);

            // todo the automatic updates point to wrong URL this feature is not working
            bool autoUpdate = automaticallyUpdate; // obtain from command line arguments
            if (autoUpdate)
            {
                // DownloadLatestRelease();
            }

            return downLoaded;
        }

        internal ReleaseInfo CheckForPublishedRelease(Version currentVersion)
        {
            try
            {
                return this.TryCheckForPublishedRelease(currentVersion);
            }
            catch (Exception exception)
            {
                Logging.Error("Failed during Check for release.", exception);
                return ReleaseInfo.NotAvailable;
            }
        }

        /// <summary>
        /// check codeplex's rss feed to see if we have a new release available.
        /// Returns not null info about obtained current release.
        /// ReleaseInfo.NotAvailable in a case, new version was not checked or current version is the latest.
        /// </summary>
        private ReleaseInfo TryCheckForPublishedRelease(Version currentVersion)
        {
            var checksFile = new UpdateChecksFile();
            if (!checksFile.ShouldCheckForUpdate)
                return ReleaseInfo.NotAvailable;

            ReleaseInfo downLoaded = this.DownLoadLatestReleaseInfo(currentVersion);
            checksFile.WriteLastCheck();
            return downLoaded;
        }

        private ReleaseInfo DownLoadLatestReleaseInfo(Version currentVersion)
        {
            string downloaded = this.readReleases();
            Release[] feed = JsonConvert.DeserializeObject<Release[]>(downloaded);

            if (feed != null)
            {
                Release newest = SelectNewestRelease(feed, currentVersion);
                if (newest != null)
                    return CreateReleaseInfo(newest);
            }

            return ReleaseInfo.NotAvailable;
        }

        private static ReleaseInfo CreateReleaseInfo(Release release)
        {
            DateTime published = release.Published ?? DateTime.MinValue;
            return new ReleaseInfo(published, release.Version.ToString())
            {
                PageUrl = release.PageUrl,
                Package = SelectPackage(release.Assets, IsDotNetVersion)
            };
        }

        /// <summary>
        /// Drafts, pre-releases and tags, which aren't versions, are ignored.
        /// </summary>
        internal static Release SelectNewestRelease(IEnumerable<Release> feed, Version currentVersion)
        {
            return feed.Where(item => item != null && !item.Draft && !item.Prerelease)
                       .Where(item => item.Version != null && item.Version > currentVersion)
                       .OrderByDescending(selected => selected.Version)
                       .FirstOrDefault();
        }

        /// <summary>
        /// Selects the portable zip package for the running Terminals version.
        /// Packages are named "Terminals_v{version}.zip" for .NET Framework and "Terminals_v{version}_net10.zip" for .NET.
        /// </summary>
        internal static ReleaseAsset SelectPackage(IEnumerable<ReleaseAsset> assets, bool dotNetVersion)
        {
            if (assets == null)
                return null;

            return assets.Where(asset => asset != null && !string.IsNullOrEmpty(asset.DownloadUrl) &&
                                         !string.IsNullOrEmpty(asset.Name) &&
                                         asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                                         asset.Name.StartsWith("Terminals", StringComparison.OrdinalIgnoreCase))
                         .FirstOrDefault(asset => IsDotNetPackage(asset.Name) == dotNetVersion);
        }

        private static bool IsDotNetPackage(string name)
        {
            return name.IndexOf("_net1", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}