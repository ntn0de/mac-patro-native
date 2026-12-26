using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using Patro.Core;

return await RunAsync(args);

static async Task<int> RunAsync(string[] args)
{
    int? year = NepaliCalendar.Today()?.Year;
    string? temporary = null;
    int Fail(string reason)
    {
        Console.Error.WriteLine($"BS {year?.ToString() ?? "unavailable"}: failure — {reason}");
        return 1;
    }
    try
    {
        bool checkPackage = args.Length == 2 && args[0] == "--check-package";
        if (!checkPackage && (args.Length > 1 || (args.Length == 1 && args[0] != "--check")))
            return Fail("usage: dotnet run --project WindowsPatro/tools/Patro.CalendarData -c Release -- [--check | --check-package <payload-directory>]");
        if (year is null) return Fail("today is outside the supported calendar range");
        string directory = Path.GetFullPath("WindowsPatro/.calendar-data");
        if (!Directory.Exists("WindowsPatro/src/Patro.Core")) return Fail("run from the repository root");
        if (args.Length != 0)
        {
            using var offline = new CalendarDataService(directory, directory);
            if (!File.Exists(Path.Combine(directory, "calendar-source.txt")) ||
                NormalizeSource(await File.ReadAllTextAsync(Path.Combine(directory, "calendar-source.txt"))) is null)
                return Fail("generated default calendar source unavailable or invalid");
            var existing = await offline.LoadAsync(year.Value);
            if (existing is null) return Fail("current-year snapshot unavailable or invalid");
            if (checkPackage)
            {
                string payload = Path.GetFullPath(args[1]);
                if (Directory.EnumerateFiles(payload, "*", SearchOption.AllDirectories)
                    .Any(path => string.Equals(Path.GetFileName(path), "calendar-source.txt", StringComparison.OrdinalIgnoreCase)))
                    return Fail("package contains a loose calendar source");
                byte[] expected = await File.ReadAllBytesAsync(Path.Combine(directory, "calendar-source.txt"));
                using var assembly = File.OpenRead(Path.Combine(payload, "Patro.dll"));
                using var pe = new PEReader(assembly);
                var metadata = pe.GetMetadataReader();
                var resources = metadata.ManifestResources.Select(metadata.GetManifestResource)
                    .Where(resource => metadata.GetString(resource.Name) == "Patro.CalendarSource").ToArray();
                if (resources.Length != 1 || !resources[0].Implementation.IsNil)
                    return Fail("package embedded calendar source unavailable");
                var block = pe.GetSectionData(pe.PEHeaders.CorHeader!.ResourcesDirectory.RelativeVirtualAddress)
                    .GetReader(checked((int)resources[0].Offset), checked(expected.Length + sizeof(int)));
                if (block.ReadInt32() != expected.Length || !block.ReadBytes(expected.Length).AsSpan().SequenceEqual(expected))
                    return Fail("package embedded calendar source differs from prepared input");
                string snapshots = Path.Combine(payload, "CalendarData");
                using var packaged = new CalendarDataService(snapshots, snapshots);
                byte[] preparedSnapshot = await File.ReadAllBytesAsync(Path.Combine(directory, $"{year}.json"));
                byte[] packagedSnapshot = await File.ReadAllBytesAsync(Path.Combine(snapshots, $"{year}.json"));
                if (await packaged.LoadAsync(year.Value) is null || !packagedSnapshot.SequenceEqual(preparedSnapshot))
                    return Fail("package current-year snapshot unavailable, invalid or changed");
            }
            return Success(year.Value, existing);
        }

        string? source = Environment.GetEnvironmentVariable("REMOTE_URL");
        if (source is null)
        {
            const string config = "MacPatroNative/Sources/RemoteURL.swift";
            if (!File.Exists(config)) return Fail("source configuration unavailable");
            var match = Regex.Match(await File.ReadAllTextAsync(config), @"\burlString\s*=\s*""([^""\r\n]+)""");
            if (!match.Success) return Fail("source configuration has no quoted urlString");
            source = match.Groups[1].Value;
        }
        source = NormalizeSource(source);
        if (source is null) return Fail("source configuration must be an HTTPS folder URL without credentials, query or fragment");
        var uri = new Uri(source);

        temporary = Path.Combine(directory, ".download-" + Guid.NewGuid().ToString("N"));
        using var handler = new FeedDiagnosticsHandler();
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        using var service = new CalendarDataService(temporary, temporary, uri, client);
        var downloaded = await service.LoadAsync(year.Value, forceRefresh: true);
        if (downloaded is null) return Fail("current-year feed unavailable or invalid; " + handler.Summary);
        // Reload through Core so an unsuccessful cache write cannot be mistaken for a usable snapshot.
        using var verification = new CalendarDataService(temporary, temporary);
        // Await all verification reads before moving the file: Windows disallows renaming an open reader.
        var validated = await verification.LoadAsync(year.Value, forceRefresh: true);
        if (validated is null) return Fail("download validated but snapshot could not be saved");
        await File.WriteAllTextAsync(Path.Combine(temporary, "calendar-source.txt"), source);
        File.Move(Path.Combine(temporary, $"{year}.json"), Path.Combine(directory, $"{year}.json"), true);
        File.Move(Path.Combine(temporary, "calendar-source.txt"), Path.Combine(directory, "calendar-source.txt"), true);
        return Success(year.Value, validated);
    }
    catch (OperationCanceledException) { return Fail("request timed out or was cancelled"); }
    catch (HttpRequestException) { return Fail("network request failed"); }
    catch (IOException ex) { return Fail($"snapshot or configuration file could not be read or written (IO {ex.HResult:X8})"); }
    catch (UnauthorizedAccessException) { return Fail("snapshot or configuration file access denied"); }
    catch (Exception) { return Fail("unable to prepare current-year snapshot"); }
    finally
    {
        if (temporary is not null)
            try { Directory.Delete(temporary, true); }
            catch (Exception) { /* Cleanup must not expose configuration or request details. */ }
    }
}

static string? NormalizeSource(string? value)
{
    if (string.IsNullOrWhiteSpace(value) ||
        !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
        uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
        return null;
    return uri.AbsoluteUri.TrimEnd('/') + "/";
}

static int Success(int year, YearData data)
{
    Console.WriteLine($"BS {year}: success — validated {data.Data.Count} months, {data.Data.Sum(m => m.Days.Count)} days; month lengths: {string.Join(",", data.Data.OrderBy(m => m.Month).Select(m => m.Days.Count))}");
    return 0;
}

sealed class FeedDiagnosticsHandler : HttpClientHandler
{
    public string Summary { get; private set; } = "network request failed or timed out";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        Summary = $"HTTP {(int)response.StatusCode}";
        if (!response.IsSuccessStatusCode) return response;
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("data", out var months) || months.ValueKind != JsonValueKind.Array)
                Summary += "; data is not a month array";
            else
                Summary += $"; months={months.GetArrayLength()}; day counts=" + string.Join(",", months.EnumerateArray().Select(m =>
                    m.ValueKind == JsonValueKind.Object && m.TryGetProperty("days", out var days) && days.ValueKind == JsonValueKind.Array
                        ? days.GetArrayLength().ToString() : "invalid"));
        }
        catch (JsonException) { Summary += "; invalid JSON schema"; }
        return response;
    }
}
