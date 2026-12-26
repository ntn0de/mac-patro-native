using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Patro.Windows.Services;

public record WindowsUpdateResult(string Message, Uri? ReleaseUrl);

public static class WindowsUpdateService
{
    private const string RepositoryPath = "/ntn0de/mac-patro-native/releases/";
    private const string UnavailableMessage = "Could not check for Windows updates. Please try again later.";

    public static async Task<WindowsUpdateResult> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Patro-Windows/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        try
        {
            var releases = new List<JsonElement>();
            for (var page = 1; ; page++)
            {
                using var response = await client.GetAsync(
                    $"https://api.github.com/repos/ntn0de/mac-patro-native/releases?per_page=100&page={page}", cancellationToken);
                response.EnsureSuccessStatusCode();
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                    return new WindowsUpdateResult(UnavailableMessage, null);
                foreach (var release in document.RootElement.EnumerateArray())
                    releases.Add(release.Clone());
                if (document.RootElement.GetArrayLength() < 100)
                    return ParseReleases(JsonSerializer.Serialize(releases), currentVersion);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new WindowsUpdateResult(UnavailableMessage, null);
        }
        catch (JsonException)
        {
            return new WindowsUpdateResult(UnavailableMessage, null);
        }
        catch (HttpRequestException)
        {
            return new WindowsUpdateResult(UnavailableMessage, null);
        }
    }

    public static WindowsUpdateResult ParseReleases(string json, Version currentVersion)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return new WindowsUpdateResult(UnavailableMessage, null);

            Version? latest = null;
            Uri? releaseUrl = null;
            foreach (var release in document.RootElement.EnumerateArray())
            {
                if (release.ValueKind != JsonValueKind.Object ||
                    !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                    !release.TryGetProperty("prerelease", out var prerelease) || prerelease.ValueKind != JsonValueKind.False)
                    continue;

                var tag = StringProperty(release, "tag_name");
                if (tag is null || !Regex.IsMatch(tag, @"\Awindows-v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z") ||
                    !Version.TryParse(tag.Substring("windows-v".Length), out var version) ||
                    version <= new Version(currentVersion.Major, currentVersion.Minor, Math.Max(0, currentVersion.Build)) ||
                    (latest is not null && version <= latest) ||
                    !SafeGitHubUrl(StringProperty(release, "html_url"), RepositoryPath + "tag/" + tag, out var url) ||
                    !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var asset in assets.EnumerateArray())
                {
                    var name = StringProperty(asset, "name");
                    if (name is null || name.Contains('/') || name.Contains('\\') ||
                        !(name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                          name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                          name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)) ||
                        !SafeGitHubUrl(StringProperty(asset, "browser_download_url"),
                            RepositoryPath + "download/" + tag + "/" + Uri.EscapeDataString(name), out _))
                        continue;
                    latest = version;
                    releaseUrl = url;
                    break;
                }
            }

            return latest is null
                ? new WindowsUpdateResult("No newer Windows release has been published.", null)
                : new WindowsUpdateResult($"Windows version {latest} is available (you have {currentVersion}).", releaseUrl);
        }
        catch (JsonException)
        {
            return new WindowsUpdateResult(UnavailableMessage, null);
        }
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static bool SafeGitHubUrl(string? value, string path, out Uri? uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) && uri.IsDefaultPort &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 &&
        uri.AbsolutePath == path;
}
