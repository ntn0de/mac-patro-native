# Mac → Windows feature parity

Status after the initial Windows implementation. **Implemented** means code exists and cross-builds, not that it has been exercised on Windows. Do not describe this port as fully feature-equivalent yet.

| Feature | Windows status | Verification / remaining work |
| --- | --- | --- |
| BS ↔ AD conversion and supported range | Implemented | 44,196 dates round-tripped; unchanged active Swift encoding/epoch checked; independently verified BS 2083 month boundaries checked both ways. |
| Nepali digits, month names, Kathmandu today | Implemented | Core display and Kathmandu midnight checks pass. |
| Menu-bar date → tray day/tooltip | Implemented, native check pending | Original solid-red badge with larger centered bold white Nepali digits and a full-date tooltip, not variable-width Mac menu-bar text. Native icon smoke test is added for Windows CI; visual legibility still needs review. |
| Compact BS/AD month calendar | Implemented, native check pending | 380 × 550 DIP non-scrolling flyout, smaller fixed Aaja/today header, no duplicate below-grid detail card; scales down on short work areas. Custom day cells, previous/next/today, supported endpoints, six-week grid and muted neighboring-month dates. Keyboard focus is retained across asynchronous redraws. |
| Tithi, holiday/Saturday and event details | Implemented | Loader/model tests pass. Actual Windows rendering and current-year authorized data need testing. |
| Upcoming named Nepali events | Implemented, native check pending | Up to three events from today through the current BS year, independent of the browsed month. |
| Refresh/cache/background metadata updates | Implemented | HTTP/cache/offline/cancellation and nonblocking/coalesced refresh regressions pass. Real 2082 and a validated generated 2083 snapshot are bundled. Incomplete 2081 is rejected without modification. The user-authorized packaged default matches the Mac resource URL (verified privately); It is embedded as an internal assembly resource, not exposed by Settings or a loose file; bundled/cache data handles offline use. Caches are isolated by source. |
| Today header/copy date | Implemented, native check pending | Compact fixed Aaja/today/AD header with today's tithi/event; selection and month browsing never replace it. Other dates use tooltips. Copy always copies today's date and AD line; clipboard failures surfaced. Not yet the Mac header's final visual treatment. |
| Date converter | Implemented, native check pending | Both directions, unsupported/invalid-date rejection. Uses text fields rather than Mac pickers; Gregorian formatting is invariant under non-Gregorian OS cultures. Windows culture regression test added. |
| Date format/separator | Implemented | Same day/day-month/day-month-year and space/hyphen choices; persisted locally. Custom themed settings controls without a source-address field. Windows smoke checks cover format/source validation and no URL input. |
| Optional Nepal clock | Implemented, native check pending | Per-second updates only while visible/enabled; stops when hidden. |
| Launch at login/sign-in | Implemented, native check pending | Current-user Run registration; actual sign-in, disabled startup entries and moved executable scenarios need testing. |
| Midnight/wake/time changes | Implemented, native check pending | One-shot Nepal-midnight deadline and Windows wake/time notifications; real sleep/timezone/DST tests pending. |
| About, context menu, quit | Implemented, native check pending | Version/development status and Windows-only actions; icon/timer cleanup implemented. Re-launch requests activation of the running instance; sign-in uses quiet mode and `--quit` requests graceful shutdown. |
| Check for updates | Implemented | 39 parser/filter/link checks pass. Only published `windows-vMAJOR.MINOR.PATCH` releases with appropriate asset types are considered; no Mac DMGs offered. Manual checks only; automatic badge/dismissal behavior not yet ported. |
| Personal calendar tab (EventKit equivalent) | **Pending product direction and Windows spike** | Distinct from Nepali festivals. Local store coverage/capability uncertain; Graph requires explicit cloud account/permission choice. See integration notes and the open Inbox decision. |
| Small/today and medium/month native widgets | **Not implemented** | Existing Mac has one WidgetKit widget in two sizes. Windows 11 Board provider/Adaptive Cards/MSIX identity/signing/lifecycle needs a separate implementation and actual-host tests. No fake desktop window is labeled a native widget. |
| Widget/calendar deep link | **Not implemented** | Needs package/protocol registration and single-instance activation handling. |
| Once-per-year New Year greeting | **Not implemented** | Preserve once-per-BS-year behavior when added; no calendar-data changes required. |
| Adaptive appearance/accessibility | Partial | Custom borderless opaque flyout, rounded cards/templates, real Windows light/dark/high-contrast palette and accessible input/day names. Per-monitor DPI configured; Settings is scrollable on short work areas. Actual font shaping, keyboard/screen reader, theme rendering and multi-monitor placement still need native Windows verification. |
| Proper Windows installer | Implemented, native validation pending | Per-user Inno Setup builder, Start Menu/optional desktop shortcuts, reinstall/upgrade identity and Windows uninstaller. Retains settings/cache and removes only its own startup registration. Bundles runtime; no ZIP-only distribution. Disposable Windows CI checks install/launch/quit/reinstall/uninstall/retention. Compiler and installer not yet run on Windows. Unsigned; x64 only. |

## Release gates

- Resolve personal-calendar account scope; implement and validate native Windows widgets/deep links if full parity is retained.
- Obtain real Windows acceptance results, including the native smoke suite, startup/quit, time changes/resume, tray position, Nepali readability, themes/high contrast and accessibility.
- Package preparation requires a validated current-year snapshot and embedded default source; 2083 and the user-authorized Mac feed are included locally without a loose URL file. Generated files stay ignored, never invent missing metadata, and remember the packaged feed is extractable.
- Agree on supported Windows versions, current supported .NET LTS baseline, package/runtime size tradeoff and signing/distribution approach.
- Measure actual Windows idle memory, startup and flyout response. Self-contained cross-publish measured 161 MiB before installer compression; compressed Setup.exe size is still unmeasured. This is not equivalent to the original Mac app's lightweight footprint.
- Keep Windows release triggers isolated from the existing Mac `v*` tag workflow. Nothing has been committed, pushed, tagged, published or released by this work.
