using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class AppUpdateServiceTests
{
    [Theory]
    [InlineData("hanif/waktu-sholat", "https://api.github.com/repos/hanif/waktu-sholat/releases/latest")]
    [InlineData("https://github.com/hanif/waktu-sholat", "https://api.github.com/repos/hanif/waktu-sholat/releases/latest")]
    [InlineData("https://github.com/hanif/waktu-sholat/releases", "https://api.github.com/repos/hanif/waktu-sholat/releases/latest")]
    [InlineData("https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json", "https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json")]
    [InlineData("https://updates.example.com/waktu-sholat/latest.json", "https://updates.example.com/waktu-sholat/latest.json")]
    [InlineData("http://localhost:8080/latest.json", "http://localhost:8080/latest.json")]
    [InlineData("http://insecure.example.com/latest.json", null)]
    [InlineData("not a url", null)]
    [InlineData("", null)]
    public void NormalizeFeedUrl_HandlesGitHubHttpsAndRejectsInsecure(string input, string? expected)
    {
        Assert.Equal(expected, AppUpdateService.NormalizeFeedUrl(input));
    }

    [Fact]
    public async Task CheckForUpdateAsync_ParsesGitHubReleaseAndDetectsNewerVersion()
    {
        const string json = """
            {
              "tag_name": "v1.2.0",
              "body": "Perbaikan popup dan jadwal",
              "assets": [
                {
                  "name": "notes.txt",
                  "browser_download_url": "https://github.com/hanif/waktu-sholat/releases/download/v1.2.0/notes.txt"
                },
                {
                  "name": "WaktuSholat-Setup.exe",
                  "browser_download_url": "https://github.com/hanif/waktu-sholat/releases/download/v1.2.0/WaktuSholat-Setup.exe",
                  "digest": "sha256:ABCDEF1234567890"
                }
              ]
            }
            """;

        string? capturedUri = null;
        var handler = new StubHandler((req, _) =>
        {
            capturedUri = req.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        using var http = new HttpClient(handler);
        var service = new AppUpdateService(http);

        UpdateCheckResult result = await service.CheckForUpdateAsync("hanif/waktu-sholat", new Version(1, 0, 0));

        Assert.Equal("https://api.github.com/repos/hanif/waktu-sholat/releases/latest", capturedUri);
        Assert.True(result.Succeeded);
        Assert.True(result.IsConfigured);
        Assert.True(result.UpdateAvailable);
        Assert.NotNull(result.Update);
        Assert.Equal(new Version(1, 2, 0), result.Update!.Version);
        Assert.Equal("https://github.com/hanif/waktu-sholat/releases/download/v1.2.0/WaktuSholat-Setup.exe", result.Update.DownloadUrl);
        Assert.Equal("ABCDEF1234567890", result.Update.Sha256);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ParsesCustomManifestAndDetectsUpToDate()
    {
        const string json = """
            {
              "version": "1.0.0",
              "downloadUrl": "https://updates.example.com/WaktuSholat-Setup.exe",
              "sha256": "1234",
              "notes": "Initial"
            }
            """;

        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        }));

        using var http = new HttpClient(handler);
        var service = new AppUpdateService(http);

        UpdateCheckResult result = await service.CheckForUpdateAsync(
            "https://updates.example.com/latest.json",
            new Version(1, 0, 0));

        Assert.True(result.Succeeded);
        Assert.False(result.UpdateAvailable);
        Assert.Null(result.Update);
    }

    [Fact]
    public async Task CheckForUpdateAsync_FallsBackToDirectLatestJsonWhenGitHubApiRateLimited()
    {
        const string manifestJson = """
            {
              "version": "1.4.2",
              "downloadUrl": "https://github.com/hanifqq/PauseForPrayer/releases/download/v1.4.2/WaktuSholat-Setup.exe",
              "sha256": "ABCDEF0123456789",
              "notes": "Pause For Prayer v1.4.2"
            }
            """;

        var handler = new StubHandler((req, _) =>
        {
            string url = req.RequestUri?.AbsoluteUri ?? string.Empty;
            if (url.Contains("api.github.com"))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            }

            if (url == "https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(manifestJson, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        var service = new AppUpdateService(http);

        UpdateCheckResult result = await service.CheckForUpdateAsync("hanifqq/PauseForPrayer", new Version(1, 4, 1));

        Assert.True(result.Succeeded);
        Assert.True(result.UpdateAvailable);
        Assert.NotNull(result.Update);
        Assert.Equal(new Version(1, 4, 2), result.Update!.Version);
        Assert.Equal("https://github.com/hanifqq/PauseForPrayer/releases/download/v1.4.2/WaktuSholat-Setup.exe", result.Update.DownloadUrl);
        Assert.Equal("ABCDEF0123456789", result.Update.Sha256);
    }

    [Fact]
    public async Task CheckForUpdateAsync_DirectLatestJsonFallsBackToGitHubApiOnNotFound()
    {
        const string apiJson = """
            {
              "tag_name": "v1.4.2",
              "body": "Release notes",
              "assets": [
                {
                  "name": "WaktuSholat-Setup.exe",
                  "browser_download_url": "https://github.com/hanifqq/PauseForPrayer/releases/download/v1.4.2/WaktuSholat-Setup.exe",
                  "digest": "sha256:9988776655"
                }
              ]
            }
            """;

        var handler = new StubHandler((req, _) =>
        {
            string url = req.RequestUri?.AbsoluteUri ?? string.Empty;
            if (url == "https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (url == "https://api.github.com/repos/hanifqq/PauseForPrayer/releases/latest")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(apiJson, Encoding.UTF8, "application/json")
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        using var http = new HttpClient(handler);
        var service = new AppUpdateService(http);

        UpdateCheckResult result = await service.CheckForUpdateAsync(
            "https://github.com/hanifqq/PauseForPrayer/releases/latest/download/latest.json",
            new Version(1, 4, 1));

        Assert.True(result.Succeeded);
        Assert.True(result.UpdateAvailable);
        Assert.NotNull(result.Update);
        Assert.Equal(new Version(1, 4, 2), result.Update!.Version);
        Assert.Equal("9988776655", result.Update.Sha256);
    }

    [Fact]
    public async Task DownloadUpdateAsync_VerifiesSha256AndRejectsCorruptPayload()
    {
        byte[] payload = Encoding.UTF8.GetBytes("installer-binary-stub");
        string expectedHash = ComputeHexSha256(payload);

        var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        }));

        string tempDir = Path.Combine(Path.GetTempPath(), "ws_upd_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var http = new HttpClient(handler);
            var service = new AppUpdateService(http);

            var validUpdate = new UpdateInfo(
                new Version(1, 1, 0),
                "1.1.0",
                "https://updates.example.com/WaktuSholat-Setup.exe",
                expectedHash,
                "Release");

            string downloadedPath = await service.DownloadUpdateAsync(validUpdate, tempDir);
            Assert.True(File.Exists(downloadedPath));
            Assert.Equal(payload, File.ReadAllBytes(downloadedPath));

            var corruptUpdate = new UpdateInfo(
                new Version(1, 1, 1),
                "1.1.1",
                "https://updates.example.com/WaktuSholat-Setup.exe",
                "0000000000000000000000000000000000000000000000000000000000000000",
                "Corrupt");

            await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadUpdateAsync(corruptUpdate, tempDir));
            Assert.False(File.Exists(Path.Combine(tempDir, "WaktuSholat-Setup-1.1.1.exe")));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    private static string ComputeHexSha256(byte[] data)
    {
        using var sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(data);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (byte b in hash)
        {
            sb.Append(b.ToString("x2"));
        }

        return sb.ToString();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _responder(request, cancellationToken);
    }
}
