# Clipboard Inspector

<img src="src/ClipboardInspector.App/Assets/app-512.png" alt="" width="96" height="96">

A GUI tool to inspect everything on the clipboard: every format, its raw bytes, and decoded details.
Built with C# / .NET 10 and [Avalonia UI](https://avaloniaui.net/).

[日本語 README](README.ja.md)

> Status: early development (v0.4). Windows is fully supported. macOS reads the pasteboard natively (NSPasteboard)
> with everything except the owner process. Linux currently has a basic viewer (format names and data via the Avalonia API);
> a native detailed reader is planned. Prebuilt executables are provided for Windows, and as a **preview (test build)** for macOS on Apple silicon.

## Features

- Lists all clipboard formats in enumeration order: ID (decimal/hex), name, kind (standard / registered / private /
  GDI object), storage (bytes / GDI bitmap / GDI enhanced metafile / GDI palette), size and read status.
- Snapshot information: capture time, clipboard sequence number (macOS: change count), owner process and window class (Windows).
- Auto refresh when the clipboard changes (can be turned off), manual refresh with **F5**.
- Views for the selected format:
  - **Overview** – basic properties and analysis summary
  - **Text** – decoded text with selectable encoding (UTF-8, UTF-16LE/BE, ANSI, OEM, Latin-1)
  - **Hex** – classic hex dump (first 64 KiB)
  - **Analysis** – parsed structure (see below)
  - **Preview** – images (DIB/DIBV5, PNG, JPEG, GIF, BMP)
  - Font size per tab, zoom for the preview, and a wrap toggle for text
- Analyzers: CF_TEXT / CF_UNICODETEXT, HTML Format (header and offset validation), CF_HDROP, FileName(W),
  CF_DIB / CF_DIBV5, PNG / JPEG / GIF / BMP, CF_LOCALE, DropEffect, Rich Text Format (plain text extraction),
  URLs, CF_BITMAP, CF_ENHMETAFILE, CF_METAFILEPICT, CF_PALETTE, and signature sniffing for everything else.
- Save the raw data of a format, or a JSON report of the whole clipboard (optionally with Base64 data).
- Command line mode for automation.
- English and Japanese UI (follows the OS UI language). About dialog (**F1**).
- Never writes to the clipboard unless you press a **Copy** button, and never uses the network.

## Download

Prebuilt executables are on the [Releases](https://github.com/akiratamcat/Clipboard-Inspector/releases) page. Each zip contains one self-contained executable (.NET does not need to be installed), `LICENSE` and `THIRD-PARTY-NOTICES.md`.

| Platform              | File                                                                          |
| --------------------- | ----------------------------------------------------------------------------- |
| Windows (x64 / Arm64) | `ClipboardInspector-<version>-win-x64.zip` / `ClipboardInspector-<version>-win-arm64.zip` |
| macOS (Apple silicon), **preview** | `ClipboardInspector-<version>-osx-arm64-preview.zip`             |

The macOS build is a **preview (test build)**: it has been tested less than the Windows build and may have problems. Please report any you find in [Issues](https://github.com/akiratamcat/Clipboard-Inspector/issues). For an Intel Mac or Linux, [build from source](#building-on-macos).

### First start on macOS

The macOS executable is not signed with an Apple Developer ID or notarized, so Gatekeeper blocks it the first time ("Apple could not verify ..."). Allow it once in one of these ways:

- In Terminal, remove the quarantine attribute and start it:

  ```bash
  cd ~/Downloads/ClipboardInspector-0.4.0-osx-arm64-preview
  xattr -d com.apple.quarantine ClipboardInspector
  ./ClipboardInspector
  ```

- Or double-click it and close the warning, then open **System Settings** > **Privacy & Security** and click **Open Anyway** for ClipboardInspector.

It is a single executable, not a `.app` bundle. Starting it from Finder also opens a Terminal window.

## Command line

```text
ClipboardInspector --report clipboard.json [--include-data]
ClipboardInspector --report -          # write JSON to standard output
ClipboardInspector --version
ClipboardInspector --help
```

Exit codes: `0` success, `1` failure (e.g. clipboard locked), `2` invalid arguments or unsupported platform.

## Build

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download).

See the [development guide](docs/development.md) for all build and test options, filtering tests, output locations, CI and the release procedure.

```powershell
./scripts/build.ps1                                  # restore, build, test (Release)
./scripts/build.ps1 -Coverage                        # with code coverage
./scripts/build.ps1 -Publish -Runtime win-x64        # self-contained single-file exe in artifacts/publish
```

### Building on macOS

A prebuilt preview executable for Apple silicon is on the Releases page ([Download](#download)). To build it yourself, or for an Intel Mac:

```bash
# 1. Install the .NET SDK 10 (with Homebrew; asks for your administrator password)
brew install --cask dotnet-sdk@10

# 2. Get the source
git clone https://github.com/akiratamcat/Clipboard-Inspector.git
cd Clipboard-Inspector

# 3. Create the executable (Apple silicon: osx-arm64, Intel: osx-x64)
./scripts/build.sh --skip-tests --publish osx-arm64

# 4. Start it
./artifacts/publish/osx-arm64/ClipboardInspector
```

- Open a new terminal after installing the SDK, so that the `dotnet` command is found.
- `uname -m` prints `arm64` on Apple silicon and `x86_64` on Intel.
- Without `--skip-tests`, the automated tests also run. While they run, the clipboard is overwritten; it is restored afterwards.
- The result is a single self-contained file (about 100 MB) that also runs on Macs without .NET. Other ways to install the SDK and more notes are in the [development guide](docs/development.md#36-building-for-macos--linux).

### Building on Linux

`./scripts/build.sh --publish linux-x64`. Required libraries and notes are in the [development guide](docs/development.md#36-building-for-macos--linux).

Run from source: `dotnet run --project src/ClipboardInspector.App`.

### Tests

| Project                                     | Contents                                                                                       |
| ------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `ClipboardInspector.Core.Tests`             | Unit tests for analyzers, text/hex formatting, reports, CLI, robustness against malformed data |
| `ClipboardInspector.Platform.Windows.Tests` | Integration tests against the real Windows clipboard (the clipboard is backed up and restored) |
| `ClipboardInspector.Platform.MacOS.Tests`   | Integration tests against the real macOS pasteboard (the pasteboard is backed up and restored) |
| `ClipboardInspector.App.Tests`              | View model tests and headless UI tests (Avalonia.Headless)                                     |

Each integration test project runs only on its own platform and is skipped elsewhere. The Windows integration tests are also skipped when the test process cannot open the clipboard (for example while the
workstation is locked, in a disconnected remote desktop session, or inside a restricted sandbox), and the macOS ones when the pasteboard cannot be used. Set `CLIPBOARD_TESTS_REQUIRED=1` (or `build.ps1 -RequireClipboard` / `build.sh --require-clipboard`) to make them fail instead.

## Project layout

```text
docs/        requirements, design, reviews, test report, development guide (English and Japanese)
src/         ClipboardInspector.Core / .Platform.Windows / .Platform.MacOS / .App
tests/       test projects
scripts/     build scripts
.github/     CI (Windows, Linux, macOS)
```

## License

[MIT](LICENSE). Third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
