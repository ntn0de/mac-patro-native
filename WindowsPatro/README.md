# Patro for Windows — development port

Native C#/.NET 10 WPF companion to Mac Patro. The Mac app remains in `MacPatroNative/`; no Mac source or release workflow was migrated. This is an initial implementation, **not yet full feature parity or a Windows-tested release**.

## Layout

```text
WindowsPatro.sln
src/Patro.Core/             BS/AD conversion, formatting, JSON models, cache/HTTP data
src/Patro.Windows/          WPF calendar/converter/settings, tray, startup, updates
src/Patro.Windows/Services/ Windows-only release checks
tests/                     Core/update/native and disposable installer checks
packaging/Patro.iss         Native per-user setup/uninstaller definition
packaging/build.ps1         Unsigned Setup.exe builder; never publishes
```

Common correctness fixtures live in `../shared/fixtures/conversion/`. Bundled year JSON is linked from the existing Mac resources at build time, not copied into a second maintained data tree. No cross-language runtime or browser frontend was added. UI is currently composed directly in a few C# files; separate Views/ViewModels folders will be introduced only when justified by actual complexity.

## Build and checks

Install the latest serviced .NET 10 SDK (10.0.x). On Windows, the framework-dependent app also requires the .NET 10 Windows Desktop runtime (included by a desktop-capable SDK installation).

From the repository root:

```sh
dotnet build WindowsPatro/WindowsPatro.sln -c Release
dotnet run --project WindowsPatro/tests/Patro.Core.Tests -c Release
dotnet run --project WindowsPatro/tests/Patro.Update.Tests -c Release
```

On **Windows only**:

```powershell
dotnet run --project WindowsPatro/tests/Patro.Windows.Tests -c Release
dotnet run --project WindowsPatro/src/Patro.Windows -c Release
```

The core harness tests all 44,196 supported BS dates, independently verified 2083 month boundaries in both directions, the unchanged Swift table/epoch, Kathmandu midnight, real bundled resource validation, cache/background refresh/offline fallback and cancellation. The update harness covers Windows-only versions/assets, malformed releases and unsafe links. Native Windows smoke checks exercise preferences, date-icon creation and converter control construction; they do not replace manual shell/accessibility testing.

Cross-compilation on macOS works, but **does not execute Windows UI or native smoke checks**. `.github/workflows/windows-ci.yml` builds/tests on Windows and produces a development artifact after a future authorized push; it does not create GitHub releases or tags. It has not been run remotely as part of this work.

## Use

Launch `Patro.exe`. The original solid-red day badge shows larger, centered bold white Nepali digits (22px in the 32px icon, up from the initial 17px); hover for the full Nepali date, left-click for the calendar, or right-click for settings, converter, refresh, updates, About and Quit. Closing/deactivating the calendar hides it instead of terminating the app. A second launch opens the existing calendar rather than adding another icon. Sign-in starts quietly in the tray; `Patro.exe --quit` requests a graceful exit of the running instance.

The calendar is a compact **380 × 550 DIP** opaque flyout with no scrolling. Short work areas scale the complete layout down instead of hiding controls. The smaller **Aaja** header always shows today's date and tithi/event, regardless of day selection or month browsing; there is no duplicate details panel beneath the calendar. The six-week BS/AD grid is followed directly by three upcoming events and compact actions. Styling retains rounded cards, flat controls, filled-red today and an outlined selection. It follows Windows light/dark and high-contrast preferences. Settings and converter share the same styles; Settings scrolls on short work areas. The revised appearance still needs a Windows visual check.

The calendar shows BS/AD days, neighboring-month dates, day-detail tooltips, holiday styling, tithi and up to three upcoming named events in today's BS year. Conversion remains available without event metadata. Nepal time ticks only while the calendar is visible and the option is enabled. Day rollover uses a one-shot Kathmandu-midnight timer plus wake/system-time notifications, not a resident polling loop.

