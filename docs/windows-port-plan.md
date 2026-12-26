# Windows port: folder and implementation plan

Status: approved; initial implementation added under `WindowsPatro/`. Mac paths remain unchanged. The follow-up request for a proper installer is implemented as an Inno Setup builder; native Windows validation is pending. See `docs/feature-parity.md` for current implementation gaps.

## Recommendation

Keep one repository with two native applications. Leave the existing macOS layout and release process in place; add Windows alongside it. Share data contracts, fixtures, and suitable assets, not SwiftUI views or operating-system integrations.

Proposed Windows stack: C#/.NET with WPF for the desktop UI, using Windows tray integration. This is a recommendation, not an installed dependency or a final product decision. Validate Devanagari rendering, tray behavior, packaged size, and idle memory with a small Windows prototype before committing to it. Do not introduce Electron, a web frontend, a cross-language bridge, or a new shared runtime solely to reuse this small codebase.

Assumptions: this remains a lightweight resident calendar utility; Windows should provide the same calendar behavior with Windows-appropriate interactions. Windows version support, public Windows branding, distribution/signing, and widget presentation remain product decisions before their respective implementation phases.

## Proposed layout

```text
mac-patro-native/                    # Keep repository name for now
├── AGENTS.md                        # Cross-platform rules and calendar safety
├── README.md                        # Entry point linking platform instructions
├── Package.swift                    # Existing macOS Swift package, unchanged initially
├── MacPatroNative/                  # Existing Mac application, unchanged initially
│   ├── Sources/
│   ├── Resources/
│   ├── Tests/MacPatroNativeTests/
│   └── Widgets/
├── WindowsPatro/
│   ├── AGENTS.md                    # Windows build/test and UI conventions
│   ├── README.md                    # Windows development and packaging instructions
│   ├── WindowsPatro.sln
│   ├── src/
│   │   ├── Patro.Core/              # Plain .NET library; no WPF/Windows dependencies
│   │   │   ├── Calendar/            # BS/AD converter, dates, months, formatting
│   │   │   ├── Models/              # Year/month/day JSON models
│   │   │   └── Data/                # Calendar loading, validation and cache behavior
│   │   └── Patro.Windows/           # WPF executable and Windows integrations
│   │       ├── App.xaml
│   │       ├── App.xaml.cs
│   │       ├── Views/               # Calendar, today/events, converter, settings, about
│   │       ├── ViewModels/          # State for those surfaces
│   │       ├── Services/            # Tray, startup, settings, day change, updates
│   │       └── Assets/              # Windows icons and Windows-only resources
│   ├── tests/
│   │   ├── Patro.Core.Tests/        # Conversion, formatting, JSON and cache tests
│   │   └── Patro.Windows.Tests/     # Testable app/service behavior; not UI screenshots
│   └── packaging/                  # Inno Setup definition and installer builder
├── shared/
│   ├── contracts/                  # Calendar JSON contract and compatibility notes
│   ├── fixtures/
│   │   ├── conversion/             # Both-direction dates, boundaries, supported range
│   │   └── calendar/               # Valid/invalid JSON and fallback cases
│   └── resources/
│       ├── calendar/               # Bundled year JSON, once both builds consume it
│       └── branding/               # Common source artwork; platform icons stay local
├── docs/
│   ├── windows-port-plan.md
│   ├── feature-parity.md            # Mac feature → Windows equivalent → verified status
│   └── calendar-data-2083.md        # Existing verification record retained
├── build.sh                        # Existing Mac entry point retained
├── build-local.sh                  # Existing Mac local entry point retained
├── tests/build-version.sh          # Existing Mac packaging checks retained
├── Casks/mac-patro.rb               # Existing Homebrew integration retained
└── .github/workflows/
    ├── release.yml                 # Existing Mac release workflow
    └── windows-ci.yml              # Windows build/tests; initially no publishing
```

Only create folders when their first real file is needed. No empty architecture scaffolding. Add Windows widget projects only after validating the integration model; widgets must not be hidden inside the core library.

## Ownership and reuse

