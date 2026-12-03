# Clipboard Inspector Design

| Item        | Value                            |
| ----------- | -------------------------------- |
| Document ID | DES-001                          |
| Version     | 1.7                              |
| Created     | 2026-11-30                       |
| Input       | REQ-001 requirements version 1.4 |

[日本語版](design.ja.md)

## Revision history

| Version | Date       | Changes                                                                                                                                                                                                                                                                                                                       |
| ------- | ---------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 0.1     | 2026-11-30 | First draft                                                                                                                                                                                                                                                                                                                   |
| 1.0     | 2026-11-30 | Applied the review (docs/reviews/design-review.md, findings D-01 to D-20)                                                                                                                                                                                                                                                     |
| 1.1     | 2026-11-30 | Applied the consistency check (I-03, etc.). Added the performance test, open-source documents and the auto refresh default                                                                                                                                                                                                    |
| 1.2     | 2026-12-01 | Reflected changes made during implementation (including data in the report is chosen with a checkbox, the shape of `IUserInteraction`, `ClipboardReaderFactory`, skip conditions of the integration tests). Added chapter 13 "Extending to macOS / Linux"                                                                     |
| 1.3     | 2026-12-01 | Reviewed symbol names for cross-platform support (`Win32FormatId`, `Win32ClipboardFormats`, values of `StorageKind` / `FormatKind`, `AccessRetry*`, `TryCreateNative`, `GetSequenceNumber`, `CfHtmlAnalyzer`, namespace for Windows analyzers, ANSI/OEM on Windows only). Report schema version 2. Added 13.4 "Naming policy" |
| 1.4     | 2026-12-01 | Added the English version. Corrected descriptions that did not match the implementation (folder layout, Avalonia reader values, selection keeping, CI platforms, class names)                                                                                                                                                 |
| 1.5     | 2026-12-01 | Change request (requirements 1.2, FR-15 to FR-18): scroll bars always wide, wrapping toggles, font size and zoom per tab, About dialog (7.3, 7.4). Review: docs/reviews/change-review-001.md                                                                                                                                  |
| 1.6     | 2026-12-03 | Native macOS reader (requirements 1.3, phase 2a): added `Platform.MacOS` and `AppKitClipboardReader` (4.4). Updated sections 2, 4.3, 7.1, 9, 10, 11 and 13. Review: docs/reviews/change-review-002.md |
| 1.7     | 2026-12-03 | Preview distribution for macOS (Apple silicon) (requirements 1.4): added `publish-macos` to CI (chapter 11, 13.3). Version 0.4.0. Review: docs/reviews/change-review-003.md |

## 1. Technology choices

| Item        | Choice                                                        | Reason                                                                                                                                                                                              |
| ----------- | ------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Runtime     | .NET 10 (LTS)                                                 | Long-term support release. SDK 10 is available in the development environment.                                                                                                                      |
| GUI         | Avalonia 11.3 (11.3.23)                                       | Proven stable release. Version 12 has large API changes and the support status of related packages (headless testing, etc.) is unclear, so it is not used. Migration will be considered separately. |
| MVVM        | CommunityToolkit.Mvvm 8.4                                     | Source generators keep the code short. MIT.                                                                                                                                                         |
| Tables      | Avalonia.Controls.DataGrid 11.3                               | Columns and sorting. MIT.                                                                                                                                                                           |
| Win32 calls | `LibraryImport` (source-generated P/Invoke)                   | No external dependency. Works well with trimming and AOT.                                                                                                                                           |
| JSON        | System.Text.Json (source generation)                          | Standard library. Trimming friendly.                                                                                                                                                                |
| Testing     | xUnit 2.9 / Avalonia.Headless.XUnit 11.3 / coverlet.collector | Avalonia headless testing supports xUnit 2, so xUnit 2 is used throughout.                                                                                                                          |

All of them are MIT or Apache-2.0 and satisfy C-03.

## 2. Architecture

```text
ClipboardInspector.App  (Avalonia GUI + CLI, WinExe, assembly name ClipboardInspector)
   ├─> ClipboardInspector.Core              (platform independent: model, analysis, formatting, reports, CLI parsing)
   ├─> ClipboardInspector.Platform.Windows  (reading with the Win32 API)
   │          └─> ClipboardInspector.Core
   └─> ClipboardInspector.Platform.MacOS    (reading with AppKit NSPasteboard)
              └─> ClipboardInspector.Core
```

| Assembly         | Responsibility                                                                                                                                                  | Main namespaces                                                                                                |
| ---------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Core             | Data model, reader abstraction (`IClipboardReader`), Windows format table, text encodings, hex formatting, format analyzers, reports, CLI parsing and execution | `Model`, `Formats`, `Text`, `Analysis`, `Analysis.Analyzers`, `Analysis.Analyzers.Windows`, `Reporting`, `Cli` |
| Platform.Windows | `Win32ClipboardReader`, P/Invoke definitions, owner process lookup, console attachment                                                                          | `ClipboardInspector.Platform.Windows`                                                                          |
| Platform.MacOS   | `AppKitClipboardReader`, Objective-C runtime P/Invoke definitions, `PasteboardTypes` (type classification)                                                    | `ClipboardInspector.Platform.MacOS`                                                                            |
| App              | Window, view models, dialogs, reader for Linux using the Avalonia API, localization, entry point                                                      | `Views`, `ViewModels`, `Services`, `Localization`, `Converters`                                                |

