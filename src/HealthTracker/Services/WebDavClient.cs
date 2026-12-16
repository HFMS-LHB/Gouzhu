using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using HealthTracker.Models;

namespace HealthTracker.Services;

/// <summary>WebDAV 连接参数。</summary>
public sealed record WebDavOptions(string BaseUrl, string UserName, string Password, string RemoteDirectory);

public interface IWebDavClient
{
    Task TestAsync(WebDavOptions options, CancellationToken cancellationToken = default);

    Task UploadAsync(WebDavOptions options, string fileName, byte[] content, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RemoteBackupInfo>> ListAsync(WebDavOptions options, CancellationToken cancellationToken = default);

    Task<byte[]> DownloadAsync(WebDavOptions options, string fileName, CancellationToken cancellationToken = default);

    Task DeleteAsync(WebDavOptions options, string fileName, CancellationToken cancellationToken = default);
}

/// <summary>最小可用的 WebDAV 客户端（PROPFIND / PUT / GET / DELETE / MKCOL，Basic 认证）。</summary>
public sealed class WebDavClient : IWebDavClient
{
    private static readonly XNamespace Dav = "DAV:";

    private readonly HttpClient _http;

    public WebDavClient()
        : this(CreateDefaultHttpClient())
    {
    }

    internal WebDavClient(HttpClient httpClient)
    {
        _http = httpClient;
    }

    private static HttpClient CreateDefaultHttpClient()
    {
        // Android 默认的 HttpClientHandler 底层走 java.net.HttpURLConnection，
        // 仅允许标准 HTTP 方法（OPTIONS/GET/HEAD/POST/PUT/DELETE/TRACE/PATCH），
        // 发送 WebDAV 的 MKCOL / PROPFIND 会抛出 ProtocolException。
        // 显式使用托管的 SocketsHttpHandler 在全平台统一支持自定义 WebDAV 方法。
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AutomaticDecompression = DecompressionMethods.All
        };

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    public async Task TestAsync(WebDavOptions options, CancellationToken cancellationToken = default)
    {
        var baseUri = NormalizeBase(options.BaseUrl);
        var dir = BuildDirectory(options);
        await EnsureDirectoryAsync(baseUri, dir, options, cancellationToken).ConfigureAwait(false);
        await ListAsync(options, cancellationToken).ConfigureAwait(false);
    }

    public async Task UploadAsync(
        WebDavOptions options,
        string fileName,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        var baseUri = NormalizeBase(options.BaseUrl);
        var dir = BuildDirectory(options);
        await EnsureDirectoryAsync(baseUri, dir, options, cancellationToken).ConfigureAwait(false);

        using var request = CreateRequest(HttpMethod.Put, new Uri(baseUri, $"{dir}/{Uri.EscapeDataString(fileName)}"), options);
        request.Content = new ByteArrayContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<RemoteBackupInfo>> ListAsync(
        WebDavOptions options,
        CancellationToken cancellationToken = default)
    {
        var baseUri = NormalizeBase(options.BaseUrl);
        var dir = BuildDirectory(options);

        using var request = CreateRequest(HttpMethodExtensions.Propfind, new Uri(baseUri, $"{dir}/"), options);
        request.Headers.Add("Depth", "1");
        request.Content = new StringContent(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><d:propfind xmlns:d=\"DAV:\"><d:prop><d:getcontentlength/><d:getlastmodified/><d:resourcetype/></d:prop></d:propfind>",
            Encoding.UTF8,
            "application/xml");

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Array.Empty<RemoteBackupInfo>();
        }

        response.EnsureSuccessStatusCode();

        var xml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var document = XDocument.Parse(xml);
        var list = new List<RemoteBackupInfo>();

        foreach (var item in document.Descendants(Dav + "response"))
        {
            var href = item.Element(Dav + "href")?.Value;
            var prop = item.Element(Dav + "propstat")?.Element(Dav + "prop");

            if (href is null || prop is null)
            {
                continue;
            }

            var name = Uri.UnescapeDataString(href.TrimEnd('/').Split('/').Last());

            if (!name.EndsWith(".gzbak", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            long.TryParse(prop.Element(Dav + "getcontentlength")?.Value, out var size);
            DateTimeOffset.TryParse(prop.Element(Dav + "getlastmodified")?.Value, out var modified);

            list.Add(new RemoteBackupInfo
            {
                FileName = name,
                Size = size,
                ModifiedAt = modified == default ? null : modified.LocalDateTime
            });
        }

        return list.OrderByDescending(x => x.ModifiedAt ?? DateTimeOffset.MinValue).ToList();
    }

    public async Task<byte[]> DownloadAsync(
        WebDavOptions options,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var baseUri = NormalizeBase(options.BaseUrl);
        var dir = BuildDirectory(options);

        using var request = CreateRequest(HttpMethod.Get, new Uri(baseUri, $"{dir}/{Uri.EscapeDataString(fileName)}"), options);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(
        WebDavOptions options,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var baseUri = NormalizeBase(options.BaseUrl);
        var dir = BuildDirectory(options);

        using var request = CreateRequest(HttpMethod.Delete, new Uri(baseUri, $"{dir}/{Uri.EscapeDataString(fileName)}"), options);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static Uri NormalizeBase(string url)
    {
        var trimmed = url.Trim();

        if (!trimmed.EndsWith('/'))
        {
            trimmed += "/";
        }

        return new Uri(trimmed);
    }

    private static string BuildDirectory(WebDavOptions options)
    {
        var dir = (options.RemoteDirectory ?? string.Empty).Trim().Trim('/');

        if (dir.Length == 0)
        {
            dir = "gouzhu";
        }

        return dir;
    }

    private async Task EnsureDirectoryAsync(
        Uri baseUri,
        string directory,
        WebDavOptions options,
        CancellationToken cancellationToken)
    {
        var segments = directory.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = string.Empty;

        foreach (var segment in segments)
        {
            current = current.Length == 0 ? segment : $"{current}/{segment}";

            using var request = CreateRequest(HttpMethodExtensions.Mkcol, new Uri(baseUri, current), options);
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);

            // 已存在时返回 405 Method Not Allowed
            if (response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.Conflict)
            {
                continue;
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new UnauthorizedAccessException("WebDAV 认证失败，请检查用户名和应用密码。");
            }
        }
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, Uri uri, WebDavOptions options)
    {
        var request = new HttpRequestMessage(method, uri);
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.UserName}:{options.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
        return request;
    }

    private static class HttpMethodExtensions
    {
        public static readonly HttpMethod Mkcol = new("MKCOL");

        public static readonly HttpMethod Propfind = new("PROPFIND");
    }
}