- **Mac application:** SwiftUI, AppKit, WidgetKit, ServiceManagement, UserDefaults, Mac icons and packaging stay in `MacPatroNative/` and existing root entry points.
- **Windows application:** Windows UI, tray, startup registration, preferences, wake/resume handling, updates and installer live under `WindowsPatro/`. Keep Windows cache/settings in per-user application data, never in the installation directory.
- **Calendar correctness:** initially port the active `DateConverter.swift` behavior into C# and run both implementations against shared fixtures. Do not substitute `NepaliDateData.swift`: it is reference data and differs for BS 2084–2086. Do not reconcile tables or alter epochs, ranges, timezone semantics or arithmetic during the port.
- **Shared fixtures:** retain independently verified BS 2083 month boundaries as accuracy fixtures. Add full-range cross-platform compatibility checks, but label generated comparison fixtures correctly: agreement with Swift is not independent proof of calendar accuracy.
- **Shared resources:** first keep existing Mac resource paths working. When Windows needs the bundled JSON/artwork, migrate suitable resources once and update `Package.swift`, Windows project resource inclusion, resource lookups and packaging together. Both apps must work without reading files from the repository at runtime.
- **Configuration:** private calendar endpoint stays ignored/local or CI-injected. Document an example without copying the private URL into shared JSON, fixtures, logs or source control. A URL embedded in a distributed binary is not a secret-storage mechanism.
- **No new common source-language package:** sharing Swift code directly with .NET would require a bridge and complicate distribution. Revisit only if duplicated business logic becomes substantial.

## Feature parity checklist

| Existing Mac behavior | Planned Windows equivalent / validation |
| --- | --- |
| Menu-bar Nepali date and click-to-open calendar | Tray icon and anchored calendar flyout. Windows tray icons cannot directly reproduce variable-width menu-bar text: test readable day icon, full formatted tooltip and flyout; agree on the presentation before calling it parity. |
| Right-click About, refresh year data, converter, settings, quit | Tray context menu with the same actions. |
| Today, BS/AD month grid, navigation, holidays, events, tithi | Same data/meaning, compact native Windows controls and equivalent selected/today states. |
| BS ↔ AD date converter | Same supported range, validation, results and existing interactions. |
| Date format/separator, Nepal time | Persist the same options; show full formatting wherever tray space cannot. |
| Launch at login | Per-user Windows startup registration, tested for the chosen package format. |
| Cached year data, background refresh, bundled fallback, forced refresh | Match existing load order and observable behavior; test invalid data, missing cache, offline operation and refresh failures. |
| Day rollover, activation, wake refresh | Preserve existing date/timezone semantics; test midnight, resume, time/timezone changes and long-running sessions without busy polling. |
| Update check and About | Windows-specific downloads/version comparison; never offer DMGs or Mac-only quarantine instructions. |
| Today/month widgets and calendar deep link | Inventory existing WidgetKit variants and validate a Windows Widgets equivalent and activation. Keep explicitly pending until tested; a desktop panel is not silently treated as a Widgets-board replacement. |
| Adaptive appearance and compact presentation | Windows-native light/dark styling, existing accent intent, keyboard/screen-reader access, DPI/multi-monitor behavior and Nepali font rendering. |

## Implementation order and gates

1. **Record parity and prove the Windows shell.** Finalize the feature inventory and prototype tray/flyout, Nepali text, theme/DPI, launch/quit behavior and packaging. Measure package size and idle memory; establish supported Windows versions and widget feasibility before promising complete parity.
2. **Add calendar core and common fixtures.** Port current conversion behavior without changing Mac code/data. Verify authoritative boundaries in both directions, supported-range behavior, formatting and cross-platform agreement. Run the existing full Mac suite as the baseline.
3. **Implement calendar surfaces and data services.** Calendar, today/events/tithi, converter, cache/fallback/refresh. Verify the same fixtures, offline/error cases and selected-date behavior.
4. **Complete OS integrations and parity.** Settings, startup, time changes/resume, update checks, deep links, and the agreed Windows widget implementation. Manually verify actual Windows behavior; unit tests alone do not prove shell integration.
5. **Package and document.** Add Windows CI build/tests, installer checks, version handling and resource/endpoint injection. Measure installed/package size, idle memory, startup and flyout response. Run Mac tests and release build if shared resources or Mac paths changed. Do not publish, tag, or change the Homebrew cask as part of this port.

## Migration guardrails

Do not move the Mac app into `apps/macos/` in the first phase. That cosmetic move would touch SwiftPM paths, widget `project.yml`, build scripts, CI, resource paths, README and local `RemoteURL.swift` configuration without helping Windows work. Consider symmetric `apps/macos` and `apps/windows` only as a separate mechanical cleanup once both platforms are stable.

Keep the current unstaged Homebrew uninstall change untouched. No commits, pushes, tags, Mac releases or Windows publishing without explicit authorization. A future Windows release must be isolated from the existing `v*` Mac release trigger; do not push a conventional version tag for Windows and accidentally publish macOS artifacts.

## Not done in this planning task

No implementation, dependency installation, file moves, app builds, benchmarks, Windows hardware tests, installer choice or widget feasibility proof. WPF and OS integration suitability remain prototype gates, not verified claims.
