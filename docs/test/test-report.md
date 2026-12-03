# Test report

| Item        | Value                                                                                                                                                                                                                             |
| ----------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Target      | Clipboard Inspector 0.1.0 (requirements REQ-001 version 1.1, design DES-001 version 1.2)                                                                                                                                          |
| Date        | 2026-12-01                                                                                                                                                                                                                        |
| Environment | Windows 11 Pro (10.0.26300), .NET SDK 10.0.404, Release configuration                                                                                                                                                             |
| Command     | `./scripts/build.ps1 -Coverage -Publish -Runtime win-x64` (first run), `./scripts/build.ps1 -RequireClipboard -Coverage` (rerun)                                                                                                  |
| Conclusion  | All 164 tests passed (including the Windows integration tests). The integration tests that were skipped in the first run because the clipboard was not accessible were run again, and the test defect B-05 found there was fixed. |

[日本語版](test-report.ja.md)

## 1. Summary

| Test project                              | Passed | Failed | Skipped | Total |
| ----------------------------------------- | ------ | ------ | ------- | ----- |
| ClipboardInspector.Core.Tests             | 127    | 0      | 0       | 127   |
| ClipboardInspector.Platform.Windows.Tests | 11     | 0      | 0       | 11    |
| ClipboardInspector.App.Tests              | 26     | 0      | 0       | 26    |
| Total                                     | 164    | 0      | 0       | 164   |

### Code coverage (line / branch)

| Assembly                            | Line   | Branch | Notes                                         |
| ----------------------------------- | ------ | ------ | --------------------------------------------- |
| ClipboardInspector.Core             | 90.6 % | 76.3 % | By Core.Tests                                 |
| ClipboardInspector (App)            | 80.1 % | 63.2 % | By App.Tests                                  |
| ClipboardInspector.Platform.Windows | 74.8 % | 54.7 % | By Platform.Windows.Tests (integration tests) |

## 2. History of the Windows integration tests

In the first run, opening the clipboard from the test environment (an agent process started from the VS Code extension) failed with Win32 error 5 (access denied), and the integration tests were skipped with a reason (design chapter 11).
PowerShell's `Get-Clipboard` and WinForms' `Clipboard` also failed in the same process, so this was judged to be an environment restriction rather than a defect of the tool, and it was not worked around.
It was later found that Windows was locked (Win+L) during the first run. While the workstation is locked, the input desktop switches to the lock screen and clipboard access from processes on the default desktop is denied, which is the likely cause (after unlocking, the same command could access the clipboard).

Afterwards, the user ran `./scripts/build.ps1 -RequireClipboard` in a normal terminal, and `Locked_clipboard_throws_after_retries` failed (B-05).
After fixing the test, `./scripts/build.ps1 -RequireClipboard -Coverage` was run again and all 11 tests passed.

## 3. Results per requirement

| Requirement                                   | Verification                                                                                                                                                                         | Result                                           |
| --------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------ |
| FR-01 Format list                             | Windows integration (all kinds), headless UI (list display)                                                                                                                          | Passed                                           |
| FR-02 Snapshot information                    | VM tests (owner and sequence number in the summary), Windows integration (owner, sequence number)                                                                                    | Passed                                           |
| FR-03 Manual refresh                          | VM tests                                                                                                                                                                             | Passed                                           |
| FR-04 Auto refresh, keep selection            | VM tests (refresh only on change, nothing when off, keep selection by ID, first row when it disappeared)                                                                             | Passed                                           |
| FR-05 Retry when locked, keep previous result | VM tests (keep the previous result on error), Windows integration (exception after retries)                                                                                          | Passed                                           |
| FR-06 Unreadable formats                      | Unit (classification, reason), VM, Windows integration (0x0200)                                                                                                                      | Passed                                           |
| FR-07 Read limit                              | Windows integration (truncation), conversion tests of the Avalonia reader                                                                                                            | Passed                                           |
| FR-10 Hex view                                | Unit (format, partial last line, 64 KiB limit), UI                                                                                                                                   | Passed                                           |
| FR-11 Text view                               | Unit (6 encodings, BOM, NUL terminator, UTF-16 boundary, truncation), VM (switching encodings)                                                                                       | Passed                                           |
| FR-12 Image preview                           | Unit (DIB to BMP conversion, V5, bit fields, color table, PNG/GIF/JPEG size), UI (Bitmap display)                                                                                    | Passed                                           |
| FR-13 Analysis                                | Unit (normal and error cases of all analyzers)                                                                                                                                       | Passed                                           |
| FR-14 Signature sniffing                      | Unit (ZIP, PDF, OLE, XML, JSON, UTF-16, binary, empty, no false detection of text starting with "BM")                                                                                | Passed                                           |
| FR-20 Save data                               | VM tests (raw data, safe file names, cancel, unreadable)                                                                                                                             | Passed                                           |
| FR-21 Save report                             | Unit (JSON structure, round trip), VM (with and without data)                                                                                                                        | Passed                                           |
| FR-22 Copy                                    | VM tests                                                                                                                                                                             | Passed                                           |
| FR-23 CLI                                     | Unit (argument parsing, exit codes 0/1/2, file and standard output), published exe (`--version` → 0, invalid argument → 2)                                                           | Passed                                           |
| NFR-01 Within 1 second                        | Windows integration (reading and analyzing 10 MiB)                                                                                                                                   | Passed                                           |
| NFR-02 Non-blocking UI                        | Code review (reading and analysis with `Task.Run`)                                                                                                                                   | Passed                                           |
| NFR-04 Corrupted data                         | Unit (20 formats × about 300 patterns of fixed-seed random and truncated data; no exception escapes). This test found an exception leaking for an out-of-range LCID, which was fixed | Passed                                           |
| NFR-07 English/Japanese UI                    | Unit (ja / en / others → English), UI screenshot (Japanese)                                                                                                                          | Passed                                           |
| NFR-08 Distribution                           | win-x64 self-contained single-file publish (about 96 MB), GUI startup check                                                                                                          | Passed                                           |
| NFR-11 Automation                             | One build script runs everything from restore to publish. GitHub Actions workflow (Windows / Linux / macOS) created                                                                  | Script: passed / CI: not run (not yet on GitHub) |

