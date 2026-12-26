# Calendar fixture provenance

- `swift-compatibility.json` copies the **active encoded table** from `MacPatroNative/Sources/DateConverter.swift`, not `NepaliDateData.swift`. It proves port compatibility only, not calendar accuracy. Do not reconcile the differing reference rows.
- `published-2083.json` transcribes the existing independently published month boundaries and lengths documented in `docs/calendar-data-2083.md`. Publisher verification is not government certification; original source provenance is retained privately by the Mac project. The final start is the 2084 New Year boundary only.

The dependency-free Windows harness consumes both files. Full-range round trips establish internal consistency, not independent verification of every supported year.
