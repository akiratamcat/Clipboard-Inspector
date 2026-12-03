# Clipboard Inspector Requirements

| Item        | Value      |
| ----------- | ---------- |
| Document ID | REQ-001    |
| Version     | 1.4        |
| Created     | 2026-11-30 |

[日本語版](requirements.ja.md)

## Revision history

| Version | Date       | Changes                                                                                                                                                                                                                  |
| ------- | ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| 0.1     | 2026-11-30 | First draft                                                                                                                                                                                                              |
| 1.0     | 2026-11-30 | Applied the review (docs/reviews/requirements-review.md, findings R-01 to R-18)                                                                                                                                          |
| 1.1     | 2026-11-30 | Applied the consistency check (docs/reviews/consistency-check.md, I-01/I-02). Stated in 3.1 which requirements are out of scope on other platforms                                                                       |
| 1.2     | 2026-12-01 | Change request: always-wide scroll bars (FR-15), text wrapping toggle (FR-16), font size and zoom per tab (FR-17), About dialog (FR-18). Clarified NFR-06 for opening the URL. Review: docs/reviews/change-review-001.md |
| 1.3     | 2026-12-03 | Brought the native macOS reader (NSPasteboard) forward from phase 2 as phase 2a (3.1, FR-01, FR-02, FR-05, NFR-02, NFR-08, NFR-10, NFR-11, section 7). Corrected the CI platforms in NFR-11 to match reality (three platforms). Review: docs/reviews/change-review-002.md |
| 1.4     | 2026-12-03 | Distribute an executable for macOS (Apple silicon) as a preview (NFR-08, 3.1). Review: docs/reviews/change-review-003.md |

## 1. Purpose

Provide a GUI tool that inspects the contents of the operating system clipboard in detail, format by format.
The main goal is to let application developers check and debug "which application put what, in which formats".

## 2. Target users

- Software developers who implement and debug clipboard integration
- Support staff and advanced users who investigate copy-and-paste problems

## 3. Assumptions and constraints

| ID   | Description                                                                                                                                      |
| ---- | ------------------------------------------------------------------------------------------------------------------------------------------------ |
| C-01 | The language is C# and the GUI framework is Avalonia UI.                                                                                         |
| C-02 | Target platforms are Windows, macOS and Linux. Development is split into phases (section 3.1).                                                   |
| C-03 | Published on GitHub as open source under the MIT License. Dependencies are limited to licenses compatible with MIT (MIT, Apache-2.0, BSD, etc.). |
| C-04 | Building and testing are automated as far as possible.                                                                                           |

### 3.1 Phases

| Phase                | Scope                                                                                                                                                                                                                            |
| -------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1 (this development) | Windows: detailed version using native OS APIs (all mandatory requirements in this document). macOS / Linux: basic version using the standard Avalonia API (list of format names, text and byte views). It must build and start. |
| 2a                   | macOS: detailed version using the native AppKit reader (NSPasteboard).                                                                                                                                                           |
| 2 (future)           | Detailed version for Linux (X11 / Wayland) using a native reader. Distribution format for macOS (`.app`, Developer ID signing and notarization) and distribution for Intel Macs.                                                                                              |

For the Linux version (the phase 1 basic version), the following requirements are out of scope (handled in phase 2): the sequence number and owner in FR-02, FR-04 (auto refresh), FR-06, FR-07 and FR-23 (CLI).

For the macOS version (phase 2a), only these two are out of scope: the owner in FR-02 (macOS does not tell which application wrote the pasteboard) and FR-06 (all pasteboard data on macOS is bytes, so no format is unsafe to read).

## 4. Terms

| Term              | Meaning                                                                                                         |
| ----------------- | --------------------------------------------------------------------------------------------------------------- |
| Format            | One data representation on the clipboard. On Windows it has a numeric ID and a name (e.g. 13 = CF_UNICODETEXT). |
| Standard format   | A format predefined by the OS (Windows CF_*, IDs 1 to 0x11, etc.).                                              |
| Registered format | A format registered by an application with RegisterClipboardFormat (IDs 0xC000 to 0xFFFF).                      |
| Snapshot          | The result of reading the whole clipboard at one point in time.                                                 |

## 5. Functional requirements

### 5.1 Reading

