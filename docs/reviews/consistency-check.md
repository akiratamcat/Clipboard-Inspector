# Consistency check of the requirements and the design

| Item       | Value                                                                                                |
| ---------- | ---------------------------------------------------------------------------------------------------- |
| Target     | REQ-001 version 1.0 / DES-001 version 1.0                                                            |
| Check date | 2026-11-30                                                                                           |
| Conclusion | Found 3 inconsistencies and resolved them by updating the requirements to 1.1 and the design to 1.1. |

[日本語版](consistency-check.ja.md)

Addendum (2026-12-03, change review CR-002): the native macOS reader of requirements 1.3 and design 1.6 (design 4.4) has been added to the table in section 1. No new inconsistencies were found.

## 1. Requirements to design traceability

| Requirement                            | Design                                                                                    | Test                       | Result                                                                                               |
| -------------------------------------- | ----------------------------------------------------------------------------------------- | -------------------------- | ---------------------------------------------------------------------------------------------------- |
| C-01 C# / Avalonia                     | Chapter 1                                                                                 | -                          | OK                                                                                                   |
| C-02 Multiple platforms, phases        | Chapter 2, 4.2, 4.3, 4.4                                                                  | CI (Windows / Linux / macOS build) | OK                                                                                                   |
| C-03 MIT                               | Chapter 1 (dependency licenses)                                                           | -                          | OK                                                                                                   |
| C-04 Automation                        | Chapters 10, 11                                                                           | -                          | OK                                                                                                   |
| FR-01 Format list                      | Chapter 3, 4.2, 4.4, chapter 7                                                                 | Win/Mac integration, UI    | OK                                                                                                   |
| FR-02 Snapshot information             | Chapter 3, 4.2 steps 4 and 6, 4.4 step 4, ch. 7                                                   | Win/Mac integration, VM    | OK                                                                                                   |
| FR-03 Manual refresh                   | 7.1 `RefreshCommand`, F5                                                                  | VM                         | OK                                                                                                   |
| FR-04 Auto refresh, keep selection     | 7.1 `CheckForChangesAsync`, `ChangeMonitor`, keeping the selection                        | VM                         | **Inconsistency I-01** → resolved                                                                    |
| FR-05 Retry when locked                | 4.1 `CaptureOptions`, 4.2 step 1, 4.4 step 3, 7.1 on failure                                          | Win/Mac integration, VM    | OK                                                                                                   |
| FR-06 Unreadable formats               | 4.2 table                                                                                 | Windows integration        | OK                                                                                                   |
| FR-07 Read limit                       | Chapter 3, 4.1                                                                            | Windows integration        | OK                                                                                                   |
| FR-10 Hex view                         | Chapter 6 `HexDumpFormatter`                                                              | Unit                       | OK                                                                                                   |
| FR-11 Text view                        | Chapter 6 `TextDecoder`                                                                   | Unit                       | OK                                                                                                   |
| FR-12 Image preview                    | Chapter 5 DibAnalyzer / ImageAnalyzer, 7.1 converter                                      | Unit, UI                   | OK                                                                                                   |
| FR-13 / 5.3 Analysis                   | Chapter 5 analyzer table                                                                  | Unit                       | OK (the design adds METAFILEPICT and PALETTE, a superset of the requirements)                        |
| FR-14 Signature sniffing               | Chapter 5 SignatureSniffer                                                                | Unit                       | OK                                                                                                   |
| FR-15 Always-wide scroll bars          | 7.4 styles                                                                                | UI                         | OK (added by CR-001)                                                                                 |
| FR-16 Wrapping toggle                  | 7 tab table, 7.1 `IsTextWrapped` / `IsAnalysisTextWrapped`, 7.4                           | VM, UI                     | OK (added by CR-001)                                                                                 |
| FR-17 Font size and zoom per tab       | 7 tab table, 7.1 `TextFontSize` / `HexFontSize` / `AnalysisFontSize` / `PreviewZoom`, 7.4 | VM, UI                     | OK (added by CR-001)                                                                                 |
| FR-18 About dialog                     | 7.1 `ShowAboutCommand`, 7.3                                                               | VM, UI                     | OK (added by CR-001)                                                                                 |
| FR-20 Save data                        | 7.1 `SaveFormatDataCommand`                                                               | VM                         | OK                                                                                                   |
| FR-21 Save report                      | Chapter 8, 7.1 `SaveReportCommand`                                                        | Unit, VM                   | OK                                                                                                   |
| FR-22 Copy                             | 7.1 `CopyHexCommand` / `CopyTextCommand`                                                  | VM                         | OK                                                                                                   |
| FR-23 CLI                              | Chapter 9, 7.1 `ClipboardReaderFactory`                                                                                 | Unit, Mac integration                       | **Inconsistency I-02** → resolved                                                                    |
| NFR-01 Within 1 second                 | 4.2 (background reading)                                                                  | -                          | **Inconsistency I-03** → resolved                                                                    |
| NFR-02 Non-blocking UI                 | 4.2 / 4.4 `Task.Run`                                                                            | -                          | OK                                                                                                   |
| NFR-03 Detection within 1 second       | 7.1 `ChangeMonitor` 300 ms                                                                | -                          | OK                                                                                                   |
| NFR-04 Corrupted data                  | Chapter 5 registry catches exceptions, `ByteReader`                                       | Robustness tests           | OK                                                                                                   |
| NFR-05 Write restriction               | 7.1 (only the Copy commands write)                                                        | -                          | OK                                                                                                   |
| NFR-06 No network, no automatic saving | Overall (no network code; saving only by user action)                                     | -                          | OK                                                                                                   |
| NFR-07 English/Japanese UI             | 7.2                                                                                       | App unit                   | OK                                                                                                   |
| NFR-08 Environment                     | Chapter 1, chapter 11 publish                                                             | -                          | OK                                                                                                   |
| NFR-09 Separation                      | Chapter 2                                                                                 | -                          | OK                                                                                                   |
| NFR-10 Testing                         | Chapter 10 (including Mac integration)                                                                                | -                          | OK                                                                                                   |
| NFR-11 Automation                      | Chapter 11                                                                                | -                          | OK                                                                                                   |
| NFR-12 Open-source documents           | (not in the design)                                                                       | -                          | OK (README, LICENSE and THIRD-PARTY-NOTICES are created as deliverables; added to design chapter 11) |

