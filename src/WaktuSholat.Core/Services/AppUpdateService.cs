using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WaktuSholat.Core.Services;

public sealed class UpdateInfo
{
    public UpdateInfo(Version version, string versionText, string downloadUrl, string? sha256, string releaseNotes)
    {
        Version = version ?? throw new ArgumentNullException(nameof(version));
        VersionText = versionText ?? string.Empty;
        DownloadUrl = downloadUrl ?? throw new ArgumentNullException(nameof(downloadUrl));
        Sha256 = sha256;
        ReleaseNotes = releaseNotes ?? string.Empty;
    }

    public Version Version { get; }
    public string VersionText { get; }
    public string DownloadUrl { get; }
    public string? Sha256 { get; }
    public string ReleaseNotes { get; }
}

public sealed class UpdateCheckResult
{
    private UpdateCheckResult(
        bool isConfigured,
        bool succeeded,
        bool updateAvailable,
        UpdateInfo? update,
        string? errorMessage)
    {
        IsConfigured = isConfigured;
        Succeeded = succeeded;
        UpdateAvailable = updateAvailable;
        Update = update;
        ErrorMessage = errorMessage;
    }

    public bool IsConfigured { get; }
    public bool Succeeded { get; }
    public bool UpdateAvailable { get; }
    public UpdateInfo? Update { get; }
    public string? ErrorMessage { get; }

    public static UpdateCheckResult NotConfigured() => new(false, true, false, null, null);
    public static UpdateCheckResult UpToDate() => new(true, true, false, null, null);
    public static UpdateCheckResult Available(UpdateInfo update) => new(true, true, true, update, null);
    public static UpdateCheckResult Failed(string error) => new(true, false, false, null, error);
}