| ID    | Requirement                                                                                                                                                                                                                                                                                                                                                                                                                                    | Priority  |
| ----- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------- |
| FR-01 | List all formats on the clipboard in the order they were placed. Each row shows: index, format ID (decimal and hexadecimal), format name, kind (standard / registered / private / GDI object / other / unclassified; private, GDI object and other are Windows only), storage (bytes / GDI bitmap / GDI enhanced metafile / GDI palette / none; GDI is Windows only), data size (bytes), and status (OK / truncated / unreadable with reason). On macOS, each type (UTI) of each pasteboard item is one format, listed in item order and then in the order of the item's types. When there are several items, show which item each type belongs to. | Mandatory |
| FR-02 | Show snapshot information: capture time, sequence number (Windows; the NSPasteboard changeCount on macOS), process name and PID of the owner window (Windows, when available), number of formats and total size.                                                                                                                                                                                                                                                                      | Mandatory |
| FR-03 | The clipboard can be read again manually (button and F5 key).                                                                                                                                                                                                                                                                                                                                                                                  | Mandatory |
| FR-04 | Clipboard changes are detected and the clipboard is read again automatically. Auto refresh can be turned on and off (default on). After a refresh, the selection is kept if the same format still exists.                                                                                                                                                                                                                                      | Mandatory |
| FR-05 | When another process has the clipboard open, retry at short intervals; if it still fails, show an error and keep the previous result. On macOS (the pasteboard has no lock), read again, up to the same number of times, when the contents change while reading.                                                                                                                                                                                                                                                                                                          | Mandatory |
| FR-06 | Formats that cannot be read safely (Windows private formats 0x0200 to 0x02FF, GDI object formats 0x0300 to 0x03FF, unknown GDI handle formats, etc.) are not read and are shown as "unreadable (reason)".                                                                                                                                                                                                                                      | Mandatory |
| FR-07 | The size read per format has an upper limit (default 256 MiB). Larger data is read only up to the limit and shown as "truncated".                                                                                                                                                                                                                                                                                                              | Mandatory |

### 5.2 Display

| ID    | Requirement                                                                                                                                                                                                                                                                                                                                                                                                                                    | Priority    |
| ----- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------- |
| FR-10 | Show the data of the selected format as a hex dump (offset, 16 bytes per line, ASCII column). Only the first 64 KiB is shown; if there is more, say so.                                                                                                                                                                                                                                                                                        | Mandatory   |
| FR-11 | Show the data of the selected format as text. The encoding is chosen automatically from the format (CF_UNICODETEXT = UTF-16LE, CF_TEXT = the system ANSI code page, CF_OEMTEXT = the OEM code page, HTML Format = UTF-8, etc.), and the user can switch between UTF-8 / UTF-16LE / UTF-16BE / ANSI / OEM / Latin-1 (ANSI / OEM are Windows only). Text after the terminating NUL character is not shown. Up to about the first 1 MiB is shown. | Mandatory   |
| FR-12 | Show a preview of image data. Targets: CF_DIB, CF_DIBV5, PNG (format name "PNG" / "image/png" or a matching signature), JPEG, GIF, BMP. Also show the image width, height and bit depth.                                                                                                                                                                                                                                                       | Mandatory   |
| FR-13 | Analyze the following formats and show the results as a table of items and values (section 5.3).                                                                                                                                                                                                                                                                                                                                               | Mandatory   |
| FR-14 | For formats without an analyzer, guess the kind of content from the leading byte signature (PNG, JPEG, GIF, ZIP, PDF, RTF, UTF-8/16 BOM, etc.) and show it.                                                                                                                                                                                                                                                                                    | Recommended |
| FR-15 | Scroll bars are always shown at their full (wide) width, instead of becoming wide only while the mouse pointer is over them.                                                                                                                                                                                                                                                                                                                   | Recommended |
| FR-16 | Wrapping at the right edge can be turned on and off from the window, independently for the text area of the "Text" tab and for the "Text content" area at the bottom of the "Analysis" tab. The default is off. The setting is not saved and is reset when the application exits.                                                                                                                                                              | Mandatory   |
| FR-17 | The font size can be chosen from the window for each of the "Text", "Hex" and "Analysis" tabs (8 to 32 px). For the "Preview" tab, which shows an image and has no text, the zoom level can be chosen instead (25 % to 800 %). Each tab is set independently. The setting is not saved and is reset when the application exits. The hex dump is not wrapped; long lines are scrolled horizontally.                                             | Mandatory   |
| FR-18 | The window has a UI to open an About dialog (a toolbar button and the F1 key). The dialog shows the software name, version number (the same as `--version`), platform name (name and version of the running OS and CPU architecture), license (MIT License) with the copyright notice, and the GitHub URL.                                                                                                                                     | Mandatory   |