Platform.Windows and Platform.MacOS target `net10.0` (without an OS suffix such as `-windows`) and are marked with `[SupportedOSPlatform("windows")]` and `[SupportedOSPlatform("macos")]` respectively, so the whole solution builds on the CI of every platform.

### 2.1 Folder layout

| Path                  | Contents                                                                                   |
| --------------------- | ------------------------------------------------------------------------------------------ |
| `docs/requirements/`  | Requirements                                                                               |
| `docs/design/`        | Design                                                                                     |
| `docs/reviews/`       | Review records, consistency check                                                          |
| `docs/test/`          | Test report                                                                                |
| `docs/development.md` | Development guide (build and test procedures)                                              |
| `src/`                | Product code (3 projects). The application icon is in `src/ClipboardInspector.App/Assets/` |
| `tests/`              | Test code (3 projects)                                                                     |
| `scripts/`            | Build, test and publish scripts; icon generator (`scripts/icon/`)                          |
| `.github/workflows/`  | CI definition                                                                              |

Every document exists in English (`*.md`) and Japanese (`*.ja.md`).

## 3. Data model (Core/Model)

```csharp
enum FormatKind { Standard, Registered, Win32Private, GdiObject, Other, Unclassified }   // Win32Private, GdiObject and Other are Windows only; Unclassified when there is no classification
enum StorageKind { Bytes, GdiBitmap, GdiEnhancedMetafile, GdiPalette, None }   // Gdi* are Windows only
enum EntryStatus { Ok, Truncated, Unreadable, Error }

sealed record ClipboardFormatEntry(
    int Index,              // zero-based, enumeration order
    uint? Win32FormatId,    // Windows format ID (CF_* / registered). Always null on other platforms (X11 atoms are not stored either, because analyzers compare it with CF_*)
    string Name,
    FormatKind Kind,
    StorageKind Storage,
    long OriginalSize,      // size of the data on the clipboard (-1 when unknown)
    byte[] Data,            // bytes read; empty array when nothing was read
    EntryStatus Status,
    string? Message);       // reason for Unreadable/Error, note for Truncated

sealed record ClipboardOwnerInfo(int? ProcessId, string? ProcessName, string? WindowClass);

sealed record ClipboardSnapshot(
    DateTimeOffset CapturedAt, string Platform, long? SequenceNumber,
    ClipboardOwnerInfo? Owner, IReadOnlyList<ClipboardFormatEntry> Formats)
{
    long TotalSize { get; }  // sum of OriginalSize (values >= 0) of the formats
}
```

- When truncated, `Data.Length < OriginalSize` and `Status = Truncated` (D-04).
- IDs are shown as `13 (0x000D)`. Without an ID the cell is empty, and the report contains `null` (D-11).

## 4. Reading

### 4.1 Abstraction (Core/Model)

```csharp
interface IClipboardReader {
    string PlatformName { get; }
    bool SupportsChangeDetection { get; }
    long? GetSequenceNumber();   // cheap; changes whenever the clipboard changes; null when unsupported
    Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken ct = default);
}
sealed record CaptureOptions {
    long MaxBytesPerFormat = 256 MiB;
    int AccessRetryCount = 10;
    TimeSpan AccessRetryInterval = 30 ms;
}
class ClipboardAccessException : Exception  // the clipboard cannot be opened, etc.
```

### 4.2 Win32ClipboardReader (Platform.Windows)

`CaptureAsync` runs on the thread pool with `Task.Run` (NFR-02, D-03). `OpenClipboard(NULL)` works from any thread.

1. Try `OpenClipboard(NULL)` `AccessRetryCount` times at `AccessRetryInterval` intervals (FR-05). If all attempts fail, throw `ClipboardAccessException` (with the Win32 error code).
2. Enumerate the formats in order with `EnumClipboardFormats`.
3. Read each format according to its storage (table below). A failure is recorded as `Error` for that format and processing continues.
4. Find the owner with `GetClipboardOwner` → `GetWindowThreadProcessId` / `GetClassName` → `Process.GetProcessById`. Items that cannot be obtained are null.
5. `CloseClipboard` (always, in finally).
6. **After closing**, read `GetClipboardSequenceNumber` and record it in the snapshot (D-01).

