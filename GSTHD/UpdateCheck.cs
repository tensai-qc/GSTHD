using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace GSTHD
{
    /// <summary>The latest release published on GitHub, checked once at startup. Nothing is downloaded.</summary>
    static class UpdateCheck
    {
        public const string ReleasesPage = "https://github.com/tensai-qc/GSTHD/releases/latest";
        private const string LatestRelease = "https://api.github.com/repos/tensai-qc/GSTHD/releases/latest";

        public class Release
        {
            public Version Version;
            public string Page;
        }

        /// <summary>The latest release's JSON, null if there is none; replaced in the tests.</summary>
        internal static Func<Task<string>> Fetch = FetchFromGitHub;

        private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("GSTHD");   // GitHub's API refuses requests without one
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        });

        private static async Task<string> FetchFromGitHub()
        {
            using (var response = await Client.Value.GetAsync(LatestRelease))
                return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : null;
        }

        /// <summary>The latest release if it is newer than this version; null otherwise, or if GitHub cannot be reached.</summary>
        public static async Task<Release> NewerReleaseAsync(Version current)
        {
            string json;
            try
            {
                json = await Fetch();
            }
            catch (Exception ex) when (LayoutDownloader.IsConnectionProblem(ex))
            {
                return null;   // offline, timeout...: checked again at the next start
            }
            if (json == null) return null;

            try
            {
                var release = JObject.Parse(json);
                string tag = Text(release, "tag_name")?.Trim().TrimStart('v', 'V');
                if (!Version.TryParse(tag, out Version latest)) return null;
                if (Normalize(latest) <= Normalize(current)) return null;

                // Only a GitHub page is opened
                string page = Text(release, "html_url");
                if (page == null || !page.StartsWith("https://github.com/", StringComparison.Ordinal)) page = ReleasesPage;
                return new Release { Version = latest, Page = page };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Text(JObject json, string name) =>
            json[name]?.Type == JTokenType.String ? (string)json[name] : null;

        // 0.11 = 0.11.0; the revision (build number) is ignored
        private static Version Normalize(Version v) => new Version(v.Major, v.Minor, System.Math.Max(0, v.Build));

        public static string Display(Version v) => $"{v.Major}.{v.Minor}.{System.Math.Max(0, v.Build)}";
    }
}