## 4. Defects found during testing

| No   | Description                                                                                                                                                                                                                                                                                                                        | Fix                                                                                                                                                   |
| ---- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| B-01 | An out-of-range CF_LOCALE value let `ArgumentOutOfRangeException` escape from the analyzer                                                                                                                                                                                                                                         | Catch all `ArgumentException`s                                                                                                                        |
| B-02 | The format list columns were too narrow, so kind, storage, size and status were squashed (seen in a headless UI screenshot)                                                                                                                                                                                                        | Use fixed column widths with horizontal scrolling and widen the left pane                                                                             |
| B-03 | An exception in the locking thread of an integration test crashed the test host                                                                                                                                                                                                                                                    | Catch exceptions inside the thread                                                                                                                    |
| B-04 | BMP detection only checked "BM", so text starting with "BM" could be taken for an image (found in review)                                                                                                                                                                                                                          | Also validate the DIB header size and offset, and add tests                                                                                           |
| B-05 | The integration test `Locked_clipboard_throws_after_retries` failed (no exception). The locking thread opened the clipboard with `OpenClipboard(NULL)` and the reader also opened it with `NULL`, so Windows treated them as the same owner and allowed the open while "locked" (a test defect; the product was correct)           | The locking thread creates its own message-only window and opens the clipboard with it                                                                |
| B-06 | A headless UI test failed on the macOS GitHub Actions runner (0 rows in the list). Calling `RefreshAsync()` while the refresh started by showing the window was running only deferred the request and returned immediately, so the test checked before the refresh finished (timing dependent; not reproduced on Windows or Linux) | Return the running task to callers of deferred requests so they can wait for completion. A unit test checks that later requests do not complete early |

## 5. Open items

- ~~Check the CI results on the three platforms after publishing to GitHub.~~ Checked on 2026-12-03 (6.4).
- Native detailed reader for Linux (phase 2, design chapter 13). macOS is covered in chapter 6.

## 6. Additional test: native macOS reader (CR-002)

| Item        | Value                                                                                                  |
| ----------- | ------------------------------------------------------------------------------------------------------ |
| Target      | 0.3.0 working tree plus the changes of CR-002 (requirements REQ-001 version 1.3, design DES-001 version 1.6) |
| Date        | 2026-12-03                                                                                             |
| Environment | macOS 27.2.1 (Apple silicon, arm64), .NET SDK 11.0.100 (targeting `net10.0`), Release configuration    |
| Command     | `./scripts/build.sh --require-clipboard --coverage`                                                    |
| Conclusion  | All 192 tests that ran passed. The 11 Windows integration tests were skipped on macOS, as designed.    |

### 6.1 Summary

| Test project                              | Passed | Failed | Skipped | Total |
| ----------------------------------------- | ------ | ------ | ------- | ----- |
| ClipboardInspector.Core.Tests             | 135    | 0      | 0       | 135   |
| ClipboardInspector.Platform.MacOS.Tests   | 17     | 0      | 0       | 17    |
| ClipboardInspector.App.Tests              | 40     | 0      | 0       | 40    |
| ClipboardInspector.Platform.Windows.Tests | 0      | 0      | 11      | 11    |
| Total                                     | 192    | 0      | 11      | 203   |