| Format                                      | Storage             | Reading                                                                                                     |
| ------------------------------------------- | ------------------- | ----------------------------------------------------------------------------------------------------------- |
| CF_BITMAP(2), CF_DSPBITMAP(0x82)            | GdiBitmap           | Get the BITMAP structure with `GetObject`. Only the first 20 bytes (before the pointer) are analyzed (D-09) |
| CF_ENHMETAFILE(14), CF_DSPENHMETAFILE(0x8E) | GdiEnhancedMetafile | `GetEnhMetaFileBits`                                                                                        |
| CF_PALETTE(9)                               | GdiPalette          | `GetPaletteEntries` (PALETTEENTRY × count)                                                                  |
| CF_OWNERDISPLAY(0x80)                       | None                | Not read (Unreadable: owner display)                                                                        |
| 0x0200 to 0x02FF                            | None                | Not read (Unreadable: private format) (FR-06)                                                               |
| 0x0300 to 0x03FF                            | None                | Not read (Unreadable: GDI object format) (FR-06)                                                            |
| Others                                      | Bytes               | `GlobalSize` / `GlobalLock` / copy up to the limit / `GlobalUnlock`                                         |

Errors (D-08): `GetClipboardData` returns 0 → `Error` "GetClipboardData failed (Win32 error N)". `GlobalLock` returns NULL → `Error`. `GlobalSize` returns 0 → `Ok` with empty data.

Format names: standard formats from the internal table (`Win32ClipboardFormats`), 0xC000 and above from `GetClipboardFormatName`, others get generated names such as `"Private 0x0200"`, `"GDI object 0x0300"`, `"Unknown 0x0042"`.

`GetSequenceNumber()` returns `GetClipboardSequenceNumber()`.

### 4.3 AvaloniaClipboardReader (App, for Linux, phase 1 basic version)

- Enumerates format names with `IClipboard.GetFormatsAsync()` and reads them with `GetDataAsync(name)`. `byte[]` is used as is; `string` is converted to UTF-8 and `Message` notes "returned as a string". Other types are `Unreadable`.
- Runs on the UI thread (an Avalonia restriction). `Win32FormatId = null`, `Kind = Unclassified`, `Storage = Bytes` (or `None` when not read), `SupportsChangeDetection = false` (auto refresh is shown as unavailable).

### 4.4 AppKitClipboardReader (Platform.MacOS, phase 2a)

Reads the AppKit `NSPasteboard` (`generalPasteboard`). It calls the Objective-C runtime's `objc_msgSend` through `LibraryImport` and uses no external binding library.

- `CaptureAsync` runs on the thread pool with `Task.Run` (NSPasteboard can be read from any thread; NFR-02). Each read creates an autorelease pool (`objc_autoreleasePoolPush` / `Pop`).
- In the GUI, Avalonia loads AppKit, but the CLI and the tests do not. The reader therefore first loads `AppKit.framework` with `NativeLibrary.TryLoad`. When it cannot be loaded, or `generalPasteboard` is not available, it throws `ClipboardAccessException`.
- Steps:
  1. Read `changeCount` (before).
  2. For each item in `pasteboardItems`, read each type in `types` order with `dataForType:`. Each (item, type) pair becomes one `ClipboardFormatEntry`. `Index` is a running number.
  3. Read `changeCount` (after). If it differs from before, another application changed the pasteboard while reading, so wait `AccessRetryInterval` and read again from the start (up to `AccessRetryCount` times; the result of the last attempt is returned as is) (FR-05).
  4. The snapshot's `SequenceNumber` is the "after" `changeCount`.
- Each entry: `Win32FormatId = null`, `Name` is the type identifier (UTI), `Kind` comes from `PasteboardTypes.Classify` (`public.*` → Standard, `dyn.*` and the empty string → Unclassified, all others → Registered). `Storage = Bytes`.
- When there are several items, `Message` gives the item position as "Pasteboard item 2 of 3." (after the truncation note, if any). Keeping the selection (D-13) searches by `Name`, so when the same type exists in several items, the first one is selected.
- When `dataForType:` returns nil (for example, the writing application cannot provide promised data), the entry is `Storage = None`, `Error` "The pasteboard returned no data for this type.". Data beyond the limit is not read, and the entry is `Truncated` (FR-07).
- `Owner` is always null (macOS does not tell which application wrote the pasteboard). No format is unsafe to read, so `Unreadable` is not used.
- `GetSequenceNumber()` returns `changeCount` (null when AppKit is not available). `SupportsChangeDetection = true`, so the GUI auto refresh (7.1, every 300 ms) works as is.
- Type classification and the item note live in the platform-independent static class `PasteboardTypes`, so they can be unit tested on every OS.

## 5. Analysis (Core/Analysis)

```csharp
interface IFormatAnalyzer {
    string Name { get; }
    bool CanAnalyze(ClipboardFormatEntry entry);
    AnalysisResult Analyze(ClipboardFormatEntry entry);
}
sealed record AnalysisResult(
    string Analyzer, string Summary,
    IReadOnlyList<AnalysisProperty> Properties,
    string? Text, ImagePreview? Image,
    IReadOnlyList<string> Warnings, string? Error);
sealed record AnalysisProperty(string Name, string Value);
sealed record ImagePreview(byte[] EncodedData, string Format, int? Width, int? Height); // D-10
```

`AnalyzerRegistry.Analyze(entry)`:

1. If there is no data and `Status` is Unreadable/Error, return a result saying so.
2. Check `CanAnalyze` in priority order and use the first analyzer that returns true.
3. If none applies, use `SignatureSniffer` (D-05).
4. If an analyzer throws, catch the exception and return a result with the message in `Error` (D-06, NFR-04).

| Priority | Analyzer             | Target                                                         | Main output                                                                                                                                                          |
| -------- | -------------------- | -------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1        | BitmapHandleAnalyzer | Storage = GdiBitmap                                            | bmType, bmWidth, bmHeight, bmWidthBytes, bmPlanes, bmBitsPixel                                                                                                       |
| 2        | EnhMetaFileAnalyzer  | Storage = GdiEnhancedMetafile                                  | rclBounds, rclFrame, nVersion, nBytes, nRecords, nHandles, description string                                                                                        |
| 3        | PaletteAnalyzer      | Storage = GdiPalette                                           | Count, RGB of the first 16 entries                                                                                                                                   |
| 4        | TextAnalyzer         | ID 1/7/13, text/plain names                                    | Encoding, characters, lines, NUL terminator                                                                                                                          |
| 5        | CfHtmlAnalyzer       | Name "HTML Format"                                             | Header values, offset validation, fragment body                                                                                                                      |
| 6        | HdropAnalyzer        | ID 15                                                          | pFiles, pt, fNC, fWide, file list                                                                                                                                    |
| 7        | FileNameAnalyzer     | "FileName", "FileNameW"                                        | Path                                                                                                                                                                 |
| 8        | DibAnalyzer          | ID 8 / 17                                                      | Header fields, color masks, preview converted to BMP                                                                                                                 |
| 9        | MetafilePictAnalyzer | ID 3 / 0x83                                                    | mm (mapping mode name), xExt, yExt                                                                                                                                   |
| 10       | LocaleAnalyzer       | ID 16                                                          | LCID, culture name                                                                                                                                                   |
| 11       | DropEffectAnalyzer   | Name contains "DropEffect", "Paste Succeeded"                  | Value, DROPEFFECT flag names                                                                                                                                         |
| 12       | RtfAnalyzer          | "Rich Text Format" names, or data starting with `{\rtf`        | RTF version, charset, ansicpg, generator, outline of the text                                                                                                        |
| 13       | UrlAnalyzer          | "UniformResourceLocator(W)", "text/uri-list", "text/x-moz-url" | URL                                                                                                                                                                  |
| 14       | ImageAnalyzer        | Name PNG/JFIF/GIF/image/* or a matching signature              | Format, width, height, bit depth, preview                                                                                                                            |
| Last     | SignatureSniffer     | Everything else                                                | Guessed content type (PNG, JPEG, GIF, BMP, ZIP, PDF, RTF, OLE compound document, XML, HTML, UTF-8/UTF-16 BOM, likely UTF-16LE text, likely ASCII/UTF-8 text, binary) |

Analyzers that only handle Windows-specific formats (BitmapHandle, EnhMetaFile, Palette, CfHtml, Hdrop, FileName, Dib, MetafilePict, Locale, DropEffect) are in `Analysis/Analyzers/Windows` (namespace `ClipboardInspector.Core.Analysis.Analyzers.Windows`). The others are shared analyzers that handle format names of several platforms. The analyzer name shown in reports (`Name`) is independent of the class name and does not change when a class is renamed.

BMP conversion in DibAnalyzer: `bfOffBits = 14 + biSize + masks (12 for BI_BITFIELDS with biSize == 40, 16 for BI_ALPHABITFIELDS) + color table (biClrUsed, or 2^biBitCount when 0 and biBitCount <= 8) × 4`.

Bytes are read with the bounds-checked `Bin` helper (little endian). Out-of-range reads return null instead of throwing, and are recorded in `Warnings`.

## 6. Text encodings and hex formatting (Core/Text)

- `TextEncodingKind { Utf8, Utf16LE, Utf16BE, Ansi, Oem, Latin1 }`
- `TextDecoder.DefaultFor(entry)`: ID 13 → Utf16LE, ID 1 → Ansi, ID 7 → Oem, "HTML Format"/"Rich Text Format" → Utf8 (RTF is ASCII compatible), known formats whose name ends with "W" → Utf16LE, otherwise decided by signature (BOM, likely UTF-16), default Utf8.
- ANSI/OEM use `CultureInfo.CurrentCulture.TextInfo.ANSICodePage / OEMCodePage` with `CodePagesEncodingProvider`. They are Windows code page concepts, so they are offered as choices (`TextDecoder.GetSelectableEncodings`) only on Windows. If automatic detection yields ANSI/OEM on another platform, UTF-8 is used.
- `TextDecoder.Decode(bytes, kind, maxBytes)`: skips the BOM and stops at the first NUL (2-byte units for UTF-16). Input beyond `maxBytes` (1 MiB) is truncated and `IsTruncated` is returned (D-14).
- `HexDumpFormatter.Format(bytes, maxBytes = 64 KiB)`: `00000000  48 65 6C 6C 6F 00 ...  |Hello.|` (extra space every 8 bytes). If there is more data, a line saying so is appended (D-14).

## 7. User interface (App)

```text
+------------------------------------------------------------------------+
| [Refresh F5] [x Auto refresh] [Save data] [Save report] [About F1]     |
+------------------------------------------------------------------------+
| Captured: 12:34:56  Sequence: 1234  Owner: notepad (PID 5678)  Formats: 6  Total: 2KB |
+------------------------------+-----------------------------------------+
| # | ID | Name | Kind | Storage |  | [Overview][Text][Hex][Analysis][Preview] |
|   Size | Status  (DataGrid)  |                                         |
+------------------------------+-----------------------------------------+
| Status / error                                                         |
+------------------------------------------------------------------------+
```

| Tab      | Contents                                                                                                                                                                                          |
| -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Overview | Basic information of the format (ID, name, kind, storage, size, status, message) and the analysis summary                                                                                         |
| Text     | Encoding selection (ComboBox), [x Wrap] checkbox (FR-16), font size (FR-17) and read-only text. [Copy] button                                                                                     |
| Hex      | Hex dump (monospace). Font size (FR-17). Never wrapped; long lines scroll horizontally. [Copy] button                                                                                             |
| Analysis | Analyzer name, table of items and values, warnings and errors, analyzed text (HTML fragment, etc.) with a [x Wrap] checkbox (FR-16). Font size (FR-17) applies to the table and the analyzed text |
| Preview  | Image (when there is an `ImagePreview`), otherwise "No preview". Zoom level (FR-17)                                                                                                               |

### 7.1 View models

- `MainWindowViewModel(IClipboardReader reader, IUserInteraction ui, AnalyzerRegistry analyzers)`
  - State (`IsAutoRefresh` defaults to true): `Formats` (`ObservableCollection<FormatEntryViewModel>`), `SelectedFormat`, `Snapshot`, `SnapshotSummary`, `IsAutoRefresh`, `IsAutoRefreshAvailable`, `IsBusy`, `StatusMessage`, `HasError`.
  - Display of the selected format: `HexText`, `SelectedEncoding`, `TextContent`, `AnalysisResult`, `PreviewImageData` (`byte[]?`, D-12).
  - Commands: `RefreshCommand`, `SaveFormatDataCommand`, `SaveReportCommand` (whether to include data is chosen with the toolbar checkbox `IncludeDataInReport`; no confirmation dialog), `CopyHexCommand`, `CopyTextCommand`, `ShowAboutCommand` (FR-18).
  - Font size and zoom (FR-17): `TextFontSize` (default 14), `HexFontSize` (default 16), `AnalysisFontSize` (default 14), chosen from `FontSizes` (8, 9, 10, 11, 12, 13, 14, 16, 18, 20, 24, 28, 32); `PreviewZoom` (default 1.0) chosen from `PreviewZooms` (0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4, 6, 8). Independent per tab, kept only while the application runs (not saved), not reset by refresh. `PreviewWidth` / `PreviewHeight` = image size × `PreviewZoom` (from `ImagePreview.Width/Height`; NaN when unknown, i.e. natural size).
  - Wrapping (FR-16): `IsTextWrapped` (Text tab) and `IsAnalysisTextWrapped` (Analysis tab), independent of each other, default false. Kept only while the application runs (not saved).
  - `ShowAboutCommand` builds `AboutInfo.Create()` and calls `IUserInteraction.ShowAboutAsync`. Bound to the [About] button and the F1 key.
  - `CheckForChangesAsync()`: calls `RefreshAsync()` when `GetSequenceNumber()` differs from the previous value.
  - Preventing overlap (D-02): a request during a read sets `_pendingRefresh = true` and one more read runs after completion. Callers of later requests also get the running task, so they can wait until the read that covers their request completes (B-06).
  - Keeping the selection (D-13): look up the previous selection in the new list by `Win32FormatId` (by `Name` when there is none). If not found, select the first row.
  - On failure (FR-05): keep the previous list, put the error in `StatusMessage` and set `HasError = true`.
- `FormatEntryViewModel`: display strings and lazily computed (cached) analysis, hex and text.
- Change monitoring (view side): a 300 ms `DispatcherTimer` calls `CheckForChangesAsync()` (NFR-03). Does nothing when `IsAutoRefresh` is false or change detection is unsupported.
- `IUserInteraction`: `PickSaveFileAsync(title, suggestedName, fileTypeName, extension)` → `SaveTarget?` (write stream and display name), `SetClipboardTextAsync(text)`, `ShowAboutAsync(AboutInfo)`. Implemented by `AvaloniaUserInteraction` (`TopLevel.StorageProvider` / `Clipboard`).
- `ClipboardReaderFactory`: the only place that chooses the reader for the platform. `TryCreateNative()` (also used by the CLI; `Win32ClipboardReader` on Windows, `AppKitClipboardReader` on macOS, currently null on Linux) and `Create(TopLevel)` (GUI; `AvaloniaClipboardReader` when there is no native reader).
- `BytesToBitmapConverter`: `byte[]` → `Bitmap`; null on failure.

### 7.2 Localization (D-15)

Static class `Localization/Strings`. At startup it selects the Japanese dictionary when `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja"` and the English dictionary otherwise. XAML refers to it with `{x:Static loc:Strings.Refresh}`. Display names of enum values are also provided by this class. Item names in analysis results stay in English.

### 7.3 About dialog (FR-18)

- `AboutInfo(ProductName, Version, Platform, License, Copyright, RepositoryUrl)` in App/Services, created by `AboutInfo.Create()`:
  - `ProductName`: "Clipboard Inspector".
  - `Version`: `ReportBuilder.ToolVersion` (the same value as `--version`).
  - `Platform`: `RuntimeInformation.OSDescription` and `RuntimeInformation.OSArchitecture`, e.g. "Microsoft Windows 10.0.26300 (X64)".
  - `License`: "MIT License". `Copyright`: `AssemblyCopyrightAttribute` (`Directory.Build.props`).
  - `RepositoryUrl`: `https://github.com/akiratamcat/Clipboard-Inspector`.
- `AboutWindow`: modal dialog owned by the main window, fixed size, not resizable, with the application icon. Shows the items above as label/value rows. The URL is a `HyperlinkButton` that hands the URL to the default browser only when clicked (NFR-06). [Close] button (default and cancel button) and Esc close it.
- Opened with the [About] button at the end of the toolbar and with F1.
- New strings (7.2): Font size / 文字サイズ, Zoom / 表示倍率, About / バージョン情報, About tooltip, Wrap / 折り返す, Close / 閉じる, Version / バージョン, Platform / プラットフォーム, License / ライセンス, Website / Web サイト.

### 7.4 Styles and font sizes (FR-15, FR-17)

- Scroll bars: `App.axaml` sets `AllowAutoHide = False` on all `ScrollViewer`s and `ScrollBar`s, and the attached `ScrollViewer.AllowAutoHide = False` on all `TextBox`es and `DataGrid`s, so scroll bars are always shown expanded. TextBox and DataGrid pass their attached value to the scroll viewer / scroll bars in their templates by template binding, which wins over a style on those parts (found by the headless test during implementation; DataGrid has its own scroll bars outside a ScrollViewer).
- Font sizes: `FontSize` of the text box of each tab (and of the property table in the Analysis tab) is bound to the view model; a ComboBox labeled "Font size" is placed in each tab's tool row. The hex view never gets the `wrap` class.
- Preview zoom: a ComboBox labeled "Zoom" with values shown as percentages. The image width and height are bound to `PreviewWidth` / `PreviewHeight` with `Stretch = Fill`; nearest-neighbor interpolation above 100 % keeps pixels sharp. Because `RenderOptions.BitmapInterpolationMode` cannot be set from XAML styles in Avalonia 11.3, the bindable attached property `ImageScaling.NearestNeighbor` (Views) applies it with `RenderOptions.SetBitmapInterpolationMode`.
- Wrapping: the read-only text boxes get the `wrap` class when wrapping is on (`TextWrapping = Wrap`).

## 8. Report (Core/Reporting, D-17)

```json
{
  "schemaVersion": 2,
  "tool": "Clipboard Inspector",
  "toolVersion": "0.1.0",
  "platform": "Windows",
  "capturedAt": "2026-11-30T12:34:56+09:00",
  "sequenceNumber": 1234,
  "owner": { "processId": 5678, "processName": "notepad", "windowClass": "..." },
  "formatCount": 2,
  "totalSize": 2048,
  "formats": [
    {
      "index": 0, "id": 13, "idHex": "0x000D", "name": "CF_UNICODETEXT",
      "kind": "Standard", "storage": "Bytes",
      "originalSize": 12, "readSize": 12, "status": "Ok", "message": null,
      "analysis": { "analyzer": "Text", "summary": "...", "properties": [ { "name": "...", "value": "..." } ],
                    "warnings": [], "error": null },
      "dataBase64": "..."   // only with includeData
    }
  ]
}
```

Schema versions:

| Version | Tool            | Changes                                                                                                                                                                                                                                                                                                                                                                                                                         |
| ------- | --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1       | 0.1.0           | First version                                                                                                                                                                                                                                                                                                                                                                                                                   |
| 2       | 0.2.0 and later | Renamed enum values for cross-platform support. `storage`: Memory→Bytes, Bitmap→GdiBitmap, EnhMetaFile→GdiEnhancedMetafile, Palette→GdiPalette. `kind`: Private→Win32Private; Other is limited to Windows IDs outside the known ranges, and formats without a classification (basic reader on macOS / Linux) use the new Unclassified. `id` / `idHex` keep their names and hold the Windows format ID (null on other platforms) |

`ReportBuilder.Build(snapshot, analyzers, includeData)` → `ReportDocument`; `ReportBuilder.WriteAsync(stream, doc)` (indented, using a `JsonSerializerContext`).

## 9. CLI (Core/Cli, D-16)

- Arguments: `--report <path>`, `--include-data`, `--help`/`-h`, `--version`. Without arguments the GUI starts.
- `CommandLineParser.Parse(args)` → `CommandLineOptions` (Mode = Gui / Report / Help / Version / Error).
- `CliRunner.RunAsync(options, reader, analyzers, output)` → exit code: 0 success, 1 read or write failure, 2 invalid arguments or unsupported platform.
- CLI reports on Linux return 2 (the Avalonia reader requires the GUI). Windows and macOS write the report with their native readers.
- On Windows, output goes to the parent console via `AttachConsole(ATTACH_PARENT_PROCESS)` (because the application is a WinExe).

## 10. Testing

| Project                | Type        | Contents                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| ---------------------- | ----------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Core.Tests             | Unit        | HexDumpFormatter, TextDecoder, Win32ClipboardFormats and classification, each analyzer (normal and error cases), AnalyzerRegistry, ReportBuilder (JSON round trip), CommandLineParser, CliRunner (fake reader)                                                                                                                                                                                                                                                                                                                                                                                                             |
| Core.Tests             | Robustness  | Feed fixed-seed random and truncated data to all analyzers and check that no exception is thrown (D-19)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| Platform.Windows.Tests | Integration | Put text, registered formats, HDROP, DIB and private formats on the real clipboard and read them; check the sequence number, owner and the exception when locked. Backup/restore fixture, `WindowsFact`, serial execution (D-18). Reading a 10 MiB registered format takes less than 1 second (NFR-01)                                                                                                                                                                                                                                                                                                                     |
| Platform.MacOS.Tests   | Integration | Write UTF-8 text, an application-defined type, several types, several items and PNG to the real pasteboard and read them; check contents, kind, order, item notes and analysis. `changeCount` is the sequence number, empty pasteboard, truncation, CLI report (JSON). Backup/restore fixture for all items and types, `MacFact`, serial execution. Reading 10 MiB takes less than 1 second (NFR-01). Type classification (`PasteboardTypes`) is unit tested on every OS |
| App.Tests              | Unit / UI   | View model (fake reader, fake IUserInteraction: refresh, keeping the selection, keeping results on error, overlap prevention, saving, About command and its contents, wrapping and font size defaults and independence, preview size from zoom), headless display of MainWindow, selection and tab contents, wrapping toggles of both areas, font size selection of each tab applied to the controls, preview zoom applied to the image size, hex view never wraps, every ScrollBar has `AllowAutoHide` false and `IsExpanded` true, About dialog contents and link URL, F1 binding, English/Japanese switching of Strings, `ClipboardReaderFactory.TryCreateNative()` returns the reader for the platform |

## 11. Build and CI (D-20)

- `Directory.Build.props`: `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `Version=0.4.0`, copyright.
- `Directory.Packages.props`: central package management.
- `scripts/build.ps1` (Windows) / `scripts/build.sh` (Linux/macOS): restore → build → test (optionally with coverage) → optionally publish (`win-x64`/`win-arm64`; `osx-arm64` / `linux-x64` etc. with `build.sh`; self-contained single file).
- GitHub Actions `ci.yml`: on push / pull request, build and test on windows-latest, ubuntu-latest and macos-latest; then publish the Windows executables (`publish-windows`) and create the macOS release zip (`publish-macos`, below). Documentation-only changes (`*.md`, `docs/**`, `LICENSE`) do not run CI (`paths-ignore`).
- `publish-macos` (macos-latest, `osx-arm64`): publishes with `build.sh --skip-tests --publish osx-arm64`. Because it publishes on macOS, the .NET SDK adds an ad-hoc signature (Apple silicon does not run unsigned executables). It checks the signature with `codesign --verify` and packs the executable, `LICENSE` and `THIRD-PARTY-NOTICES.md` into `ClipboardInspector-<version>-osx-arm64-preview.zip`. `upload-artifact` drops the executable bit, so the zip is made inside the job with `ditto -c -k --norsrc --noextattr` (keeps the bit, adds no `._*` files). The `-preview` suffix marks it as a test build (requirement NFR-08).
- Open-source documents: `LICENSE` (MIT), `README.md` / `README.ja.md`, `THIRD-PARTY-NOTICES.md` / `THIRD-PARTY-NOTICES.ja.md` (NFR-12).

The integration tests (Platform.Windows.Tests, Platform.MacOS.Tests) are skipped with a reason on other platforms and where the test process cannot use the clipboard (Windows: locked workstation, restricted job, service session, etc.; macOS: AppKit cannot be loaded, etc.). With the environment variable `CLIPBOARD_TESTS_REQUIRED=1` (`build.ps1 -RequireClipboard`, `build.sh --require-clipboard`), an inaccessible clipboard is treated as a failure instead of a skip (tests for other platforms are always skipped).

## 12. Traceability to the requirements

See docs/reviews/consistency-check.md.

## 13. Extending to macOS / Linux (phase 2)

Eventually the macOS and Linux versions will be as detailed as the Windows version. To make that possible, phase 1 follows these rules.

macOS was implemented in version 1.6 as phase 2a (4.4). The macOS column in 13.2 is kept as the proposal the implementation was based on. What remains is the native Linux reader and the macOS distribution format (13.3).

### 13.1 Structure

```text
ClipboardInspector.App
   ├─> ClipboardInspector.Core                 (no change needed: platform independent)
   ├─> ClipboardInspector.Platform.Windows     (implemented)
   ├─> ClipboardInspector.Platform.MacOS       (implemented, 4.4)
   └─> ClipboardInspector.Platform.Linux       (added in phase 2)
```

- Supporting a new platform should only require adding an assembly that implements `IClipboardReader` and a branch in `ClipboardReaderFactory`. Core, view models, UI, reports and CLI do not change.
- Each Platform assembly targets `net10.0` and is marked with `[SupportedOSPlatform]`. The whole solution must stay buildable on every platform (CI builds and tests on Windows, Linux and macOS).

### 13.2 Reading per platform (proposal)

| Item                         | macOS                                                                                                                            | Linux                                                                                                                                                 |
| ---------------------------- | -------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| API                          | AppKit `NSPasteboard` (call the Objective-C runtime via P/Invoke: `objc_msgSend`)                                                | X11: `CLIPBOARD` selection and `TARGETS` (Xlib via P/Invoke). Wayland: `wl-paste --list-types` / `wl-paste --type` or the `wlr-data-control` protocol |
| Format identification        | UTIs (`public.utf8-plain-text`, `public.png`, etc.). Several items per `pasteboardItems`                                         | MIME types (`text/plain;charset=utf-8`, `image/png`, etc.) and X11 atoms (`UTF8_STRING`, `TARGETS`, etc.)                                             |
| Change detection             | `changeCount` (equivalent to the Windows sequence number)                                                                        | X11: XFixes `SelectionNotify`. Wayland: data-control offer events. Polling plus content hash where unsupported                                        |
| Owner                        | Not available (only a guess via `NSWorkspace.frontmostApplication`). `WindowClass` is always null                                | X11: `XGetSelectionOwner` → `_NET_WM_PID`; `WindowClass` holds `WM_CLASS`. Wayland: not available                                                     |
| `Win32FormatId`              | null                                                                                                                             | null (X11 atom numbers are not stored either, because analyzers compare it with CF_*)                                                                 |
| `FormatKind` / `StorageKind` | `Standard` (`public.*`, etc.) / `Registered` when they can be classified, otherwise `Unclassified`. Storage is `Bytes` or `None` | Same (`Gdi*`, `Win32Private` and `Other` are not used)                                                                                                |

### 13.3 Preparations already made in phase 1

- Model: `Win32FormatId`, `Owner` and `SequenceNumber` are nullable, and the UI and reports handle null. Windows-specific enum values are marked with `Win32` / `Gdi`.
- Analyzers: MIME / UTI format names are recognized too (`text/plain*`, `text/uri-list`, `text/x-moz-url`, `text/rtf`, `public.rtf`, `public.png`, `public.utf8-plain-text`, `image/*`, etc.). Formats specific to macOS / Linux only need new analyzers.
- Change detection: abstracted by `IClipboardReader.SupportsChangeDetection` / `GetSequenceNumber()`. macOS `changeCount` fits as is.
- CLI: once `ClipboardReaderFactory.TryCreateNative()` returns a native reader, CLI reports work as they are.
- Distribution: `build.sh --publish osx-arm64` / `linux-x64` creates self-contained builds. The macOS (Apple silicon) build is distributed as a preview from version 1.7 (chapter 11). Packaging as a `.app` with Developer ID signing and notarization on macOS, distribution for Intel Macs, and AppImage or similar on Linux will be considered in phase 2.

### 13.4 Naming policy

| Target                                                   | Policy                                                                                              | Examples                                                                                                       |
| -------------------------------------------------------- | --------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Projects (assemblies)                                    | Split by OS name                                                                                    | `Platform.Windows`, `Platform.MacOS`, `Platform.Linux`                                                         |
| Reader classes                                           | Named after the API they use, because one OS can have several mechanisms (X11 and Wayland on Linux) | `Win32ClipboardReader`, `AppKitClipboardReader` (NSPasteboard), `X11ClipboardReader`, `WaylandClipboardReader` |
| Platform-specific types, members and enum values in Core | Include the OS / API in the name instead of a generic name                                          | `Win32ClipboardFormats`, `Win32FormatId`, `FormatKind.Win32Private`, `StorageKind.GdiBitmap`                   |
| Analyzers that only handle platform-specific formats     | Put them in a namespace per platform                                                                | `Analysis.Analyzers.Windows` (later `Analysis.Analyzers.MacOS`, etc.)                                          |
| Creating native readers                                  | Add a branch per platform to `ClipboardReaderFactory.TryCreateNative()`                             |                                                                                                                |
