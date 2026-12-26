# Patro Windows UI

Native .NET 10 WPF tray application, with Windows Forms used only for the notification icon/menu. No third-party packages. Build from the repository root:

```sh
dotnet build WindowsPatro/src/Patro.Windows/Patro.Windows.csproj
```

Cross-compilation is enabled, but running the UI requires Windows and the .NET 10 Windows Desktop runtime. Start `Patro.exe` on Windows. The first launch opens the calendar; closing hides it. Use the notification-area menu to quit. A second launch activates the existing instance without adding a tray icon. `--background` keeps first launch in the tray; `--quit` requests graceful shutdown.

## Local configuration

Settings and cached calendars live in `%LOCALAPPDATA%\Patro`. Settings save through a temporary file and atomic replacement. Startup uses the current user's `Run` registry key; move/reinstall the executable and save the startup setting again if its path changes.

Packages now include the same default calendar feed as Mac Patro, explicitly requested by the user. The build helper prepares a private ignored input from `REMOTE_URL` or local ignored Mac configuration. It becomes the internal `Patro.CalendarSource` assembly resource, never a loose text file. No URL field or per-user override remains; older preview source files are ignored. No address is printed or committed. It is still extractable by inspecting the app: embedding is not encryption. The service appends `<year>.json`. The revised package bundles a validated current-year snapshot (2083 in this test build), so events/tithi work offline without a source. Bundled 2082 is also available; bundled 2081 is an incomplete placeholder and is rejected. Conversion remains offline across the core's supported range.

The redesigned UI is a custom **380 × 550 DIP non-scrolling** tray flyout. Its small **Aaja** header always shows today's date and tithi/event. Day selection and month browsing never replace it; other dates retain detail tooltips. Three upcoming events follow the calendar directly. A Viewbox scales the complete layout down on short work areas. Rounded cards, flat templates, filled today, outlined selection, muted adjacent dates and a Windows light/dark/high-contrast palette are retained. Settings and converter share the theme. The date format/separator control the today header and copied text; Copy always copies today's date. Nepal time ticks each second only while the calendar is visible and the option is enabled; no clock ticks while hidden. A one-shot timer advances at Kathmandu midnight. The palette follows Windows app theme/high contrast; actual native rendering still requires verification. The tray icon restores the original solid-red badge with larger centered white Nepali day digits (22px rather than the original 17px); its tooltip shows the full Nepali date. The app/installer icon reuses existing Mac artwork.

## Windows acceptance checks

- Open/close/reopen from tray; verify only one instance and Quit removes the icon.
- Navigate month/year boundaries and supported endpoints; the grid always has 42 cells (also checked by a debug assertion), Sunday first. Check BS/AD labels, today/selection borders, Saturday/holiday labels, tithi/tooltips, selected details, and upcoming events.
- Quit the old tray process before testing a new extracted build. Open bundled 2082/current-year months offline and verify events/tithi. Confirm incomplete 2081 and other missing years produce one concise status message.
- Convert valid dates in both directions; reject malformed, impossible and out-of-range dates. Check leap-day conversion against core fixtures.
- Change format/separator/Nepal-time/startup, save/restart, and verify persistence and the user Run key. Make the settings directory unwritable and verify an error is surfaced without a false success.
- Verify Settings has no URL field, packages have no loose source file and the embedded resource matches the prepared private input. Test automatic refresh and offline/stale-cache behavior without logging the endpoint.
- Verify the entire calendar and three event rows fit without scrolling at normal and short work-area heights. Check day selection and month browsing leave the Aaja date/tithi/event unchanged, full long event text remains in tooltips, and the tray badge is readable on light/dark taskbars.
- Test keyboard navigation, screen reader names, high contrast, 150–200% scaling, multiple monitors/taskbar placement, sleep/resume, time changes and Kathmandu midnight.

Windows-only update checking is available from Settings and the tray; it never offers Mac DMGs or installs automatically. An unsigned per-user Setup.exe builder and disposable Windows installer tests are in `../../packaging/` and `../../tests/Patro.Installer.Tests/`. Installer compilation/execution remains a Windows validation gate. Native widgets and personal-calendar account integration are not implemented; no placeholder widget is shown.
