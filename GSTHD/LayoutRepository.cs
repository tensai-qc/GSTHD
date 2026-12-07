using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace GSTHD
{
    /// <summary>Where Download… gets the layouts: the GSTHD-Layouts repository on GitHub (a folder in the tests).</summary>
    interface ILayoutRepository
    {
        /// <summary>The file's bytes, null if the repository does not have it. Throws if it cannot be reached.</summary>
        Task<byte[]> GetAsync(string path);
    }

    class WebLayoutRepository : ILayoutRepository
    {
        public const string MainBranch = "https://raw.githubusercontent.com/tensai-qc/GSTHD-Layouts/main/";

        private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            return new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        });

        private readonly string baseUrl;

        public WebLayoutRepository(string baseUrl)
        {
            this.baseUrl = baseUrl;
        }

        public async Task<byte[]> GetAsync(string path)
        {
            string url = baseUrl + string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
            using (var response = await Client.Value.GetAsync(url))
            {
                if (response.StatusCode == HttpStatusCode.NotFound) return null;
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsByteArrayAsync();
            }
        }
    }
}
