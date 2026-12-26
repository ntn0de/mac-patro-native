using System.Globalization;
using System.Text.Json;
namespace Patro.Core;

public sealed class CalendarDataService : IDisposable
{
    private readonly string cacheDirectory, bundledDirectory;
    private readonly Uri? remoteBase;
    private readonly HttpClient client;
    private readonly bool ownsClient;
    private readonly CancellationTokenSource lifetime = new();
    private readonly SemaphoreSlim gate = new(1);
    private readonly Dictionary<int, Task<YearData?>> refreshes = new();
    private bool disposed;
    public event Action<int>? DataUpdated;

    public CalendarDataService(string cacheDirectory, string bundledDirectory, Uri? remoteBase = null, HttpClient? httpClient = null)
    {
        this.cacheDirectory = cacheDirectory;
        this.bundledDirectory = bundledDirectory;
        if (remoteBase is not null && (!remoteBase.IsAbsoluteUri || remoteBase.Scheme is not ("https" or "http")))
            throw new ArgumentException("Remote base must be an absolute HTTP(S) URI.", nameof(remoteBase));
        this.remoteBase = remoteBase is null ? null : new Uri(remoteBase.AbsoluteUri.TrimEnd('/') + "/");
        client = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        ownsClient = httpClient is null;
    }

    public async Task<YearData?> LoadAsync(int year, bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        lock (refreshes) ObjectDisposedException.ThrowIf(disposed, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (NepaliCalendar.DaysInMonth(year, 1) is null) return null;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.Token);
        var cached = await ReadAsync(Path.Combine(cacheDirectory, $"{year}.json"), year, linked.Token).ConfigureAwait(false);
        var refresh = GetRefresh(year);
        if (cached is not null && !forceRefresh) return cached;
        return await refresh.WaitAsync(linked.Token).ConfigureAwait(false);
    }

    private Task<YearData?> GetRefresh(int year)
    {
        lock (refreshes)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (refreshes.TryGetValue(year, out var existing)) return existing;
            var task = RefreshAsync(year);
            refreshes.Add(year, task);
            _ = ObserveAsync(task);
            return task;
        }
    }

    private static async Task ObserveAsync(Task task)
    {
        // Observe faults even when all callers returned cached data or cancelled their waits.
        try { await task.ConfigureAwait(false); }
        catch (Exception) { }
    }

    private async Task<YearData?> RefreshAsync(int year)
    {
        // Yield so the task is registered before its finally removes it.
        await Task.Yield();
        var token = lifetime.Token;
        try
        {
            var fresh = remoteBase is null
                ? await ReadAsync(Path.Combine(bundledDirectory, $"{year}.json"), year, token).ConfigureAwait(false)
                : await FetchAsync(year, token).ConfigureAwait(false);
            bool updated = false;
            YearData? result;
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var cached = await ReadAsync(Path.Combine(cacheDirectory, $"{year}.json"), year, token).ConfigureAwait(false);
                result = cached;
                if (fresh is not null && (cached is null || fresh.LastUpdatedAt > cached.LastUpdatedAt))
                {
                    updated = await SaveAsync(year, fresh, token).ConfigureAwait(false);
                    result = fresh;
                }
                if (result is null)
                {
                    result = await ReadAsync(Path.Combine(bundledDirectory, $"{year}.json"), year, token).ConfigureAwait(false);
                    if (result is not null) await SaveAsync(year, result, token).ConfigureAwait(false);
                }
            }
            finally { gate.Release(); }
            if (updated && !token.IsCancellationRequested) DataUpdated?.Invoke(year);
            return result;
        }
        finally { lock (refreshes) refreshes.Remove(year); }
    }

    private static bool Valid(YearData value, int year)
    {
        if (value.LastUpdatedAt <= 0 || value.Data is null || value.Data.Count != 12) return false;
        var months = new HashSet<int>();
        foreach (var month in value.Data)
        {
            if (month is null || !months.Add(month.Month) || NepaliCalendar.DaysInMonth(year, month.Month) is not int length || month.Days is null || month.Days.Count != length) return false;
            var days = new HashSet<int>();
            foreach (var day in month.Days)
                if (day is null || string.IsNullOrWhiteSpace(day.Day) || string.IsNullOrWhiteSpace(day.En) ||
                    !int.TryParse(day.DayInEn, NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1 || number > length || !days.Add(number)) return false;
        }
        return true;
    }
    private static YearData? Decode(string json, int year)
    {
        var value = JsonSerializer.Deserialize<YearData>(json);
        return value is not null && Valid(value, year) ? value : null;
    }
    private static async Task<YearData?> ReadAsync(string path, int year, CancellationToken token)
    {
        try { return Decode(await File.ReadAllTextAsync(path, token).ConfigureAwait(false), year); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    private async Task<YearData?> FetchAsync(int year, CancellationToken token)
    {
        if (remoteBase is null) return null;
        try { return Decode(await client.GetStringAsync(new Uri(remoteBase, $"{year}.json"), token).ConfigureAwait(false), year); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; } // HTTP timeout, not caller cancellation.
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException) { return null; }
    }
    private async Task<bool> SaveAsync(int year, YearData data, CancellationToken token)
    {
        string? temporary = null;
        try
        {
            Directory.CreateDirectory(cacheDirectory);
            string path = Path.Combine(cacheDirectory, $"{year}.json");
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(data), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        finally
        {
            if (temporary is not null)
                try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
    public void Dispose()
    {
        lock (refreshes)
        {
            if (disposed) return;
            disposed = true;
        }
        lifetime.Cancel();
        if (ownsClient) client.Dispose();
    }
}