Settings/cache live under `%LOCALAPPDATA%\Patro`. Startup registration uses the current user's `Run` registry key. The installer registers Patro in Windows Installed Apps. Uninstall retains your settings/cache and removes the startup entry only when it points to that installed copy. If running a developer publish directory directly, disable launch-at-sign-in before deleting/moving it; after a move, save the startup setting again.

## Calendar source and offline limits

Windows packages now use **the same calendar resource URL as Mac Patro by default**, as requested. Startup/month loads refresh metadata in the background; the Refresh action forces a check. Validated bundled/currently cached data remains available offline. Newer timestamps replace older cached data; invalid or unavailable responses do not replace usable data.

The HTTPS feed is built into an assembly resource: no URL field in Settings, no URL in tooltips/logs, no loose source file in the ZIP or installer, and no per-user URL override. Older preview configuration files are ignored. The feed hosts `<BS year>.json` with the existing schema. **An embedded address remains extractable from the app**; embedding is not encryption or secret storage. It is never printed in build diagnostics or committed.

The ignored generated `WindowsPatro/.calendar-data/calendar-source.txt` is a private build input to the embedded resource, not a distributed text file. The package builder rejects loose source files and verifies the assembly resource matches the authorized prepared input. Generated metadata and configuration remain ignored.

**2082 is a complete bundled calendar; 2081 is an incomplete placeholder and is rejected by validation**. Neither Mac resource was modified. The revised test ZIP additionally includes a real, validated **BS 2083 snapshot: 12 months and 365 days**, downloaded through the existing local Mac configuration. The year JSON contains events/tithi; an internal assembly resource enables automatic updates. Missing metadata in other years shows one concise status message rather than inventing events. The converter's technical supported range is not a claim that every year's dates were independently verified.

### Prepare current-year metadata before packaging

From the repository root, using `REMOTE_URL` from your environment/CI secret, or the existing ignored Mac `RemoteURL.swift` locally:

```sh
dotnet run --project WindowsPatro/tools/Patro.CalendarData -c Release
dotnet run --project WindowsPatro/tools/Patro.CalendarData -c Release -- --check
```

The helper validates data through the same Core loader and writes ignored `WindowsPatro/.calendar-data/<year>.json` plus the authorized HTTPS default source file, without printing the address. The Windows project bundles the snapshot and embeds the address without a loose URL file. Packaging requires valid current-year metadata and the prepared default source; arbitrary project-local configuration is not packaged. Caches are separated by source identity so switching feeds cannot reuse another feed's equal-timestamp metadata.

## Proper Windows installer

