# Windows calendar and widget integration

Investigation only; no Windows runtime validation. Reuse the existing C# WPF/.NET 10 core/UI rather than introducing another calendar implementation.

## Actual Mac behavior

- `MacPatroNative/Sources/Views/CalendarEventsView.swift`: requests EventKit access, queries all calendars for a selected **local-calendar day**, sorts by start time, and displays title, calendar name, time/all-day, stable calendar color, past dimming and current-event progress. Refreshes on appearance, popover open and day change; opens Calendar rather than an individual event. Progress is a load-time snapshot; only the indicator animates. No EventKit store-change subscription.
- `MacPatroNative/Widgets/MacPatroWidgets.swift`: **one widget with small and medium sizes**, not two distinct widgets. Small shows Nepal date/weekday and AD date. Medium adds optional tithi and Sunday-first BS mini month, with holiday/Saturday red and today outlined. Event/festival fields are computed but not rendered.
- Widgets use Nepal time, unlike the personal-calendar day query. They return cached data immediately, precompute seven Nepal-midnight entries, request next-midnight reload, and optionally refresh year metadata. Missing metadata still permits date/grid display. Both sizes open `macpatro://calendar`.

## Smallest feasible implementation

### 1. Keep the lightweight tray/calendar first

Reuse `Patro.Core` conversion, Nepali digits/month names and year-data models. Preserve active Swift month-length encoding; do not reconcile the retained reference table. WPF today/month windows are useful but are **not native Windows widgets**. Missing year metadata should not prevent date/grid operation.

### 2. Add a deliberately scoped personal-calendar source

There is no established universal EventKit-equivalent store for every installed Windows calendar account.

- A gated native spike can test WinRT `AppointmentManager.RequestStoreAsync(AppointmentStoreAccessType.AllCalendarsReadOnly)` and a selected-day `FindAppointmentsAsync` query. Current API documentation lists **`appointmentsSystem`**. Do not assume a generic `appointments` declaration, package identity, or a compile-success proves permission eligibility or usable data. Capability approval/distribution eligibility and modern provider population require Windows verification. New Outlook is not automatically equivalent to the retired Windows Calendar store.
- A more predictable, narrower integration is explicit Microsoft Graph connection for Microsoft personal/work-school accounts: public-client app registration, delegated system-browser sign-in using an established MSAL flow, least-privilege consent, secure token caching and disconnect/revocation handling. `calendarView` expands occurrences over the selected local-day interval; handle paging and enumerate supported calendars for names. Start with `Calendars.ReadBasic` if its returned fields suffice; do not request write access for a read-only list.
- Graph does **not** provide all installed accounts, local PST calendars, Google or iCloud parity. Do not scrape Outlook files or silently add credentials/scopes. Keep personal-calendar access separate from Nepali festival metadata.
- Reproduce the existing date picker, denial/empty states, sort order and row behavior in WPF. Select a supported calendar-app launch target with graceful failure rather than assuming Apple’s app-launch equivalent exists.

### 3. Package a native Windows widget provider separately

- Implement Windows App SDK `IWidgetProvider`, update Adaptive Card JSON through `WidgetManager`, and register the COM provider/widget definitions in a signed **MSIX** manifest. A small provider executable referencing `Patro.Core` keeps the tray lightweight and permits independent COM activation/lifetime.
- This targets the **Windows 11 Widgets Board** with an available/enabled widget host, not guaranteed macOS-style desktop placement. Windows 10 may retain the basic WPF app but not this Board integration. Enterprise policy/host availability can prevent widgets.
- Basic widget APIs began in Windows App SDK 1.2; select a currently supported stable SDK at implementation time. The existing `net8.0-windows` WPF target alone supplies neither these SDK references nor package registration. Choose a suitable Windows-versioned target/SDK when integrating.
- Render small/today and medium/month Adaptive Card templates, not WPF views. Validate Devanagari, mini-grid layout, resizing, themes/high contrast and accessibility in the actual host. Use local templates/data; do not expose a private metadata URL in web content.
- Restore provider state after termination and handle callbacks independently of tray lifetime. Register a Windows package protocol and route widget activation into the existing calendar/single instance.
- WidgetKit’s seven future timeline entries have no direct drop-in Windows equivalent. Use documented host lifecycle/update behavior, cached snapshots and rollover/resume/open recalculation; do not promise exact midnight repaint or introduce permanent polling to simulate it.
- Framework-dependent Windows App SDK deployment needs its runtime; self-contained deployment adds package size. Signing/trust, install/update/uninstall and architecture handling are release work. Developer mode is a development walkthrough prerequisite, not a blanket production requirement. Date-only widgets need no personal-calendar permission; provider registration does not automatically pin a widget.

**Stage delivery:** tray/date calendar → explicitly supported event source → packaged native Board widgets. Calendar capability/provider uncertainty, cloud authentication and the Windows host/package lifecycle make immediate full parity an unsafe claim.

## Windows-safe update/release checks

The existing Mac `UpdateService.swift` uses GitHub `/releases/latest`, compares a tag and links generic release HTML. `.github/workflows/release.yml` triggers `v*` tags and publishes DMGs. Neither is a safe Windows update contract.

- Use an explicit Windows release channel/manifest, or inspect releases and require an exact agreed Windows artifact name, architecture, compatible OS and package type before advertising an update.
- A newer Mac-only release is **not** a Windows update. Never fall back to release HTML, the first asset, an inferred URL, a DMG or Homebrew. Parse semantic versions; ignore drafts/prereleases unless explicitly supported.
- Validate expected HTTPS source/artifact contract and package publisher signature; provide trusted integrity verification. Errors/no matching asset must be non-destructive. Do not automatically overwrite or execute downloads.
- Windows CI should test core and build/publish WPF on Windows, with separate Windows artifact globs and explicit versions/architectures. Do not reuse the Mac tag workflow or `build.sh` as Windows release validation.
- Before claiming native integration: clean install/update/uninstall, signing, Board discovery/pinning, deep link into running/stopped tray, consent denial/revocation, offline/missing-year behavior, local versus Nepal day boundaries, sleep/resume, DPI and accessibility. Measure package size and tray/provider startup/memory.

## Primary Microsoft references

Public Microsoft Learn pages were retrieved during the original investigation with read-only `curl`; no browser/`web_enable` tool was available. No private endpoints were accessed.

- [Widget providers](https://learn.microsoft.com/en-us/windows/apps/develop/widgets/widget-providers): packaged desktop providers, Adaptive Cards and API versions.
- [Implement a C# widget provider](https://learn.microsoft.com/en-us/windows/apps/develop/widgets/implement-widget-provider-cs): Windows 11 Board prerequisite, COM activation, MSIX and runtime deployment. Example SDK versions are not the baseline API minimum.
- [AppointmentManager.RequestStoreAsync](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.appointments.appointmentmanager.requeststoreasync?view=winrt-26100): documented `appointmentsSystem` capability.
- [AppointmentStoreAccessType](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.appointments.appointmentstoreaccesstype?view=winrt-26100): `AllCalendarsReadOnly` and capability declaration.
- [Appointments namespace](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.appointments?view=winrt-26100): store/provider model, not proof of current Outlook compatibility.
- [Graph calendarView](https://learn.microsoft.com/en-us/graph/api/user-list-calendarview?view=graph-rest-1.0): selected interval/occurrences and delegated `Calendars.ReadBasic` permission.

Skipped installs, builds, live Windows tests and private metadata requests. Remaining gates: `appointmentsSystem` eligibility/current-provider data and real Widgets Board lifecycle behavior.
