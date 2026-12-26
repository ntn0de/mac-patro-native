using System;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using Patro.Core;

namespace Patro.Windows;

internal sealed class CalendarWindow : Window
{
    private readonly App app;
    private readonly TextBlock header = UI.Text();
    private readonly TextBlock monthLabel = UI.Text();
    private readonly TextBlock details = UI.Text();
    private readonly TextBlock secondary = UI.Muted();
    private readonly StackPanel upcoming = new();
    private readonly UniformGrid grid = new() { Columns = 7, Rows = 6 };
    private readonly Button previous;
    private readonly Button next;
    private NepaliDate selected;
    private NepaliDate? lastToday;
    private int year;
    private int month;
    private YearData? data;
    private YearData? todayData;
    private int request;
    private readonly System.Windows.Threading.DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };

    internal CalendarWindow(App app)
    {
        this.app = app;
        UI.Style(this);
        Width = 380; Height = Math.Min(550, Math.Max(1, SystemParameters.WorkArea.Height - 24));
        ShowInTaskbar = false;
        var root = new StackPanel { Width = 356, Margin = new Thickness(12) };
        Content = new Viewbox { Child = root, StretchDirection = StretchDirection.DownOnly, VerticalAlignment = VerticalAlignment.Top };
        var hero = new StackPanel();
        var todayLine = new DockPanel();
        var copy = UI.Button("Copy", () => { try { Clipboard.SetText(header.Text + "\n" + secondary.Text); } catch (Exception ex) { App.Error("Could not copy date.", ex); } });
        System.Windows.Automation.AutomationProperties.SetName(copy, "Copy today's date");
        DockPanel.SetDock(copy, Dock.Right); todayLine.Children.Add(copy);
        var close = UI.Button("×", Close);
        System.Windows.Automation.AutomationProperties.SetName(close, "Close");
        todayLine.Children.Insert(0, close); DockPanel.SetDock(close, Dock.Right);
        header.FontSize = 18; header.FontWeight = FontWeights.SemiBold;
        header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        secondary.FontSize = 12; details.FontSize = 12;
        foreach (var line in new[] { header, secondary, details })
        {
            line.Margin = new Thickness(0);
            line.TextWrapping = TextWrapping.NoWrap;
            line.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        var aaja = UI.Muted("आज"); aaja.FontSize = 11; aaja.Margin = new Thickness(0);
        hero.Children.Add(aaja); hero.Children.Add(header); hero.Children.Add(secondary);
        todayLine.Children.Add(hero); root.Children.Add(todayLine);
        details.Margin = new Thickness(0, 2, 0, 6);
        root.Children.Add(details);
        var calendar = new StackPanel();
        var navigation = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
        previous = UI.Button("‹", () => Navigate(-1)); previous.ToolTip = "Previous month";
        next = UI.Button("›", () => Navigate(1)); next.ToolTip = "Next month";
        System.Windows.Automation.AutomationProperties.SetName(previous, "Previous month");
        System.Windows.Automation.AutomationProperties.SetName(next, "Next month");
        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        controls.Children.Add(previous); controls.Children.Add(UI.Button("Today", GoToday)); controls.Children.Add(next);
        DockPanel.SetDock(controls, Dock.Right); navigation.Children.Add(controls);
        monthLabel.FontSize = 16; monthLabel.FontWeight = FontWeights.SemiBold; monthLabel.VerticalAlignment = VerticalAlignment.Center;
        navigation.Children.Add(monthLabel); calendar.Children.Add(navigation);
        var weekdays = new UniformGrid { Columns = 7 };
        foreach (var day in new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" })
        {
            var label = UI.Muted(day); label.FontSize = 11; label.TextAlignment = TextAlignment.Center;
            if (day == "Sat") UI.Brush(label, TextBlock.ForegroundProperty, "Accent");
            weekdays.Children.Add(label);
        }
        calendar.Children.Add(weekdays); calendar.Children.Add(grid); root.Children.Add(UI.Card(calendar));
        var toolbar = new DockPanel();
        var settings = UI.Button("⚙", () => new SettingsWindow(app).Show());
        settings.ToolTip = "Settings";
        System.Windows.Automation.AutomationProperties.SetName(settings, "Settings");
        var refresh = UI.Button("↻", async () => await RefreshAsync(true));
        refresh.ToolTip = "Refresh calendar";
        System.Windows.Automation.AutomationProperties.SetName(refresh, "Refresh calendar");
        foreach (var action in new[] { settings, refresh, UI.Button("Date converter", () => new ConverterWindow().Show()) })
        {
            DockPanel.SetDock(action, Dock.Right); toolbar.Children.Add(action);
        }
        var heading = UI.Muted("Upcoming events"); heading.VerticalAlignment = VerticalAlignment.Center;
        toolbar.Children.Add(heading); root.Children.Add(toolbar); root.Children.Add(upcoming);
        Closing += HideOnClose;
        Deactivated += (_, _) => Hide();
        clock.Tick += (_, _) => UpdateHeader();
        IsVisibleChanged += (_, _) => UpdateHeader();
        GoToday();
    }
    private void HideOnClose(object? sender, CancelEventArgs e) { e.Cancel = true; Hide(); }
    internal void DayChanged()
    {
        var today = NepaliCalendar.Today();
        if (today != lastToday) { todayData = null; GoToday(); }
        UpdateHeader();
    }
    internal void UpdateHeader()
    {
        var settings = app.Preferences;
        var today = NepaliCalendar.Today();
        clock.IsEnabled = IsVisible && today is not null && settings.NepalTime;
        if (today is not { } date)
        {
            header.Text = "Outside supported range"; secondary.Text = ""; details.Text = ""; return;
        }
        header.Text = settings.DateText(date);
        header.ToolTip = NepaliCalendar.Format(date);
        secondary.Text = NepaliCalendar.ToGregorian(date)?.ToString("ddd, d MMM yyyy", CultureInfo.InvariantCulture);
        if (settings.NepalTime) secondary.Text += " · " + DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(345)).ToString("HH:mm:ss 'NPT'", CultureInfo.InvariantCulture);
        var detail = todayData?.FindDay(date);
        details.Text = detail is null ? "Today's event data unavailable." : detail.Tithi
            + (string.IsNullOrWhiteSpace(detail.Event) || detail.Event == "--" ? "" : " · " + detail.Event)
            + (detail.IsHoliday ? " · Holiday" : "");
        details.ToolTip = details.Text;
    }
    private void GoToday()
    {
        lastToday = NepaliCalendar.Today();
        selected = lastToday ?? new NepaliDate(NepaliCalendar.MinYear, 1, 1);
        year = selected.Year; month = selected.Month;
        _ = RefreshAsync();
    }
    private void Navigate(int delta)
    {
        int index = year * 12 + month - 1 + delta;
        int targetYear = index / 12;
        if (targetYear < NepaliCalendar.MinYear || targetYear > NepaliCalendar.MaxYear) return;
        year = targetYear; month = index % 12 + 1; selected = new NepaliDate(year, month, 1);
        _ = RefreshAsync();
    }
    internal void ReloadIfYear(int updatedYear) { if (updatedYear == year || updatedYear == NepaliCalendar.Today()?.Year) _ = RefreshAsync(); }
    internal async Task RefreshAsync(bool force = false)
    {
        int version = ++request;
        int loadingYear = year;
        data = null; upcoming.Children.Clear(); Draw();
        try
        {
            var loaded = await app.Calendar.LoadAsync(loadingYear, force);
            if (version != request) return;
            data = loaded;
            Draw();
            await DrawUpcomingAsync(version, force);
        }
        catch (Exception) { if (version == request) upcoming.Children.Add(UI.Text("Calendar data unavailable. Try refreshing.")); }
    }
    private void Draw()
    {
        UpdateHeader();
        monthLabel.Text = NepaliCalendar.MonthName(month) + " " + NepaliCalendar.Digits(year);
        previous.IsEnabled = year > NepaliCalendar.MinYear || month > 1;
        next.IsEnabled = year < NepaliCalendar.MaxYear || month < 12;
        NepaliDate? focused = null;
        foreach (var child in grid.Children)
            if (child is Button { IsKeyboardFocusWithin: true, Tag: NepaliDate date }) { focused = date; break; }
        grid.Children.Clear();
        var first = NepaliCalendar.ToGregorian(new NepaliDate(year, month, 1));
        int offset = first is { } start ? (int)start.DayOfWeek : 0;
        for (int i = 0; i < 42; i++)
        {
            if (first is not { } startDate || NepaliCalendar.FromGregorian(startDate.AddDays(i - offset)) is not { } date) { grid.Children.Add(new Border()); continue; }
            bool inMonth = date.Year == year && date.Month == month;
            var info = date.Year == year ? data?.FindDay(date) : date.Year == NepaliCalendar.Today()?.Year ? todayData?.FindDay(date) : null;
            var ad = NepaliCalendar.ToGregorian(date);
            bool today = date == NepaliCalendar.Today();
            bool holiday = info?.IsHoliday == true || ad?.DayOfWeek == DayOfWeek.Saturday;
            string description = NepaliCalendar.Format(date) + " · AD " + ad?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var primary = UI.Text(NepaliCalendar.Digits(date.Day)); primary.FontSize = 17; primary.FontWeight = today ? FontWeights.Bold : FontWeights.Medium; primary.TextAlignment = TextAlignment.Center; primary.Margin = new Thickness(0);
            var small = UI.Text(ad?.Day.ToString(CultureInfo.InvariantCulture) ?? ""); small.FontSize = 9; small.TextAlignment = TextAlignment.Center; small.Margin = new Thickness(0);
            UI.Brush(primary, TextBlock.ForegroundProperty, today ? "OnAccent" : holiday && inMonth ? "Accent" : "Ink");
            UI.Brush(small, TextBlock.ForegroundProperty, today ? "OnAccent" : "Muted");
            content.Children.Add(primary); content.Children.Add(small);
            var cell = UI.Button("", () => SelectDate(date));
            cell.Tag = date;
            cell.Content = content; cell.Height = 39; cell.MinHeight = 39; cell.Padding = new Thickness(0); cell.Margin = new Thickness(2, 1, 2, 1);
            cell.ToolTip = description + (holiday ? " · Holiday" : "") + "\n" + info?.Event + "\n" + info?.Tithi;
            System.Windows.Automation.AutomationProperties.SetName(cell, (string)cell.ToolTip + (today ? " · Today" : "") + (date == selected ? " · Selected" : ""));
            if (today) UI.Brush(cell, Control.BackgroundProperty, "Today");
            if (date == selected) { cell.BorderThickness = new Thickness(2); UI.Brush(cell, Control.BorderBrushProperty, today ? "Ink" : "Accent"); }
            if (!inMonth && !today)
            {
                UI.Brush(primary, TextBlock.ForegroundProperty, "Muted");
                primary.FontWeight = FontWeights.Normal;
                if (SystemParameters.HighContrast) cell.FontStyle = FontStyles.Italic;
            }
            grid.Children.Add(cell);
        }
        System.Diagnostics.Debug.Assert(grid.Children.Count == 42, "Calendar must always contain six complete weeks.");
        if (focused is { } focusedDate)
            foreach (var child in grid.Children)
                if (child is Button { Tag: NepaliDate date } button && date == focusedDate) { button.Focus(); break; }
    }
    private void SelectDate(NepaliDate date)
    {
        selected = date;
        if (year != date.Year || month != date.Month) { year = date.Year; month = date.Month; _ = RefreshAsync(); }
        else Draw();
        foreach (var child in grid.Children)
            if (child is Button { Tag: NepaliDate value } button && value == date) { button.Focus(); break; }
    }
    private async Task DrawUpcomingAsync(int version, bool force)
    {
        var today = NepaliCalendar.Today();
        if (today is null || NepaliCalendar.ToGregorian(today.Value) is not { } start) return;
        var events = today.Value.Year == year ? data : await app.Calendar.LoadAsync(today.Value.Year, force);
        if (version != request) return;
        if (events is null) return;
        todayData = events;
        UpdateHeader();
        int shown = 0;
        for (int i = 0; i < 366; i++)
        {
            var ad = start.AddDays(i);
            if (NepaliCalendar.FromGregorian(ad) is not { } bs || bs.Year != today.Value.Year) break;
            var day = events.FindDay(bs);
            if (day is null || string.IsNullOrWhiteSpace(day.Event) || day.Event == "--") continue;
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var dateLabel = UI.Muted(NepaliCalendar.Digits(bs.Day) + " " + NepaliCalendar.MonthName(bs.Month)); dateLabel.Width = 82; dateLabel.FontSize = 11; row.Children.Add(dateLabel);
            var eventLabel = UI.Text(day.Event); eventLabel.FontSize = 12; eventLabel.TextWrapping = TextWrapping.NoWrap; eventLabel.TextTrimming = TextTrimming.CharacterEllipsis; eventLabel.ToolTip = day.Event; row.Children.Add(eventLabel); upcoming.Children.Add(row);
            if (++shown == 3) break;
        }
        if (shown == 0) upcoming.Children.Add(UI.Text("No upcoming events in available data."));
    }
}