public sealed class AppUpdateService
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromSeconds(60);

    private readonly HttpClient _httpClient;

    static AppUpdateService()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    }

    public AppUpdateService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public static string? NormalizeFeedUrl(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return null;
        }

        string trimmed = rawInput!.Trim();
        if (!trimmed.Contains("://") && !trimmed.Contains(" "))
        {
            string[] parts = trimmed.Trim('/').Split('/');
            if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[0]) && !string.IsNullOrWhiteSpace(parts[1]))
            {
                return $"https://api.github.com/repos/{parts[0].Trim()}/{parts[1].Trim()}/releases/latest";
            }

            return null;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        if (!IsAllowedEndpointUri(uri))
        {
            return null;
        }

        if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            string[] segments = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 5 &&
                string.Equals(segments[2], "releases", StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(segments[3], "download", StringComparison.OrdinalIgnoreCase) ||
                 (string.Equals(segments[3], "latest", StringComparison.OrdinalIgnoreCase) &&
                  string.Equals(segments[4], "download", StringComparison.OrdinalIgnoreCase))))
            {
                return uri.AbsoluteUri;
            }

            if (segments.Length >= 2)
            {
                return $"https://api.github.com/repos/{segments[0]}/{segments[1]}/releases/latest";
            }

            return null;
        }

        return uri.AbsoluteUri;
    }

    public static bool TryParseVersion(string? raw, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string cleaned = raw!.Trim().TrimStart('v', 'V');
        int dashIndex = cleaned.IndexOf('-');
        if (dashIndex > 0)
        {
            cleaned = cleaned.Substring(0, dashIndex);
        }

        int plusIndex = cleaned.IndexOf('+');
        if (plusIndex > 0)
        {
            cleaned = cleaned.Substring(0, plusIndex);
        }

        if (!Version.TryParse(cleaned, out Version? parsed) || parsed is null)
        {
            return false;
        }

        version = NormalizeVersion(parsed);
        return true;
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(
        string? rawFeedUrl,
        Version currentVersion,
        CancellationToken ct = default)
    {
        if (currentVersion is null)
        {
            throw new ArgumentNullException(nameof(currentVersion));
        }

        if (string.IsNullOrWhiteSpace(rawFeedUrl))
        {
            return UpdateCheckResult.NotConfigured();
        }

        string? feedUrl = NormalizeFeedUrl(rawFeedUrl);
        if (feedUrl is null)
        {
            return UpdateCheckResult.Failed("Invalid or insecure update URL.");
        }

        Version normalizedCurrent = NormalizeForCompare(currentVersion);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(CheckTimeout);

        try
        {
            FetchOutcome primary = await FetchUpdateInfoAsync(feedUrl, normalizedCurrent, cts.Token)
                .ConfigureAwait(false);

            FetchOutcome finalOutcome = primary;
            if (!primary.Succeeded && TryBuildGitHubFallbackUrl(feedUrl, out string fallbackUrl))
            {
                FetchOutcome fallback = await FetchUpdateInfoAsync(fallbackUrl, normalizedCurrent, cts.Token)
                    .ConfigureAwait(false);

                if (fallback.Succeeded)
                {
                    finalOutcome = fallback;
                }
                else if (primary.StatusCode == HttpStatusCode.Forbidden || (int?)primary.StatusCode == 429)
                {
                    finalOutcome = fallback;
                }
            }

            if (!finalOutcome.Succeeded || finalOutcome.Info is null)
            {
                return UpdateCheckResult.Failed(finalOutcome.ErrorMessage ?? "Invalid update manifest.");
            }

            if (NormalizeForCompare(finalOutcome.Info.Version) <= normalizedCurrent)
            {
                return UpdateCheckResult.UpToDate();
            }

            return UpdateCheckResult.Available(finalOutcome.Info);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UpdateCheckResult.Failed(ex.Message);
        }
    }

    private async Task<FetchOutcome> FetchUpdateInfoAsync(
        string url,
        Version normalizedCurrent,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", $"WaktuSholat/{normalizedCurrent.ToString(3)}");
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json, application/json");

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, ct)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            return FetchOutcome.Fail($"HTTP {(int)response.StatusCode}", response.StatusCode);
        }

        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!TryParseUpdatePayload(json, out UpdateInfo? info) || info is null)
        {
            return FetchOutcome.Fail("Invalid update manifest.");
        }

        return FetchOutcome.Success(info);
    }

    private static bool TryBuildGitHubFallbackUrl(string primaryUrl, out string fallbackUrl)
    {
        fallbackUrl = string.Empty;
        if (!Uri.TryCreate(primaryUrl, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        string[] segments = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
            segments.Length == 6 &&
            string.Equals(segments[2], "releases", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[3], "latest", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[4], "download", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[5], "latest.json", StringComparison.OrdinalIgnoreCase))
        {
            fallbackUrl = $"https://api.github.com/repos/{segments[0]}/{segments[1]}/releases/latest";
            return true;
        }

        if (string.Equals(uri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase) &&
            segments.Length == 5 &&
            string.Equals(segments[0], "repos", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[3], "releases", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[4], "latest", StringComparison.OrdinalIgnoreCase))
        {
            fallbackUrl = $"https://github.com/{segments[1]}/{segments[2]}/releases/latest/download/latest.json";
            return true;
        }

        return false;
    }

    private sealed class FetchOutcome
    {
        private FetchOutcome(bool succeeded, UpdateInfo? info, string? errorMessage, HttpStatusCode? statusCode)
        {
            Succeeded = succeeded;
            Info = info;
            ErrorMessage = errorMessage;
            StatusCode = statusCode;
        }

        public bool Succeeded { get; }
        public UpdateInfo? Info { get; }
        public string? ErrorMessage { get; }
        public HttpStatusCode? StatusCode { get; }

        public static FetchOutcome Success(UpdateInfo info) => new(true, info, null, null);
        public static FetchOutcome Fail(string errorMessage, HttpStatusCode? statusCode = null)
            => new(false, null, errorMessage, statusCode);
    }

    public async Task<string> DownloadUpdateAsync(
        UpdateInfo update,
        string targetDirectory,
        CancellationToken ct = default)
    {
        if (update is null)
        {
            throw new ArgumentNullException(nameof(update));
        }

        if (string.IsNullOrWhiteSpace(targetDirectory))
        {
            throw new ArgumentNullException(nameof(targetDirectory));
        }

        if (!Uri.TryCreate(update.DownloadUrl, UriKind.Absolute, out Uri? downloadUri) || !IsAllowedEndpointUri(downloadUri))
        {
            throw new InvalidOperationException("Download URL must use HTTPS.");
        }

        Directory.CreateDirectory(targetDirectory);
        string safeVersion = SanitizeVersionFilePart(update.VersionText);
        string finalPath = Path.Combine(targetDirectory, $"WaktuSholat-Setup-{safeVersion}.exe");
        string partPath = finalPath + ".part";

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(DownloadTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUri);
            request.Headers.TryAddWithoutValidation("User-Agent", "WaktuSholat-Updater");

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            using (var sourceStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var fileStream = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await sourceStream.CopyToAsync(fileStream, 81920, cts.Token).ConfigureAwait(false);
                await fileStream.FlushAsync(cts.Token).ConfigureAwait(false);
            }

            string? expectedHash = NormalizeSha256(update.Sha256);
            if (!string.IsNullOrWhiteSpace(expectedHash))
            {
                string actualHash = ComputeFileSha256(partPath);
                if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(partPath);
                    throw new InvalidDataException("Downloaded update checksum verification failed.");
                }
            }

            if (File.Exists(finalPath))
            {
                File.Delete(finalPath);
            }

            File.Move(partPath, finalPath);
            return finalPath;
        }
        catch
        {
            TryDeleteFile(partPath);
            throw;
        }
    }

    private static bool TryParseUpdatePayload(string json, out UpdateInfo? info)
    {
        info = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(json);
        using var stream = new MemoryStream(bytes);
        var serializer = new DataContractJsonSerializer(typeof(UpdatePayloadDto));
        var dto = serializer.ReadObject(stream) as UpdatePayloadDto;
        if (dto is null)
        {
            return false;
        }

        // Support custom manifest JSON (version + downloadUrl) and GitHub Releases API (tag_name + assets).
        if (!string.IsNullOrWhiteSpace(dto.Version) && !string.IsNullOrWhiteSpace(dto.DownloadUrl))
        {
            if (!TryParseVersion(dto.Version, out Version? customVer) || customVer is null)
            {
                return false;
            }

            if (!Uri.TryCreate(dto.DownloadUrl!.Trim(), UriKind.Absolute, out Uri? customUri) || !IsAllowedEndpointUri(customUri))
            {
                return false;
            }

            info = new UpdateInfo(
                customVer,
                customVer.ToString(3),
                customUri.AbsoluteUri,
                NormalizeSha256(dto.Sha256),
                dto.Notes ?? string.Empty);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(dto.TagName) && dto.Assets is not null)
        {
            if (!TryParseVersion(dto.TagName, out Version? ghVer) || ghVer is null)
            {
                return false;
            }

            ReleaseAssetDto? chosenAsset = PickInstallerAsset(dto.Assets);
            if (chosenAsset is null ||
                string.IsNullOrWhiteSpace(chosenAsset.BrowserDownloadUrl) ||
                !Uri.TryCreate(chosenAsset.BrowserDownloadUrl!.Trim(), UriKind.Absolute, out Uri? ghUri) ||
                !IsAllowedEndpointUri(ghUri))
            {
                return false;
            }

            info = new UpdateInfo(
                ghVer,
                ghVer.ToString(3),
                ghUri.AbsoluteUri,
                NormalizeSha256(chosenAsset.Digest),
                dto.Body ?? string.Empty);
            return true;
        }

        return false;
    }

    private static ReleaseAssetDto? PickInstallerAsset(ReleaseAssetDto[] assets)
    {
        ReleaseAssetDto? firstExe = null;
        foreach (ReleaseAssetDto asset in assets)
        {
            if (asset is null || string.IsNullOrWhiteSpace(asset.Name) || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
            {
                continue;
            }

            string name = asset.Name!.Trim();
            if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return asset;
            }

            firstExe ??= asset;
        }

        return firstExe;
    }

    private static bool IsAllowedEndpointUri(Uri uri)
    {
        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && (uri.IsLoopback || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase));
    }

    private static Version NormalizeVersion(Version v)
    {
        int major = Math.Max(0, v.Major);
        int minor = Math.Max(0, v.Minor);
        int build = v.Build < 0 ? 0 : v.Build;
        return v.Revision > 0
            ? new Version(major, minor, build, v.Revision)
            : new Version(major, minor, build);
    }

    private static Version NormalizeForCompare(Version v) => new(
        Math.Max(0, v.Major),
        Math.Max(0, v.Minor),
        v.Build < 0 ? 0 : v.Build,
        v.Revision < 0 ? 0 : v.Revision);

    private static string? NormalizeSha256(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string trimmed = raw!.Trim();
        const string prefix = "sha256:";
        if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed.Substring(prefix.Length).Trim();
        }

        return trimmed.Length == 0 ? null : trimmed.ToUpperInvariant();
    }

    private static string ComputeFileSha256(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        byte[] hash = sha.ComputeHash(stream);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (byte b in hash)
        {
            sb.Append(b.ToString("X2"));
        }

        return sb.ToString();
    }

    private static string SanitizeVersionFilePart(string raw)
    {
        string value = string.IsNullOrWhiteSpace(raw) ? "latest" : raw.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(c, '_');
        }

        return value;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    [DataContract]
    private sealed class UpdatePayloadDto
    {
        [DataMember(Name = "version")]
        public string? Version { get; set; }

        [DataMember(Name = "downloadUrl")]
        public string? DownloadUrl { get; set; }

        [DataMember(Name = "sha256")]
        public string? Sha256 { get; set; }

        [DataMember(Name = "notes")]
        public string? Notes { get; set; }

        [DataMember(Name = "tag_name")]
        public string? TagName { get; set; }

        [DataMember(Name = "body")]
        public string? Body { get; set; }

        [DataMember(Name = "assets")]
        public ReleaseAssetDto[]? Assets { get; set; }
    }

    [DataContract]
    private sealed class ReleaseAssetDto
    {
        [DataMember(Name = "name")]
        public string? Name { get; set; }

        [DataMember(Name = "browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }

        [DataMember(Name = "digest")]
        public string? Digest { get; set; }
    }
}
