using System.Text.Json;
using Patro.Windows.Services;

const string Root = "https://github.com/ntn0de/mac-patro-native/releases/";
int count = 0;
object Release(string tag = "windows-v1.2.4", bool draft = false, bool prerelease = false,
    string extension = ".zip", string? url = null, string? assetUrl = null) => new
{
    tag_name = tag, draft, prerelease,
    html_url = url ?? Root + "tag/" + tag,
    assets = new[] { new { name = "Patro" + extension, browser_download_url = assetUrl ?? Root + "download/" + tag + "/Patro" + extension } }
};
WindowsUpdateResult Parse(params object[] releases) => WindowsUpdateService.ParseReleases(JsonSerializer.Serialize(releases), new Version(1, 2, 3));
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    count++;
}
void NoUpdate(object release, string message)
{
    var result = Parse(release);
    Check(result.ReleaseUrl is null && result.Message == "No newer Windows release has been published.", message);
}

NoUpdate(Release("v99.0.0", extension: ".dmg"), "Mac-only release");
NoUpdate(Release(extension: ".dmg"), "Windows tag with only DMG");
NoUpdate(Release(draft: true), "draft");
NoUpdate(Release(prerelease: true), "prerelease");
NoUpdate(new { tag_name = "windows-v1.2.4", draft = false, prerelease = false, html_url = Root + "tag/windows-v1.2.4", assets = Array.Empty<object>() }, "no assets");
NoUpdate(new { tag_name = "windows-v1.2.4", html_url = Root + "tag/windows-v1.2.4" }, "missing publication flags");
foreach (var tag in new[] { "windows-v1.2", "windows-v1.2.4.0", "windows-v1.2.4-beta", "windows-v01.2.4", "windows-v9999999999999999.2.4", "windows-v1.2.4\n", "WINDOWS-v1.2.4" })
    NoUpdate(Release(tag), "malformed tag " + tag);
NoUpdate(Release("windows-v1.2.2"), "older version");
NoUpdate(Release("windows-v1.2.3"), "equal version");
foreach (var extension in new[] { ".zip", ".exe", ".msix", ".ZIP" })
    Check(Parse(Release(extension: extension)).ReleaseUrl?.AbsoluteUri == Root + "tag/windows-v1.2.4", "supported asset " + extension);
Check(Parse(Release("windows-v1.9.0"), Release("v99.0.0"), Release("windows-v1.10.0"), Release()).ReleaseUrl?.AbsoluteUri == Root + "tag/windows-v1.10.0", "numeric maximum independent of order and Mac versions");
foreach (var url in new[] {
    "https://github.com.evil.test/ntn0de/mac-patro-native/releases/tag/windows-v1.2.4",
    "http://github.com/ntn0de/mac-patro-native/releases/tag/windows-v1.2.4",
    "https://evil@github.com/ntn0de/mac-patro-native/releases/tag/windows-v1.2.4",
    Root + "tag/windows-v1.2.4?redirect=evil", Root + "tag/windows-v1.2.4#evil",
    "https://github.com:444/ntn0de/mac-patro-native/releases/tag/windows-v1.2.4",
    "https://github.com/other/repo/releases/tag/windows-v1.2.4", "file:///tmp/Patro.zip" })
    NoUpdate(Release(url: url), "unsafe release URL " + url);
foreach (var url in new[] { "https://evil.test/Patro.zip", Root + "download/windows-v1.2.4/Patro.dmg", "http://github.com/ntn0de/mac-patro-native/releases/download/windows-v1.2.4/Patro.zip", Root + "download/windows-v1.2.4/Patro.zip?evil=1" })
    NoUpdate(Release(assetUrl: url), "unsafe asset URL " + url);
Check(Parse(new { draft = false, prerelease = false, tag_name = 123 }, Release()).ReleaseUrl is not null, "malformed entry does not hide valid release");
foreach (var json in new[] { "not json", "{}", "null" })
    Check(WindowsUpdateService.ParseReleases(json, new Version(1, 2, 3)).Message.StartsWith("Could not check"), "malformed response");
Check(WindowsUpdateService.ParseReleases("[]", new Version(1, 2, 3)).ReleaseUrl is null, "empty list");
Check(WindowsUpdateService.ParseReleases(JsonSerializer.Serialize(new[] { Release("windows-v1.2.3") }), new Version(1, 2, 3, 0)).ReleaseUrl is null, "assembly revision is not a newer semantic release");
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try
{
    await WindowsUpdateService.CheckAsync(new Version(1, 2, 3), cancellation.Token);
    throw new Exception("Expected cancellation");
}
catch (OperationCanceledException) { count++; }
Console.WriteLine($"Passed {count} Windows update checks.");
