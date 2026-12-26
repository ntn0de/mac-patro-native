using Patro.Core;
using System.Net;
using System.Text.Json;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
int count = 0;
for (int y = NepaliCalendar.MinYear; y <= NepaliCalendar.MaxYear; y++)
for (int m = 1; m <= 12; m++)
for (int d = 1; d <= NepaliCalendar.DaysInMonth(y, m); d++)
{
    var date = new NepaliDate(y, m, d);
    Check(NepaliCalendar.FromGregorian(NepaliCalendar.ToGregorian(date)!.Value) == date, $"roundtrip {date}"); count++;
}
using (var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/published-2083.json"))))
{
    var starts = fixture.RootElement.GetProperty("starts").EnumerateArray().Select(e => DateOnly.Parse(e.GetString()!)).ToArray();
    var lengths = fixture.RootElement.GetProperty("lengths").EnumerateArray().Select(e => e.GetInt32()).ToArray();
    for (int m = 1; m <= 12; m++)
    {
        Check(NepaliCalendar.DaysInMonth(2083, m) == lengths[m-1], "published length");
        Check(NepaliCalendar.ToGregorian(new(2083,m,1)) == starts[m-1], "published start");
        Check(NepaliCalendar.FromGregorian(starts[m-1]) == new NepaliDate(2083,m,1), "published reverse start");
        Check(NepaliCalendar.ToGregorian(new(2083,m,lengths[m-1])) == starts[m].AddDays(-1), "published end");
        Check(NepaliCalendar.FromGregorian(starts[m].AddDays(-1)) == new NepaliDate(2083,m,lengths[m-1]), "published reverse end");
        Check(NepaliCalendar.ToGregorian(new(2083,m,lengths[m-1]+1)) is null, "invalid day");
    }
    Check(NepaliCalendar.ToGregorian(new(2084,1,1)) == starts[12], "2084 boundary");
}
using (var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/swift-compatibility.json"))))
{
    int year = fixture.RootElement.GetProperty("minYear").GetInt32();
    foreach (var row in fixture.RootElement.GetProperty("encodedMonthLengths").EnumerateArray())
    {
        for (int month = 1; month <= 12; month++)
            Check(NepaliCalendar.DaysInMonth(year,month) == 29 + ((row.GetInt32() >> ((month-1)*2)) & 3), "Swift table compatibility");
        year++;
    }
    Check(year-1 == NepaliCalendar.MaxYear, "supported upper bound");
}
// Explicit Swift epoch compatibility anchors conversion independently of round trips.
Check(NepaliCalendar.ToGregorian(new(1970,1,1)) == new DateOnly(1913,4,13), "Swift epoch forward");
Check(NepaliCalendar.FromGregorian(new(1913,4,13)) == new NepaliDate(1970,1,1), "Swift epoch reverse");
Check(NepaliCalendar.ToGregorian(new(1969,1,1)) is null && NepaliCalendar.ToGregorian(new(2083,0,1)) is null && NepaliCalendar.ToGregorian(new(2083,1,0)) is null, "invalid date");
Check(NepaliCalendar.FromGregorian(new(1913,4,12)) is null && NepaliCalendar.FromGregorian(DateOnly.MaxValue) is null, "unsupported Gregorian");
Check(NepaliCalendar.Today(DateTimeOffset.Parse("2026-04-13T18:14:59Z")) == new NepaliDate(2082,12,30), "Kathmandu before midnight");
Check(NepaliCalendar.Today(DateTimeOffset.Parse("2026-04-13T18:15:00Z")) == new NepaliDate(2083,1,1), "Kathmandu midnight");
Check(NepaliCalendar.Digits(-2083) == "-२०८३" && NepaliCalendar.MonthName(0) == "", "display helpers");
Check(NepaliCalendar.Format(new(2083,1,1)) == "मङ्गलबार १, वैशाख २०८३", "full display");
var minimal = JsonSerializer.Deserialize<DayData>("""{"isHoliday":false,"day":"१","dayInEn":"1","en":"14"}""")!;
Check(minimal.Event == "" && minimal.Tithi is null, "optional JSON fields");
string root = Path.Combine(Path.GetTempPath(), "patro-tests-" + Guid.NewGuid());
string cache = Path.Combine(root,"cache"), bundle = Path.Combine(root,"bundle");
Directory.CreateDirectory(bundle);
YearData Make(long timestamp) => new() { LastUpdatedAt = timestamp, Data = Enumerable.Range(1,12).Select(m => new MonthData { Month=m, Days=Enumerable.Range(1,NepaliCalendar.DaysInMonth(2083,m)!.Value).Select(d => new DayData { IsHoliday=false, Day=NepaliCalendar.Digits(d), DayInEn=d.ToString(), En="14" }).ToList() }).ToList() };
try
{
    using (var resources = new CalendarDataService(Path.Combine(root,"resource-cache"), Path.Combine(AppContext.BaseDirectory,"bundled")))
    {
        var actual = await resources.LoadAsync(2082);
        Check(actual?.FindDay(new(2082,1,1)) is not null && actual.FindDay(new(2082,12,30)) is not null, "real bundled 2082 loads");
        // Bundled 2081 is a two-day placeholder, not a usable full-year calendar.
        Check(await resources.LoadAsync(2081) is null, "real bundled 2081 placeholder rejected");
        Check(!File.Exists(Path.Combine(root,"resource-cache","2081.json")), "placeholder not cached");
    }
    var padded = Make(1);
    padded.Data[0].Days[0] = new DayData { IsHoliday=false, Day="१", DayInEn="01", En="14" };
    await File.WriteAllTextAsync(Path.Combine(bundle,"2083.json"),JsonSerializer.Serialize(padded));
    using (var normalization = new CalendarDataService(Path.Combine(root,"padded-cache"),bundle))
        Check((await normalization.LoadAsync(2083))?.FindDay(new(2083,1,1))?.DayInEn == "01", "accepted padded day resolves");
    var bundled = Make(1);
    Check(bundled.FindDay(new(2083,1,1)) is not null && bundled.FindDay(new(2083,1,32)) is null, "FindDay");
    await File.WriteAllTextAsync(Path.Combine(bundle,"2083.json"),JsonSerializer.Serialize(bundled));
    var handler = new Handler(); using var http = new HttpClient(handler);
    using var service = new CalendarDataService(cache,bundle,new Uri("https://example.test/data"),http);
    handler.Body = "not json";
    Check((await service.LoadAsync(2083))?.LastUpdatedAt == 1, "invalid remote falls back to bundle");
    handler.Body = JsonSerializer.Serialize(Make(2));
    var updated = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    service.DataUpdated += y => updated.TrySetResult(y);
    Check((await service.LoadAsync(2083))?.LastUpdatedAt == 1, "cache hit");
    Check(await updated.Task.WaitAsync(TimeSpan.FromSeconds(5)) == 2083, "background notification");
    handler.Status = HttpStatusCode.ServiceUnavailable;
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 2, "force offline cache fallback");
    handler.Status = HttpStatusCode.OK;
    handler.Body = """{"last_updated_at":99,"data":[]}""";
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 2, "reject invalid shape");
    handler.Body = JsonSerializer.Serialize(Make(3));
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 3, "force refresh success");
    var duplicate = Make(4); duplicate.Data[1] = duplicate.Data[0]; handler.Body = JsonSerializer.Serialize(duplicate);
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 3, "reject duplicate months");
    var badDays = Make(4); badDays.Data[0].Days[1] = badDays.Data[0].Days[0]; handler.Body = JsonSerializer.Serialize(badDays);
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 3, "reject duplicate days");
    handler.Body = JsonSerializer.Serialize(Make(2));
    Check((await service.LoadAsync(2083,true))?.LastUpdatedAt == 3, "no timestamp rollback");
    using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
    try { await service.LoadAsync(2083,true,cancelled.Token); throw new Exception("cancellation swallowed"); } catch (OperationCanceledException) { }
    using (var stalledHandler = new StalledHandler())
    using (var stalledHttp = new HttpClient(stalledHandler))
    using (var stalled = new CalendarDataService(cache,bundle,new Uri("https://example.test/"),stalledHttp))
    {
        Check((await stalled.LoadAsync(2083))?.LastUpdatedAt == 3, "stalled initial cache hit");
        await stalledHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        for (int i = 0; i < 10; i++)
            Check((await stalled.LoadAsync(2083).WaitAsync(TimeSpan.FromSeconds(2)))?.LastUpdatedAt == 3, "cached load does not wait for HTTP");
        using var waiting = new CancellationTokenSource();
        var forced = stalled.LoadAsync(2083,true,waiting.Token);
        waiting.Cancel();
        try { await forced; throw new Exception("shared wait cancellation swallowed"); } catch (OperationCanceledException) { }
        Check(stalledHandler.Calls == 1, "refreshes coalesced per year");
        stalled.Dispose();
        await stalledHandler.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { await stalled.LoadAsync(2083); throw new Exception("disposed load accepted"); } catch (ObjectDisposedException) { }
    }
    using (var sharedHandler = new StalledHandler { Body = JsonSerializer.Serialize(Make(4)) })
    using (var sharedHttp = new HttpClient(sharedHandler))
    using (var sharedService = new CalendarDataService(cache,bundle,new Uri("https://example.test/"),sharedHttp))
    {
        var first = sharedService.LoadAsync(2083,true);
        await sharedHandler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = sharedService.LoadAsync(2083,true);
        using var abandoned = new CancellationTokenSource();
        var cancelledWait = sharedService.LoadAsync(2083,true,abandoned.Token);
        abandoned.Cancel();
        try { await cancelledWait; throw new Exception("coalesced cancellation swallowed"); } catch (OperationCanceledException) { }
        sharedHandler.Release.TrySetResult();
        Check((await first)?.LastUpdatedAt == 4 && (await second)?.LastUpdatedAt == 4, "shared refresh survives caller cancellation");
        Check(sharedHandler.Calls == 1, "forced refreshes coalesced");
        Check(JsonSerializer.Deserialize<YearData>(await File.ReadAllTextAsync(Path.Combine(cache,"2083.json")))?.LastUpdatedAt == 4, "atomic refresh persisted");
        Check(!Directory.EnumerateFiles(cache,"*.tmp").Any(), "no temporary writes remain");
    }
    handler.WaitForCancellation = true;
    using var during = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
    try { await service.LoadAsync(2083,true,during.Token); throw new Exception("in-flight cancellation swallowed"); } catch (OperationCanceledException) { }
    using var offline = new CalendarDataService(cache,bundle);
    Check((await offline.LoadAsync(2083,true))?.LastUpdatedAt == 4, "offline persisted cache");
    await File.WriteAllTextAsync(Path.Combine(cache,"2083.json"), "corrupt");
    Check((await offline.LoadAsync(2083,true))?.LastUpdatedAt == 1, "corrupt cache bundled fallback");
    await File.WriteAllTextAsync(Path.Combine(bundle,"2083.json"), JsonSerializer.Serialize(Make(5)));
    Check((await offline.LoadAsync(2083,true))?.LastUpdatedAt == 5, "new package snapshot updates older offline cache");
    await File.WriteAllTextAsync(Path.Combine(bundle,"2083.json"), JsonSerializer.Serialize(Make(1)));
    Check((await offline.LoadAsync(2083,true))?.LastUpdatedAt == 5, "older package snapshot cannot roll back offline cache");
    Check(await offline.LoadAsync(2082,true) is null, "missing all data");
    string blocked = Path.Combine(root,"blocked"); await File.WriteAllTextAsync(blocked,"file");
    using var unwritable = new CalendarDataService(blocked,bundle);
    Check((await unwritable.LoadAsync(2083))?.LastUpdatedAt == 1, "cache write failure preserves usable data");
}
finally { Directory.Delete(root,true); }
Console.WriteLine($"PASS: {count} supported dates round-tripped; published boundaries, Swift compatibility, display, JSON, HTTP/cache/offline/cancellation checks.");

sealed class Handler : HttpMessageHandler
{
    public string Body = "";
    public HttpStatusCode Status = HttpStatusCode.OK;
    public bool WaitForCancellation;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (WaitForCancellation) await Task.Delay(Timeout.Infinite,token);
        return new HttpResponseMessage(Status) { Content = new StringContent(Body) };
    }
}

sealed class StalledHandler : HttpMessageHandler
{
    public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource Cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string Body = "";
    public int Calls;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Interlocked.Increment(ref Calls);
        Started.TrySetResult();
        try { await Release.Task.WaitAsync(token); }
        finally { if (token.IsCancellationRequested) Cancelled.TrySetResult(); }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body) };
    }
}
