using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Windows.Controls;
using System.Windows;
using Patro.Core;
using Patro.Windows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var date = new NepaliDate(2083, 1, 1);
        var settings = new Preferences();
        Check(settings.DateText(date) == "१ वैशाख", "default format");
        settings.Format = "Day";
        Check(settings.DateText(date) == "१", "day format");
        settings.Format = "Day Month Year"; settings.Separator = "-";
        Check(settings.DateText(date) == "१-वैशाख-२०८३", "full format and separator");
        settings.Validate();
        settings.Format = "invalid";
        try { settings.Validate(); throw new Exception("Invalid format accepted."); } catch (InvalidDataException) { }
        settings.Format = "Day"; settings.Separator = "/";
        try { settings.Validate(); throw new Exception("Invalid separator accepted."); } catch (InvalidDataException) { }

        Check(App.NormalizeCalendarSource(" https://example.test/calendar ") == "https://example.test/calendar/", "source URL normalization");
        Check(App.NormalizeCalendarSource(" ") is null, "offline source selection");
        Check(App.CacheDirectoryForSource("https://a.example.test/") != App.CacheDirectoryForSource("https://b.example.test/"), "separate source caches even with equal metadata timestamps");
        Check(App.CacheDirectoryForSource(null) != App.CacheDirectoryForSource("https://a.example.test/"), "offline cache is isolated from custom sources");
        foreach (var invalid in new[] { "http://example.test/", "file:///calendar", "https://user:password@example.test/", "https://example.test/?token=private", "https://example.test/#fragment" })
            try { App.NormalizeCalendarSource(invalid); throw new Exception("Unsafe or unsupported source accepted."); } catch (InvalidDataException) { }

        // The native icon and WPF controls cannot be exercised by the macOS cross-build.
        var application = new App();
        application.Preferences.NepalTime = false;
        string temporaryCache = Path.Combine(Path.GetTempPath(), "patro-layout-" + Guid.NewGuid());
        try
        {
            using var calendarData = new CalendarDataService(temporaryCache, temporaryCache);
            typeof(App).GetProperty("Calendar", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(application, calendarData);
            var calendar = new CalendarWindow(application);
            Check(calendar.Content is Viewbox && calendar.Width == 380 && calendar.Height <= 550, "compact calendar dimensions without scrolling");
            var viewbox = (Viewbox)calendar.Content;
            var root = (StackPanel)viewbox.Child;
            Check(!root.Children.OfType<ScrollViewer>().Any(), "calendar has no scroll container");
            var hero = ((DockPanel)root.Children[0]).Children.OfType<StackPanel>().Single();
            Check(hero.Children.OfType<TextBlock>().First().Text == "आज", "today header is always labelled in Nepali");
            var today = NepaliCalendar.Today()!.Value;
            var todayData = new YearData { LastUpdatedAt = 1, Data = new() { new MonthData { Month = today.Month, Days = new() {
                new DayData { IsHoliday = false, Day = NepaliCalendar.Digits(today.Day), DayInEn = today.Day.ToString(), En = "1", Tithi = "Today's tithi", Event = "Today's event" }
            } } } };
            typeof(CalendarWindow).GetField("todayData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(calendar, todayData);
            calendar.UpdateHeader();
            string[] TodayText() => hero.Children.OfType<TextBlock>().Concat(root.Children.OfType<TextBlock>()).Select(t => t.Text).ToArray();
            var originalToday = TodayText();
            var calendarPanel = (StackPanel)root.Children.OfType<Border>().Single().Child;
            var days = calendarPanel.Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single(g => g.Rows == 6);
            var otherDay = days.Children.OfType<Button>().First(b => b.Tag is NepaliDate d && d != today && d.Month == today.Month && d.Year == today.Year);
            Check(((string)otherDay.ToolTip).Contains(NepaliCalendar.Format((NepaliDate)otherDay.Tag)), "other dates retain tooltip details");
            otherDay.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(TodayText().SequenceEqual(originalToday), "clicking another date never changes today's date, tithi or event");
            var navigation = calendarPanel.Children.OfType<DockPanel>().Single().Children.OfType<StackPanel>().Single();
            navigation.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(TodayText().SequenceEqual(originalToday), "month navigation leaves the today header unchanged");
            var settingsWindow = new SettingsWindow(application);
            var settingsRoot = (StackPanel)((ScrollViewer)settingsWindow.Content).Content;
            Check(!settingsRoot.Children.OfType<TextBox>().Any(), "settings never exposes the built-in calendar URL");
            settingsWindow.Close();
            var events = root.Children.OfType<StackPanel>().Last();
            events.Children.Clear();
            for (int i = 0; i < 3; i++) events.Children.Add(new TextBlock { Text = "Upcoming event", FontSize = 12, Margin = new Thickness(0, 4, 0, 4) });
            viewbox.Measure(new Size(calendar.Width, calendar.Height));
            Check(viewbox.DesiredSize.Width <= 380 && viewbox.DesiredSize.Height <= 550, "calendar and three events fit compact layout without scrolling");
            calendar.Hide();
        }
        finally { if (Directory.Exists(temporaryCache)) Directory.Delete(temporaryCache, true); }
        for (int day = 1; day <= 31; day++)
        {
            using var icon = TrayDateIcon.Create(new NepaliDate(2083, 1, day));
            Check(icon.Handle != IntPtr.Zero && icon.Width == 32, "native date icon");
            using var bitmap = icon.ToBitmap();
            Check(bitmap.GetPixel(0, 0).ToArgb() == System.Drawing.Color.FromArgb(180, 35, 55).ToArgb(), $"day badge retains the original solid-red background (corner ARGB {bitmap.GetPixel(0, 0).ToArgb():X8})");
            int whitePixels = Enumerable.Range(0, 32).Sum(y => Enumerable.Range(0, 32).Count(x => {
                var pixel = bitmap.GetPixel(x, y); return pixel.R > 220 && pixel.G > 220 && pixel.B > 220;
            }));
            Check(whitePixels >= 12, "each day renders visible white digits");
        }
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            var converter = new ConverterWindow();
            Check(converter.Content is StackPanel && converter.Width > 0, "converter control creation");
            var controls = ((StackPanel)converter.Content).Children;
            var root = (StackPanel)converter.Content;
            root.Measure(new Size(358, double.PositiveInfinity));
            root.Arrange(new Rect(new Point(), root.DesiredSize));
            root.UpdateLayout();
            Check(converter.WindowStyle == WindowStyle.None, "custom converter chrome");
            foreach (var button in controls.OfType<Button>())
            {
                button.ApplyTemplate();
                var chrome = button.Template.FindName("Chrome", button) as Border;
                Check(chrome?.Child is ContentPresenter presenter && presenter.Content is not null, "custom button retains its label");
            }
            var inputs = controls.OfType<TextBox>().ToArray();
            inputs[0].Text = "2083-01-01";
            controls.OfType<Button>().Single(b => (string)b.Content == "BS → AD").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(inputs[1].Text == "2026-04-14", "AD formatting stays Gregorian under Thai culture");
            controls.OfType<Button>().Single(b => (string)b.Content == "AD → BS").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(inputs[0].Text == "2083-01-01", "converter roundtrip under Thai culture");
            converter.Close();
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
        Console.WriteLine("PASS: Windows preferences/source validation, compact non-scrolling calendar, contrasting tray badge, custom templates and converter culture/layout smoke checks.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
