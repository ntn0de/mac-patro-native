using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Patro.Core;

namespace Patro.Windows;

internal sealed class ConverterWindow : Window
{
    internal ConverterWindow()
    {
        UI.Style(this); Title = "Patro — Date converter"; Width = 390; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        var root = UI.Panel(); Content = root;
        root.Children.Add(UI.TitleBar(this, "Date converter"));
        root.Children.Add(UI.Text($"BS range: {NepaliCalendar.MinYear}–{NepaliCalendar.MaxYear}. Enter ASCII digits."));
        var today = NepaliCalendar.Today();
        root.Children.Add(UI.Text("BS date (YYYY-MM-DD)"));
        var bs = new TextBox { Text = today is { } n ? $"{n.Year:D4}-{n.Month:D2}-{n.Day:D2}" : "" };
        root.Children.Add(bs);
        root.Children.Add(UI.Text("AD date (YYYY-MM-DD)"));
        var ad = new TextBox { Text = today is { } t ? NepaliCalendar.ToGregorian(t)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "" };
        root.Children.Add(ad);
        var result = UI.Text();
        root.Children.Add(UI.Button("BS → AD", () =>
        {
            var parts = bs.Text.Split('-');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int y) || !int.TryParse(parts[1], out int m) || !int.TryParse(parts[2], out int d) || NepaliCalendar.ToGregorian(new NepaliDate(y, m, d)) is not { } converted)
            { result.Text = "Invalid or unsupported BS date."; return; }
            ad.Text = converted.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); result.Text = ad.Text + " AD";
        }));
        root.Children.Add(UI.Button("AD → BS", () =>
        {
            if (!DateOnly.TryParseExact(ad.Text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || NepaliCalendar.FromGregorian(date) is not { } converted)
            { result.Text = "Invalid or unsupported AD date."; return; }
            bs.Text = $"{converted.Year:D4}-{converted.Month:D2}-{converted.Day:D2}";
            result.Text = NepaliCalendar.Format(converted) + " BS";
        }));
        root.Children.Add(result);
        System.Windows.Automation.AutomationProperties.SetName(bs, "BS date YYYY-MM-DD");
        System.Windows.Automation.AutomationProperties.SetName(ad, "AD date YYYY-MM-DD");
    }
}

internal sealed class SettingsWindow : Window
{
    internal SettingsWindow(App app)
    {
        UI.Style(this); Title = "Patro — Settings"; Width = 400; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        MaxHeight = Math.Max(1, SystemParameters.WorkArea.Height - 24);
        var root = UI.Panel();
        Content = new ScrollViewer { Content = root, MaxHeight = MaxHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        root.Children.Add(UI.TitleBar(this, "Settings"));
        root.Children.Add(UI.Text("Date format"));
        var format = new ComboBox { ItemsSource = new[] { "Day", "Day Month", "Day Month Year" }, SelectedItem = app.Preferences.Format };
        root.Children.Add(format);
        root.Children.Add(UI.Text("Separator"));
        var separator = new ComboBox { ItemsSource = new[] { "Space", "Hyphen" }, SelectedIndex = app.Preferences.Separator == "-" ? 1 : 0 };
        root.Children.Add(separator);
        var time = new CheckBox { Content = "Show Nepal time", IsChecked = app.Preferences.NepalTime, Margin = new Thickness(0, 10, 0, 6) };
        var startup = new CheckBox { Content = "Launch at sign-in", IsChecked = app.Preferences.Startup };
        root.Children.Add(time); root.Children.Add(startup);
        root.Children.Add(UI.Muted("Calendar data"));
        root.Children.Add(UI.Text("Updates automatically from the built-in calendar feed. Bundled and cached data remain available offline."));
        var error = UI.Text(); UI.Brush(error, TextBlock.ForegroundProperty, "Accent"); root.Children.Add(error);
        root.Children.Add(UI.Button("Save", () =>
        {
            try
            {
                app.Save(new Preferences { Format = (string)format.SelectedItem, Separator = separator.SelectedIndex == 1 ? "-" : " ", NepalTime = time.IsChecked == true, Startup = startup.IsChecked == true });
                Close();
            }
            catch (Exception) { error.Text = "Could not save settings. Check file access and startup permissions, then try again."; }
        }));
        root.Children.Add(UI.Button("Check for Windows updates", async () => await app.CheckForUpdatesAsync()));
        System.Windows.Automation.AutomationProperties.SetName(format, "Date format");
        System.Windows.Automation.AutomationProperties.SetName(separator, "Separator");
    }
}
