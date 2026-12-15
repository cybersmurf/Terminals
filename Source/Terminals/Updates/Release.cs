using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace Terminals.Updates
{
    /// <summary>
    /// Release obtained from GitHub releases API.
    /// </summary>
    public class Release
    {
        [JsonProperty("tag_name")]
        public string TagName { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        /// <summary>
        /// Null for draft releases.
        /// </summary>
        [JsonProperty("published_at")]
        public DateTime? Published { get; set; }

        [JsonProperty("html_url")]
        public string PageUrl { get; set; }

        [JsonProperty("draft")]
        public bool Draft { get; set; }

        [JsonProperty("prerelease")]
        public bool Prerelease { get; set; }

        [JsonProperty("assets")]
        public List<ReleaseAsset> Assets { get; set; }

        /// <summary>
        /// Version parsed from the tag name or null, if the tag isn't a version.
        /// </summary>
        [JsonIgnore]
        public Version Version
        {
            get { return ParseVersion(this.TagName); }
        }

        /// <summary>
        /// Accepts tags like "4.1.0", "v4.1" or "v4.1.0-beta" (suffix is ignored).
        /// </summary>
        internal static Version ParseVersion(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName))
                return null;

            string text = tagName.Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);

            int suffix = text.IndexOfAny(new[] { '-', '+', ' ' });
            if (suffix >= 0)
                text = text.Substring(0, suffix);

            Version version;
            if (text.IndexOf('.') < 0)
            {
                int major;
                return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out major) ? new Version(major, 0) : null;
            }

            return Version.TryParse(text, out version) ? version : null;
        }
    }

    /// <summary>
    /// File attached to the release.
    /// </summary>
    public class ReleaseAsset
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("browser_download_url")]
        public string DownloadUrl { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        /// <summary>
        /// Hash computed by GitHub in format "sha256:hex", may be missing for older releases.
        /// </summary>
        [JsonProperty("digest")]
        public string Digest { get; set; }
    }
}
