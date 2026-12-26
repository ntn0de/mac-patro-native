using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Patro.Windows.Services;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Patro.Core;
using Forms = System.Windows.Forms;

namespace Patro.Windows;

public sealed class App : Application
{
    internal static readonly string LocalDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Patro");
    internal Preferences Preferences { get; private set; } = new();
    internal CalendarDataService Calendar { get; private set; } = null!;
    private Forms.NotifyIcon? tray;
    private CalendarWindow? calendarWindow;
    private Timer? midnight;
    private Mutex? instance;
    private bool ownsMutex;
    private System.Drawing.Icon? dateIcon;
    private NepaliDate? iconDate;
    private bool checkingUpdates;
    private EventWaitHandle? openRequest, quitRequest;
    private RegisteredWaitHandle? openWait, quitWait;

    [STAThread]
    public static void Main()
    {
        Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2);
        Forms.Application.EnableVisualStyles();
        new App().Run();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if (Array.Exists(e.Args, arg => arg == "--quit"))
        {
            try { using var request = EventWaitHandle.OpenExisting("Local\\Patro.Windows.Quit"); request.Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            Shutdown(); return;
        }
        // Keep the activation signal alive before either process can claim the mutex.
        openRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Patro.Windows.Open");
        instance = new Mutex(true, "Local\\Patro.Windows", out ownsMutex);
        if (!ownsMutex)
        {
            openRequest.Set(); Shutdown(); return;
        }
        quitRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Patro.Windows.Quit");
        openWait = ThreadPool.RegisterWaitForSingleObject(openRequest, (_, _) => Dispatcher.BeginInvoke(ShowCalendar), null, Timeout.Infinite, false);
        quitWait = ThreadPool.RegisterWaitForSingleObject(quitRequest, (_, _) => Dispatcher.BeginInvoke(() => Shutdown()), null, Timeout.Infinite, false);
        try
        {
            Directory.CreateDirectory(LocalDirectory);
            string settings = Path.Combine(LocalDirectory, "settings.json");
            if (File.Exists(settings)) Preferences = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(settings)) ?? new();
            Preferences.Validate();
        }
        catch (Exception ex) { Error("Could not load settings; defaults will be used.", ex); Preferences = new(); }
        string? sourceText = null;
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Patro.CalendarSource");
            if (stream is not null)
            {
                using var reader = new StreamReader(stream);
                sourceText = NormalizeCalendarSource(reader.ReadToEnd());
            }
        }
        catch (Exception) { sourceText = null; Error("Could not load built-in calendar updates. Bundled calendar data is still available."); }
        Calendar = CreateCalendar(sourceText);
        Calendar.DataUpdated += OnDataUpdated;
        tray = new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Application, Text = "Patro", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Patro", null, (_, _) => ShowCalendar());
        menu.Items.Add("Refresh calendar", null, async (_, _) => { ShowCalendar(); await calendarWindow!.RefreshAsync(true); });
        menu.Items.Add("Date converter", null, (_, _) => new ConverterWindow().Show());
        menu.Items.Add("Settings", null, (_, _) => new SettingsWindow(this).Show());
        menu.Items.Add("Check for updates", null, async (_, _) => await CheckForUpdatesAsync());
        menu.Items.Add("About Patro", null, (_, _) => MessageBox.Show($"Patro {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}\nNepali calendar for Windows — development port\nCalendar data may not be available for every supported year.", "About Patro"));
        menu.Items.Add("Quit", null, (_, _) => Shutdown());
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (_, args) => { if (args.Button == Forms.MouseButtons.Left) ShowCalendar(); };
        SystemEvents.TimeChanged += TimeChanged;
        SystemEvents.PowerModeChanged += PowerChanged;
        ResetMidnight();
        UpdateTray();
        if (!Array.Exists(e.Args, arg => arg == "--background")) ShowCalendar();
    }

    private void OnDataUpdated(int year) => Dispatcher.BeginInvoke(() => calendarWindow?.ReloadIfYear(year));
    private void TimeChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(RefreshDay);
    private void PowerChanged(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(RefreshDay); }
    private void RefreshDay() { calendarWindow?.DayChanged(); UpdateTray(); ResetMidnight(); }
    private void UpdateTray()
    {
        if (tray is null) return;
        if (NepaliCalendar.Today() is not { } today) { tray.Text = "Patro — date outside supported range"; return; }
        string text = "Patro · " + NepaliCalendar.Format(today);
        tray.Text = text.Length > 63 ? text[..63] : text;
        if (iconDate == today) return;
        var replacement = TrayDateIcon.Create(today);
        tray.Icon = replacement;
        dateIcon?.Dispose();
        dateIcon = replacement;
        iconDate = today;
    }
    internal async Task CheckForUpdatesAsync()
    {
        if (checkingUpdates) return;
        checkingUpdates = true;
        try
        {
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
            var result = await WindowsUpdateService.CheckAsync(current);
            if (result.ReleaseUrl is null) MessageBox.Show(result.Message, "Patro — Windows updates");
            else if (MessageBox.Show(result.Message + "\nOpen the Windows release page?", "Patro — Windows updates", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                Process.Start(new ProcessStartInfo(result.ReleaseUrl.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception) { Error("Could not check or open Windows updates. Please try again later."); }
        finally { checkingUpdates = false; }
    }
    private void ResetMidnight()
    {
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(345));
        var next = new DateTimeOffset(now.Date.AddDays(1), now.Offset);
        midnight?.Dispose();
        midnight = new Timer(_ => Dispatcher.BeginInvoke(RefreshDay), null, next - now + TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
    }
    internal void ShowCalendar()
    {
        calendarWindow ??= new CalendarWindow(this);
        calendarWindow.DayChanged();
        UpdateTray();
        var area = SystemParameters.WorkArea;
        calendarWindow.Left = Math.Max(area.Left, area.Right - calendarWindow.Width - 12);
        calendarWindow.Top = Math.Max(area.Top, area.Bottom - calendarWindow.Height - 12);
        calendarWindow.Show(); calendarWindow.Activate();
    }
    internal static string CacheDirectoryForSource(string? source) => Path.Combine(LocalDirectory, "CalendarData",
        source is null ? "offline" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))));
    private static CalendarDataService CreateCalendar(string? source) => new(
        CacheDirectoryForSource(source), Path.Combine(AppContext.BaseDirectory, "CalendarData"),
        source is null ? null : new Uri(source));

    internal static string? NormalizeCalendarSource(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("Enter an HTTPS calendar folder URL without embedded credentials, query parameters or fragments.");
        return uri.AbsoluteUri.TrimEnd('/') + "/";
    }
    internal void Save(Preferences value)
    {
        value.Validate();
        string path = Path.Combine(LocalDirectory, "settings.json");
        string temporary = path + ".tmp";
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        object? previous = key.GetValue("Patro");
        try
        {
            if (value.Startup) key.SetValue("Patro", "\"" + (Environment.ProcessPath ?? throw new InvalidOperationException("Executable path unavailable.")) + "\" --background");
            else key.DeleteValue("Patro", false);
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, path, true);
        }
        catch
        {
            if (previous is string command) key.SetValue("Patro", command); else key.DeleteValue("Patro", false);
            throw;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        Preferences = value;
        calendarWindow?.UpdateHeader();
        UpdateTray();
    }
    internal static void Error(string message, Exception? ex = null) => MessageBox.Show(message + (ex is null ? "" : "\n" + ex.Message), "Patro", MessageBoxButton.OK, MessageBoxImage.Warning);
    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.TimeChanged -= TimeChanged;
        SystemEvents.PowerModeChanged -= PowerChanged;
        midnight?.Dispose();
        openWait?.Unregister(null); quitWait?.Unregister(null);
        openRequest?.Dispose(); quitRequest?.Dispose();
        if (Calendar is not null) { Calendar.DataUpdated -= OnDataUpdated; Calendar.Dispose(); }
        if (tray is not null) { tray.Visible = false; tray.ContextMenuStrip?.Dispose(); tray.Dispose(); }
        dateIcon?.Dispose();
        if (ownsMutex) instance?.ReleaseMutex();
        instance?.Dispose();
        base.OnExit(e);
    }
}

public sealed class Preferences
{
    public string Format { get; set; } = "Day Month";
    public string Separator { get; set; } = " ";
    public bool NepalTime { get; set; }
    public bool Startup { get; set; }
    public string DateText(NepaliDate date) => Format switch
    {
        "Day" => NepaliCalendar.Digits(date.Day),
        "Day Month" => string.Join(Separator, NepaliCalendar.Digits(date.Day), NepaliCalendar.MonthName(date.Month)),
        _ => string.Join(Separator, NepaliCalendar.Digits(date.Day), NepaliCalendar.MonthName(date.Month), NepaliCalendar.Digits(date.Year))
    };
    public void Validate()
    {
        if (Format is not ("Day" or "Day Month" or "Day Month Year") || Separator is not (" " or "-"))
            throw new InvalidDataException("Invalid date display settings.");
    }
}