On Windows, install the .NET 10 SDK and [official Inno Setup 6](https://jrsoftware.org/isdl.php) under Program Files. From PowerShell, with a deliberately selected numeric version:

```powershell
./WindowsPatro/packaging/build.ps1 -Version 0.0.0
```

`0.0.0` denotes a local development build, not an approved release version. Output:

```text
WindowsPatro/dist/Patro-0.0.0-win-x64/Patro-0.0.0-win-x64-Setup.exe
```

Run that **Setup.exe**, not a ZIP. It installs per-user under `%LOCALAPPDATA%\\Programs\\Patro` without admin rights, creates a Start Menu shortcut, offers an optional desktop shortcut, supports reinstall/upgrade with a stable app identity, and registers a Windows uninstaller. The self-contained payload includes the .NET Desktop runtime, so end users need no separate runtime installation. This initial installer is x64; native ARM64 packaging is not included.

Quit Patro from the tray before setup, upgrade or uninstall; the matching app mutex prevents replacing/removing running files and never force-kills a portable copy. Uninstall preserves `%LOCALAPPDATA%\\Patro` and does not delete startup registration belonging to a different portable copy.

The builder refuses existing outputs, checks resource/default-source hashes and developer-source exclusion, prints payload/setup size and SHA256, and never executes the installer, signs, uploads, tags or publishes. **The installer is unsigned**: Windows may show an unknown-publisher/SmartScreen warning. Signing needs an approved certificate/release process; this work has not purchased one or bypassed Windows protections.

On a **clean disposable Windows VM or CI account only**, compile and exercise install/reinstall/uninstall, shortcuts, startup ownership and data retention:

```powershell
./WindowsPatro/tests/Patro.Installer.Tests/smoke.ps1 -Version 0.0.0 -DisposableWindows
```

Do not run that test against your own installed app/profile. The Windows CI workflow prepares the snapshot using the existing `REMOTE_URL` secret, then uses it and uploads both Setup.exe and the portable ZIP as short-lived development artifacts, not a public release. If the secret is unavailable (such as a fork pull request), it runs app checks but explicitly skips package production. Installer compilation/native execution cannot be performed by the macOS cross-build and remain pending a Windows run.

## Optional portable ZIP

The same builder also creates `WindowsPatro/dist/Patro-0.0.0-win-x64/Patro-0.0.0-win-x64.zip`. Extract **all files** into one folder and run `Patro.exe` on Windows. The ZIP includes the runtime but does not install shortcuts or register an uninstaller. Disable launch-at-sign-in before deleting/moving a portable copy. The proper installer remains the primary install method.

The original ZIP exposed missing-current-year metadata and stock UI problems in a user's Windows test; do not treat it as the corrected build. The previous .NET 8 preview is `WindowsPatro/dist/Patro-Windows-aaja-preview-win-x64/Patro-Windows-aaja-preview-win-x64.zip`, with the compact non-scrolling UI, clearer tray badge, fixed Aaja header, embedded default feed matching Mac and validated 2083 snapshot. It is unsigned, approximately **67 MiB**, and the revised UI has not yet been rendered/tested on Windows. This is not the Setup.exe installer or a public release.

The .NET 10 self-contained x64 validation publish measures **172 MiB on disk**, versus **161 MiB** for the previous .NET 8 preview, including the Desktop runtime. The ~11 MiB increase buys a serviced LTS runtime rather than shipping an unsupported one. Compressed Setup.exe size is not yet measured because the compiler runs on Windows. This is substantially larger than the Mac app and remains a product-quality concern, not a claimed lightweight release. A framework-dependent build is smaller but requires separately installed runtime; choose the distribution tradeoff before release. Windows installed size, idle memory, startup latency and flyout responsiveness remain unmeasured.

Installer source and Windows smoke checks are included; signing, native Widgets Board registration, protocol activation, and personal-calendar account integration are not. See [feature parity](../docs/feature-parity.md), [integration feasibility](../docs/windows-integrations.md), and the [Windows acceptance checklist](src/Patro.Windows/README.md).

## Windows-only releases

Normal pushes run Windows checks but publish nothing. `.github/workflows/windows-release.yml` runs only for an explicitly approved `windows-vMAJOR.MINOR.PATCH` tag on a commit already on `main`. The same numeric version becomes the app and installer version. Windows versions advance independently of Mac.

The release workflow runs conversion/update/native checks, prepares the embedded feed and offline snapshot, and compiles/tests the installer before uploading Setup.exe, ZIP and SHA256SUMS.txt. It creates a stable **non-Latest** GitHub release (`--latest=false`). It records the existing Mac Latest release and checks its ID, tag and asset IDs/names/sizes before and after publishing. Sharing the existing `release` concurrency lock avoids overlapping Mac/Windows workflows. Mac's `v*` release workflow, Homebrew and existing `/releases/latest` updater remain unchanged. The Windows updater selects only stable `windows-v…` releases and never relies on GitHub Latest; updates notify/link rather than install silently.

Do not create a release tag until main's Windows CI passes. A missing feed secret fails a release rather than publishing an incomplete package. If publication fails, inspect for a partial draft; never move/delete tags or retry publication blindly. Releases remain unsigned unless signing is separately approved.

Ship .NET 10 LTS using the latest serviced 10.0.x SDK/runtime. Rebuild and redistribute self-contained packages for runtime security patches; updating the machine’s shared runtime does not patch the bundled runtime. Remeasure .NET 10 package size and validate supported Windows versions, clean install/update/removal, account/widget scope and signing before a public release. Future Windows release tags must use an isolated channel such as `windows-vMAJOR.MINOR.PATCH`; existing `v*` tags trigger macOS publishing and must not be used for this port.