### 5.3 Formats to analyze

| Format                                           | Analysis                                                                                                              |
| ------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------- |
| CF_TEXT / CF_OEMTEXT / CF_UNICODETEXT            | Number of characters, number of lines, whether NUL terminated                                                         |
| HTML Format                                      | Header (Version, StartHTML, EndHTML, StartFragment, EndFragment, SourceURL), fragment body, validation of the offsets |
| CF_HDROP                                         | Number of files, each file path, whether wide characters are used                                                     |
| FileName / FileNameW                             | File path                                                                                                             |
| CF_DIB / CF_DIBV5                                | Fields of BITMAPINFOHEADER / BITMAPV5HEADER (width, height, bit count, compression, color masks, etc.)                |
| CF_LOCALE                                        | LCID and the corresponding culture name                                                                               |
| DWORD formats such as Preferred DropEffect       | Value and DROPEFFECT flag names (COPY / MOVE / LINK)                                                                  |
| Rich Text Format                                 | RTF header information and an outline of the text without control words                                               |
| UniformResourceLocator / UniformResourceLocatorW | URL                                                                                                                   |
| CF_BITMAP                                        | Fields of the BITMAP structure (width, height, bit count)                                                             |
| CF_ENHMETAFILE                                   | Fields of ENHMETAHEADER (bounds, number of records, size)                                                             |

### 5.4 Output

| ID    | Requirement                                                                                                                        | Priority                            |
| ----- | ---------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------- |
| FR-20 | The raw data of the selected format can be saved to a file.                                                                        | Mandatory                           |
| FR-21 | The whole snapshot can be saved as a report (JSON). The user can choose whether to include the data itself as Base64.              | Mandatory                           |
| FR-22 | The contents of the hex dump and text views can be copied to the clipboard by user action.                                         | Recommended                         |
| FR-23 | A command line mode (`--report <path>`) writes the report without showing the GUI and returns success or failure as the exit code. | Mandatory (used by automated tests) |

## 6. Non-functional requirements

| ID     | Category             | Requirement                                                                                                                                                                                                                    |
| ------ | -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| NFR-01 | Performance          | For typical contents (10 MiB or less in total), reading and displaying completes within 1 second.                                                                                                                              |
| NFR-02 | Performance          | Reading the clipboard does not block the UI thread for long (on Windows and macOS it runs in the background).                                                                                                                            |
| NFR-03 | Performance          | Changes are detected within 1 second. The CPU load of monitoring is negligible.                                                                                                                                                |
| NFR-04 | Reliability          | The application does not crash on invalid or corrupted data (inconsistent headers, out-of-range offsets, etc.). An analysis failure is shown as an error of that format.                                                       |
| NFR-05 | Safety               | The application does not write to the clipboard except by explicit user action (FR-22).                                                                                                                                        |
| NFR-06 | Safety               | The application never uses the network, and never saves clipboard contents to a file except by explicit user action. The GitHub URL in the About dialog (FR-18) is only handed to the default browser when the user clicks it. |
| NFR-07 | Internationalization | The UI is available in English and Japanese and follows the OS UI language (English for languages other than Japanese).                                                                                                        |
| NFR-08 | Environment          | Windows 10 / 11 (x64, arm64), using .NET 10. Distributed primarily as a self-contained (runtime included) single executable. For macOS (Apple silicon), a self-contained single executable with an ad-hoc signature is distributed as a preview (test build); its file name and description say so. On Intel Macs and Linux, users build from source.                                                                                                   |
| NFR-09 | Maintainability      | Platform-independent processing (model, analysis, formatting), platform-dependent reading and the GUI are in separate assemblies.                                                                                              |
| NFR-10 | Testing              | The platform-independent part is covered by unit tests. Windows and macOS reading have integration tests that use the real clipboard. The main window is verified with headless GUI tests.                                                |
| NFR-11 | Automation           | Build, test and publish can be run with one script. GitHub Actions builds and tests on Windows, Linux and macOS for every push and pull request.                                                                                      |
| NFR-12 | Open source          | Provide a LICENSE (MIT), a README (English and Japanese) and a list of third-party libraries.                                                                                                                                  |

## 7. Out of scope

- Keeping a clipboard history
- Editing or rewriting data on the clipboard (the copy action of FR-22 places the displayed contents as new text and is not excluded)
- Inspecting drag-and-drop data
- The phase 2 scope (the native detailed reader for Linux, the macOS `.app` format with notarization, and distribution for Intel Macs)
