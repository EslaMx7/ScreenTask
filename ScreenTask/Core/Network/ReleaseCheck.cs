using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenTask.Core.Network
{
    /// <summary>
    /// Reads the newest release tag from GitHub's public "latest" link.
    /// The REST API allows 60 anonymous requests per hour for each network address and then answers 403.
    /// The public link redirects to the newest published release and does not use that quota.
    /// </summary>
    internal sealed class ReleaseCheck(HttpMessageHandler? handler = null) : IDisposable
    {
        private readonly HttpClient _http = new(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        internal async Task<(string Tag, Uri Page)> GetLatestAsync(CancellationToken token = default)
        {
            var address = new Uri(Constants.GitHubReleasesUrl);
            // A renamed repository redirects once before the release redirect.
            for (int hop = 0; hop < 4; hop++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, address);
                request.Headers.UserAgent.ParseAdd(Constants.UserAgent);
                using var response = await _http.SendAsync(request, token);
                if (response.Headers.Location is not { } location)
                    throw new HttpRequestException($"GitHub answered {(int)response.StatusCode} without a release.", null, response.StatusCode);
                address = new Uri(address, location);
                if (address.Scheme != Uri.UriSchemeHttps || address.Host != "github.com")
                    throw new HttpRequestException("The release link left github.com.");
                const string marker = "/releases/tag/";
                int at = address.AbsolutePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (at >= 0) return (Uri.UnescapeDataString(address.AbsolutePath[(at + marker.Length)..]), address);
            }
            throw new HttpRequestException("GitHub did not return a release.");
        }

        public void Dispose() => _http.Dispose();
    }
}
