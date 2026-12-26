# Windows Patro

Native Windows companion to the existing macOS app. C#/.NET 10, WPF, and Windows Forms NotifyIcon; no browser runtime. This is a development port, not a released product.

- Keep OS-free conversion/models/data loading in `src/Patro.Core`; Windows integration belongs in `src/Patro.Windows`.
- Do not change Mac source, active calendar data, packaging or release workflow as part of Windows-only work.
- Port the active Swift converter, not the intentionally divergent reference table. Preserve supported ranges, epochs and Kathmandu civil-date semantics.
- Run both-direction published BS 2083 boundary fixtures and full supported-range checks after calendar changes. Agreement between ports does not independently establish calendar accuracy.
- Keep private calendar URLs out of source, logs, test fixtures and distributables. Per-user configuration is not encrypted secret storage.
- Use adaptive system colors, compact native UI, keyboard/screen-reader labels, and Nepali-capable fonts. Dispose tray icons, timers and OS event handlers.
- No resident busy polling. Recheck dates on activation, wake and system time changes as well as a one-shot midnight deadline.
- Do not commit, push, tag, upload or publish without explicit authorization. Never trigger a Mac release for this port.

## Checks

```sh
dotnet run --project WindowsPatro/tests/Patro.Core.Tests -c Release
dotnet run --project WindowsPatro/tests/Patro.Update.Tests -c Release
dotnet build WindowsPatro/WindowsPatro.sln -c Release
```

On Windows, also run `dotnet run --project WindowsPatro/tests/Patro.Windows.Tests -c Release`. Compile the proper per-user installer with `./WindowsPatro/packaging/build.ps1 -Version <explicit-numeric-version>`. Inno Setup 6 must already be installed. Run `./WindowsPatro/tests/Patro.Installer.Tests/smoke.ps1 -Version <version> -DisposableWindows` only in a clean disposable Windows account; it installs/uninstalls and tests startup ownership/data retention. Do not run that script on a real user profile.

Windows distribution must provide a proper installer/uninstaller, not only a ZIP. Keep setup per-user, retain settings/cache on removal, and remove only the installed executable's own startup entry. Installer signing and publishing need explicit approval.

WPF can be cross-compiled on macOS with Windows targeting enabled, but actual UI/tray/startup/packaging verification requires Windows. Report these separately. Measure portable/installed size, idle memory, startup and flyout response on Windows before calling this release-ready.

Target .NET 10 LTS with the latest serviced 10.0.x SDK/runtime. Ship only a supported runtime; rebuild and redistribute self-contained packages when runtime security patches are released, because installed shared-runtime updates do not patch bundled runtimes.
