using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ScreenTask.Core.Network
{
    /// <summary>
    /// Finds the newest full release. Two documented GitHub sources back each other up:
    /// the "releases/latest" link, which redirects to the release page, and the REST API.
    /// The link goes first, because the API allows only 60 anonymous requests per hour for each network address.
    /// </summary>
    internal sealed class ReleaseCheck(HttpMessageHandler? handler = null) : IDisposable
    {
        private const int MaxHops = 4;
        private readonly HttpClient _http = new(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(8)
        };

        internal async Task<(string Tag, Uri Page)> GetLatestAsync(CancellationToken token = default)
        {
            try
            {
                return await ReadLinkAsync(token);
            }
            catch (Exception link) when (!token.IsCancellationRequested)
            {
                try
                {
                    return await ReadApiAsync(token);
                }
                catch (Exception api) when (!token.IsCancellationRequested)
                {
                    throw new HttpRequestException($"Release link: {link.Message} API: {api.Message}", api);
                }
            }
        }

        private async Task<(string Tag, Uri Page)> ReadLinkAsync(CancellationToken token)
        {
            var address = new Uri(Constants.GitHubReleasesUrl);
            // A renamed repository redirects once before the release redirect.
            for (int hop = 0; hop < MaxHops; hop++)
            {
                using var response = await SendAsync(HttpMethod.Head, address, token);
                address = Follow(address, response, "github.com");
                const string marker = "/releases/tag/";
                int at = address.AbsolutePath.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (at >= 0) return (Uri.UnescapeDataString(address.AbsolutePath[(at + marker.Length)..]), address);
            }
            throw new HttpRequestException("GitHub did not return a release.");
        }

        private async Task<(string Tag, Uri Page)> ReadApiAsync(CancellationToken token)
        {
            var address = new Uri(Constants.GitHubLatestApiUrl);
            for (int hop = 0; hop < MaxHops; hop++)
            {
                using var response = await SendAsync(HttpMethod.Get, address, token);
                if (!response.IsSuccessStatusCode)
                {
                    address = Follow(address, response, "api.github.com");
                    continue;
                }
                using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
                var page = new Uri(release.RootElement.GetProperty("html_url").GetString()!);
                RequireHost(page, "github.com");
                return (release.RootElement.GetProperty("tag_name").GetString()!, page);
            }
            throw new HttpRequestException("GitHub did not return a release.");
        }

        private async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri address, CancellationToken token)
        {
            using var request = new HttpRequestMessage(method, address);
            request.Headers.UserAgent.ParseAdd(Constants.UserAgent);
            return await _http.SendAsync(request, token);
        }

        private static Uri Follow(Uri address, HttpResponseMessage response, string host)
        {
            if (response.Headers.Location is not { } location)
                throw new HttpRequestException($"GitHub answered {(int)response.StatusCode} without a release.", null, response.StatusCode);
            var next = new Uri(address, location);
            RequireHost(next, host);
            return next;
        }

        private static void RequireHost(Uri address, string host)
        {
            if (address.Scheme != Uri.UriSchemeHttps || address.Host != host)
                throw new HttpRequestException($"The release link left {host}.");
        }

        public void Dispose() => _http.Dispose();
    }
}
