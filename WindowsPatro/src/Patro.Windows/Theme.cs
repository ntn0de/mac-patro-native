using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace Patro.Windows;

internal static class UI
{
    internal static StackPanel Panel() => new() { Margin = new Thickness(16) };
    internal static TextBlock Text(string text = "") => new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
    internal static void Brush(DependencyObject target, DependencyProperty property, string key) => ((FrameworkElement)target).SetResourceReference(property, key);
    internal static TextBlock Muted(string text = "") { var label = Text(text); Brush(label, TextBlock.ForegroundProperty, "Muted"); return label; }
    internal static Button Button(string text, Action action)
    {
        var button = new Button { Content = text, Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6), MinHeight = 30 };
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => action();
        return button;
    }
    internal static Border Card(UIElement content) { var card = new Border { Child = content, CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(1) }; Brush(card, Border.BackgroundProperty, "Card"); Brush(card, Border.BorderBrushProperty, "Line"); return card; }
    internal static DockPanel TitleBar(Window window, string title, Action? settings = null)
    {
        var bar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 10) };
        var close = Button("×", window.Close); close.ToolTip = "Close"; AutomationProperties.SetName(close, "Close"); DockPanel.SetDock(close, Dock.Right); bar.Children.Add(close);
        if (settings is not null) { var gear = Button("⚙", settings); gear.ToolTip = "Settings"; AutomationProperties.SetName(gear, "Settings"); DockPanel.SetDock(gear, Dock.Right); bar.Children.Add(gear); }
        var brand = Text(title); Brush(brand, TextBlock.ForegroundProperty, "Accent"); brand.FontSize = 17; brand.FontWeight = FontWeights.SemiBold; brand.VerticalAlignment = VerticalAlignment.Center;
        brand.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); }; bar.Children.Add(brand);
        return bar;
    }
    internal static void Style(Window window)
    {
        window.Title = "Patro"; window.FontFamily = new FontFamily("Segoe UI"); window.FontSize = 13;
        window.WindowStyle = WindowStyle.None; window.ResizeMode = ResizeMode.NoResize;
        window.SnapsToDevicePixels = true; window.UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(12) });
        Brush(window, Control.BackgroundProperty, "Surface"); Brush(window, Control.ForegroundProperty, "Ink");
        // Templates remain native WPF controls, with no transparent layered window.
        var button = new Style(typeof(Button));
        button.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        button.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        button.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        button.Setters.Add(new Setter(Control.ForegroundProperty, new System.Windows.DynamicResourceExtension("Ink")));
        button.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
        var border = new FrameworkElementFactory(typeof(Border)); border.Name = "Chrome";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter)); presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center); presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; hover.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Accent"), "Chrome")); template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true }; focus.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Focus"), "Chrome")); focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "Chrome")); template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false }; disabled.Setters.Add(new Setter(UIElement.OpacityProperty, .38)); template.Triggers.Add(disabled);
        button.Setters.Add(new Setter(Control.TemplateProperty, template)); window.Resources[typeof(Button)] = button;
        var choices = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse("""
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style TargetType="TextBox">
                <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
                <Setter Property="Background" Value="{DynamicResource Card}"/>
                <Setter Property="BorderBrush" Value="{DynamicResource Line}"/>
                <Setter Property="Padding" Value="9,7"/>
                <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox">
                  <Border Name="InputBorder" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6" Padding="{TemplateBinding Padding}"><ScrollViewer Name="PART_ContentHost"/></Border>
                  <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="InputBorder" Property="BorderBrush" Value="{DynamicResource Focus}"/></Trigger></ControlTemplate.Triggers>
                </ControlTemplate></Setter.Value></Setter>
              </Style>
              <Style TargetType="ComboBox">
                <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
                <Setter Property="Margin" Value="0,3,0,9"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ComboBox">
                      <Grid>
                        <ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}">
                          <ToggleButton.Template>
                            <ControlTemplate TargetType="ToggleButton">
                              <Border Background="{DynamicResource Card}" BorderBrush="{DynamicResource Line}" BorderThickness="1" CornerRadius="6" Padding="10,7">
                                <TextBlock Text="⌄" Foreground="{DynamicResource Ink}" HorizontalAlignment="Right"/>
                              </Border>
                            </ControlTemplate>
                          </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter Content="{TemplateBinding SelectionBoxItem}" Margin="10,7,30,7" IsHitTestVisible="False"/>
                        <Popup Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" Placement="Bottom" AllowsTransparency="False" Focusable="False">
                          <Border Background="{DynamicResource Card}" BorderBrush="{DynamicResource Line}" BorderThickness="1" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" Padding="4">
                            <ScrollViewer MaxHeight="240"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer>
                          </Border>
                        </Popup>
                        <Border Name="FocusRing" BorderBrush="{DynamicResource Focus}" BorderThickness="2" CornerRadius="6" Visibility="Collapsed" IsHitTestVisible="False"/>
                      </Grid>
                      <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="FocusRing" Property="Visibility" Value="Visible"/></Trigger></ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
              <Style TargetType="ComboBoxItem">
                <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
                <Setter Property="Background" Value="Transparent"/>
                <Setter Property="Padding" Value="8,6"/>
                <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem">
                  <Border Background="{TemplateBinding Background}" CornerRadius="4" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsHighlighted" Value="True"><Setter Property="Background" Value="{DynamicResource Today}"/><Setter Property="Foreground" Value="{DynamicResource OnAccent}"/></Trigger>
                    <Trigger Property="IsSelected" Value="True"><Setter Property="FontWeight" Value="SemiBold"/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate></Setter.Value></Setter>
              </Style>
              <Style TargetType="CheckBox"><Setter Property="Foreground" Value="{DynamicResource Ink}"/><Setter Property="Margin" Value="0,5"/></Style>
            </ResourceDictionary>
            """);
        window.Resources.MergedDictionaries.Add(choices);
        void Update() { Palette(window); if (PresentationSource.FromVisual(window) is HwndSource source) { int dark = IsDark() && !SystemParameters.HighContrast ? 1 : 0; DwmSetWindowAttribute(source.Handle, 20, ref dark, sizeof(int)); int round = 2; DwmSetWindowAttribute(source.Handle, 33, ref round, sizeof(int)); } }
        PropertyChangedEventHandler changed = (_, _) => { if (!window.Dispatcher.HasShutdownStarted) window.Dispatcher.BeginInvoke((Action)Update); };
        UserPreferenceChangedEventHandler preference = (_, _) => { if (!window.Dispatcher.HasShutdownStarted) window.Dispatcher.BeginInvoke((Action)Update); };
        SystemParameters.StaticPropertyChanged += changed; SystemEvents.UserPreferenceChanged += preference;
        window.Closed += (_, _) => { SystemParameters.StaticPropertyChanged -= changed; SystemEvents.UserPreferenceChanged -= preference; };
        window.SourceInitialized += (_, _) => Update();
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) { window.Close(); e.Handled = true; } };
        Palette(window);
    }
    private static bool IsDark()
    {
        try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int value && value == 0; }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { return false; }
    }
    private static void Palette(Window window)
    {
        bool dark = IsDark(), high = SystemParameters.HighContrast;
        void Set(string key, string light, string night, Brush contrast) => window.Resources[key] = high ? contrast : new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
        Set("Surface", "#F5F5F7", "#202024", SystemColors.WindowBrush);
        Set("Card", "#FFFFFF", "#2B2B30", SystemColors.WindowBrush);
        Set("Ink", "#242429", "#F4F4F6", SystemColors.WindowTextBrush);
        Set("Muted", "#696973", "#B6B6C1", SystemColors.WindowTextBrush);
        Set("Line", "#E3E3E9", "#404048", SystemColors.WindowTextBrush);
        Set("Accent", "#BF2941", "#FF8D9F", SystemColors.HighlightBrush);
        Set("Today", "#BE2840", "#BE2840", SystemColors.HighlightBrush);
        Set("OnAccent", "#FFFFFF", "#FFFFFF", SystemColors.HighlightTextBrush);
        Set("Focus", "#225DC7", "#91B9FF", SystemColors.HighlightBrush);
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