## 2. Inconsistencies found and resolutions

| No   | Description                                                                                                                                                                                    | Resolution                                                                                                                                                              |
| ---- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| I-01 | Requirement FR-04 is "mandatory", but in design 4.3 the Avalonia reader on non-Windows platforms does not support change detection. The phase 1 scope in requirement 3.1 does not match FR-04. | State in requirement 3.1 that "the sequence number and owner in FR-02, FR-04, FR-06, FR-07 and FR-23 are Windows only; other platforms are phase 2" (requirements 1.1). |
| I-02 | Requirement FR-23 does not restrict the platform, but design chapter 9 returns exit code 2 on non-Windows platforms.                                                                           | Resolved by the same change as I-01.                                                                                                                                    |
| I-03 | Design chapter 10 has no test for NFR-01 (within 1 second).                                                                                                                                    | Add "put a 10 MiB registered format and check that reading takes less than 1 second" to the Windows integration tests in design chapter 10 (design 1.1).                |

## 3. Terms and values

| Item                 | Requirements                                       | Design                                          | Result |
| -------------------- | -------------------------------------------------- | ----------------------------------------------- | ------ |
| Read limit           | 256 MiB                                            | `MaxBytesPerFormat = 256 MiB`                   | Match  |
| Hex view limit       | 64 KiB                                             | `HexDumpFormatter maxBytes = 64 KiB`            | Match  |
| Text view limit      | 1 MiB                                              | `TextDecoder maxBytes = 1 MiB`                  | Match  |
| Encodings            | UTF-8 / UTF-16LE / UTF-16BE / ANSI / OEM / Latin-1 | 6 values of `TextEncodingKind`                  | Match  |
| Auto refresh default | On                                                 | `IsAutoRefresh` defaults to true (added to 7.1) | Match  |
| CLI arguments        | `--report <path>`                                  | Chapter 9                                       | Match  |
| Private format range | 0x0200 to 0x02FF                                   | Same                                            | Match  |
| GDI object range     | 0x0300 to 0x03FF                                   | Same                                            | Match  |