The numbers of Core.Tests and App.Tests grew with the changes after 0.1.0 (requirements 1.2 and others). One of the App.Tests is the `ClipboardReaderFactory` test added in CR-002.

Code coverage (line / branch): ClipboardInspector.Platform.MacOS 95.1 % / 70.8 % (by Platform.MacOS.Tests), ClipboardInspector.Core 90.6 % / 76.5 %, ClipboardInspector (App) 82.6 % / 63.7 %.

### 6.2 Results per requirement (macOS)

| Requirement                 | Method                                                                                                                         | Result |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------ | ------ |
| FR-01 Format list           | Mac integration (UTF-8 text, application-defined type, several types in one item, order and notes of several items, indexes)   | Passed |
| FR-02 Snapshot information  | Mac integration (`changeCount` is the sequence number, changes on write and not on read; the owner is null)                    | Passed |
| FR-04 Auto refresh          | Mac integration (`SupportsChangeDetection` is true, `GetSequenceNumber()` changes). View model behavior by the existing VM tests | Passed |
| FR-07 Read limit            | Mac integration (1,000 bytes truncated at a limit of 100)                                                                      | Passed |
| FR-12 / FR-13 Analysis      | Mac integration (text analysis of `public.utf8-plain-text`, image analysis and size of `public.png`)                          | Passed |
| FR-23 CLI                   | Mac integration (`CliRunner` writes JSON with `platform` "macOS" and `id` null). The unpublished app with `--report -` → 0     | Passed |
| NFR-01 Within 1 second      | Mac integration (reading and analyzing 10 MiB; measured 31 ms)                                                                 | Passed |
| NFR-10 Integration tests    | The above. Also checked that the clipboard is restored after the tests (`pbpaste` output matched before and after)             | Passed |

### 6.3 Not yet checked

- Running on an Intel (x64) Mac.
- Visual check of the GUI auto refresh on a real screen.

### 6.4 Results on CI (GitHub Actions)

In the CI run for pull request #1 (commit `adee7d2`, [run 47053087668](https://github.com/akiratamcat/Clipboard-Inspector/actions/runs/47053087668)), all jobs passed on the three platforms.

| OS             | Core.Tests | App.Tests | Platform.MacOS.Tests                       | Platform.Windows.Tests |
| -------------- | ---------- | --------- | ------------------------------------------ | ---------------------- |
| macos-latest   | 135 passed | 40 passed | 17 passed                                  | 11 skipped             |
| ubuntu-latest  | 135 passed | 40 passed | 7 passed (unit), 10 skipped (integration)  | 11 skipped             |
| windows-latest | 135 passed | 40 passed | 7 passed (unit), 10 skipped (integration)  | 11 passed              |

- The builds on Windows and Linux, which could not be checked locally, succeeded without warnings (the fix for M-11 in CR-002 works).
- The pasteboard was usable on the GitHub macOS runner, so the Mac integration tests ran in full instead of being skipped.
- The Windows integration tests also ran in full on CI and passed.
- The following `publish-windows` jobs (win-x64, win-arm64) also succeeded.

## 7. Check of the macOS preview package for release 0.4.0 (CR-003)

| Item        | Value                                                                                             |
| ----------- | ------------------------------------------------------------------------------------------------- |
| Target      | `ClipboardInspector-0.4.0-osx-arm64-preview.zip` made by the CI run for pull request #2 (commit `64e5812`, [run 47055589293](https://github.com/akiratamcat/Clipboard-Inspector/actions/runs/47055589293)) |
| Date        | 2026-12-03                                                                                        |
| Environment | macOS 27.2.1 (Apple silicon, arm64). Downloaded with `gh run download`                            |
| Conclusion  | Passed. All CI jobs (`build-test` on 3 platforms, 2 `publish-windows`, `publish-macos`) also succeeded. |

| Check                  | Result                                                                                             |
| ---------------------- | -------------------------------------------------------------------------------------------------- |
| Contents of the zip    | Only `ClipboardInspector`, `LICENSE` and `THIRD-PARTY-NOTICES.md` (no `._*` files)                |
| Executable bit         | `-rwxr-xr-x` in the zip. The file ran as is after extracting with `ditto`                         |
| Format and signature   | arm64 Mach-O. Ad-hoc signature (`Signature=adhoc`); `codesign --verify` passes                    |
| Start                  | `--version` → `Clipboard Inspector 0.4.0`. `--report -` → JSON with `platform` "macOS" (exit code 0) |
| SHA-256                | `8d7617e97062092d1c67d88ccdf365d1af000b7d2afb9a11953eaa4769b202c5`                                                                                            |

### 7.1 Not yet checked

- Gatekeeper behavior for a file downloaded with a browser (which gets the quarantine attribute), and the first-start steps in the README. Files fetched with `gh run download` get no quarantine attribute, so this was not checked here.
- Visual check of the GUI.
