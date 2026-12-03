# Development guide

How to build Clipboard Inspector and run the automated tests.
For an overview for users, see [README.md](../README.md); for design details, see [design.md](design/design.md).

[日本語版](development.ja.md)

## 1. Prerequisites

| Requirement                                          | Notes                                                                        |
| ---------------------------------------------------- | ---------------------------------------------------------------------------- |
| [.NET SDK 10](https://dotnet.microsoft.com/download) | `dotnet --version` should print 10.0.x                                       |
| PowerShell                                           | On Windows, use `scripts/build.ps1` (Windows PowerShell 5.1 or PowerShell 7) |
| bash                                                 | On Linux / macOS, use `scripts/build.sh`                                     |
| Git                                                  |                                                                              |

Any IDE works (Visual Studio, VS Code + C# Dev Kit, JetBrains Rider, ...).
The solution file is `ClipboardInspector.slnx`.

## 2. Repository layout

```text
src/
  ClipboardInspector.Core/              Platform-independent code (data model, analyzers, reports, CLI)
  ClipboardInspector.Platform.Windows/  Windows clipboard reader (Win32 API)
  ClipboardInspector.Platform.MacOS/    macOS pasteboard reader (AppKit NSPasteboard)
  ClipboardInspector.App/               GUI (Avalonia) and entry point
tests/
  ClipboardInspector.Core.Tests/              Unit tests
  ClipboardInspector.Platform.Windows.Tests/  Windows integration tests (use the real clipboard)
  ClipboardInspector.Platform.MacOS.Tests/    macOS integration tests (use the real pasteboard)
  ClipboardInspector.App.Tests/               View model and headless UI tests
scripts/        Build scripts
artifacts/      Output of the build scripts (not tracked by Git)
docs/           Requirements, design, reviews, test report and this guide
```

Package versions are managed centrally in `Directory.Packages.props`.
Shared settings are in `Directory.Build.props`; all warnings are treated as errors (`TreatWarningsAsErrors`).

Every document exists in English (`*.md`) and Japanese (`*.ja.md`). When you change one, update the other as well.

## 3. Building

### 3.1 Build with the scripts (recommended)

Run from the repository root. The scripts restore packages, build, and run the automated tests.

```powershell
# Windows
./scripts/build.ps1
```

```bash
# Linux / macOS
./scripts/build.sh
```

Options of `build.ps1`:

| Option                          | Description                                                                                                                                   | Default   |
| ------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------- | --------- |
| `-Configuration Debug\|Release` | Build configuration                                                                                                                           | `Release` |
| `-SkipTests`                    | Do not run the automated tests                                                                                                                | (run)     |
| `-Coverage`                     | Collect code coverage                                                                                                                         | (off)     |
| `-RequireClipboard`             | Fail the Windows integration tests instead of skipping them when the clipboard cannot be opened ([4.4](#44-windows-integration-test-caveats)) | (skip)    |
| `-Publish`                      | Create distributable executables ([3.3](#33-creating-distributable-executables))                                                              | (off)     |
| `-Runtime <RID>[,<RID>...]`     | Targets for `-Publish`; several can be given (e.g. `-Runtime win-x64,win-arm64`)                                                              | `win-x64` |

Options of `build.sh`:

| Option                           | Description                                                                        | Default   |
| -------------------------------- | ---------------------------------------------------------------------------------- | --------- |
| `--configuration Debug\|Release` | Build configuration; can also be set with the `CONFIGURATION` environment variable | `Release` |
| `--skip-tests`                   | Do not run the automated tests                                                     | (run)     |
| `--coverage`                     | Collect code coverage                                                              | (off)     |
| `--publish <RID>`                | Create a distributable executable (e.g. `linux-x64`, `osx-arm64`)                  | (off)     |
| `--require-clipboard`            | Fail the macOS integration tests instead of skipping them when the pasteboard cannot be used ([4.5](#45-macos-integration-test-caveats)) | (skip)    |

The Windows integration tests are always skipped on Linux / macOS, and the macOS ones on Linux, whatever the options.
If you see `Permission denied`, run it through bash: `bash scripts/build.sh`.

### 3.2 Build with dotnet directly

```bash
dotnet build ClipboardInspector.slnx                 # Debug configuration
dotnet build ClipboardInspector.slnx -c Release      # Release configuration
```

### 3.3 Creating distributable executables

Creates a self-contained single-file executable that does not require .NET to be installed.

```powershell
./scripts/build.ps1 -Publish -Runtime win-x64              # Windows x64
./scripts/build.ps1 -Publish -Runtime win-x64,win-arm64    # x64 and Arm64
./scripts/build.ps1 -SkipTests -Publish -Runtime win-x64   # without running the tests
```

The output goes to `artifacts/publish/<RID>/` (`ClipboardInspector.exe` on Windows).

### 3.4 Running from source

```bash
dotnet run --project src/ClipboardInspector.App
dotnet run --project src/ClipboardInspector.App -- --report -    # command line mode (JSON to standard output)
```

Arguments after `--` are passed to the application. See "Command line" in the README for the CLI usage.

### 3.5 Application icon

The icon is drawn by the script `scripts/icon/generate-icon.cs` (using SkiaSharp).
To change the design, edit the script, run the following command and commit the generated files.

```bash
dotnet run scripts/icon/generate-icon.cs
```

| Generated file                                  | Purpose                                                                                                                     |
| ----------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `src/ClipboardInspector.App/Assets/app.ico`     | Icon embedded in the Windows executable (`ApplicationIcon`) and the window icon (all platforms); 10 sizes from 16 to 256 px |
| `src/ClipboardInspector.App/Assets/app-512.png` | For the README; also for future macOS (.icns) and Linux (.desktop) packaging                                                |

Sizes of 24 px and below use a simplified drawing.

### 3.6 Building for macOS / Linux

The macOS version reads the pasteboard natively with AppKit (NSPasteboard, design 4.4): everything works, including the sequence number (change count), auto refresh and the command line report (`--report`), except the owner process, which macOS does not provide.
The Linux version is still the phase 1 **basic version** (design chapter 13): you can list format names, view text and bytes, analyze data and save reports in the GUI. The owner and sequence number, auto refresh and the command line report are not available yet.
A release build for macOS on Apple silicon is attached to the releases as a **preview (test build)** (`-osx-arm64-preview.zip`). Release builds for Intel Macs and Linux are not distributed; build them yourself with the steps below.

#### Requirements

| Item | Linux | macOS |
| --- | --- | --- |
| To build | .NET SDK 10, bash | .NET SDK 10, bash (zsh works too) |
| To run | An X11 desktop session. Avalonia 11 uses X11, so a Wayland session needs XWayland (enabled by default on most desktops) | A macOS version supported by .NET 10 ([supported OS list](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)) |
| Libraries needed to run | ICU (`libicu`), `libX11`, `libICE`, `libSM`, `fontconfig` (see below) | None |

Install the Linux libraries with your package manager, for example:

```bash
# Debian / Ubuntu (the libicu package name includes the version, e.g. libicu74)
sudo apt install libicu-dev libx11-6 libice6 libsm6 libfontconfig1

# Fedora
sudo dnf install libicu libX11 libICE libSM fontconfig
```

Desktop distributions usually include them already. Minimal environments such as containers or WSL may lack ICU; the application then stops at startup with "Couldn't find a valid ICU package". For other .NET runtime dependencies, see [.NET dependencies on Linux](https://learn.microsoft.com/dotnet/core/install/linux).

#### Installing the .NET SDK 10 on macOS

Use one of the following. Both need your administrator password.

- Homebrew: `brew install --cask dotnet-sdk@10`
- Installer: download the .NET 10 SDK `.pkg` for your Mac (Arm64 for Apple silicon, x64 for Intel) from [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download/dotnet/10.0) and run it.

Afterwards, open a new terminal and check that `dotnet --list-sdks` shows a `10.0.x` line.

- **Do not install only `dotnet-sdk` (without `@10`).** That cask is the newest SDK (11 at the time of writing) and contains only the newest runtime. SDK 11 can build the project, but the tests and `dotnet run` need the .NET 10 runtime and fail without it. Publishing a self-contained executable works with either.
- `dotnet-sdk@10` installs `dotnet-sdk` (SDK 11) as a dependency, so both are installed. The repository has no `global.json`, so the newest SDK (11) is used for building; this was checked to build without warnings.

#### Building and running from source

```bash
./scripts/build.sh                                  # restore, build, test
dotnet run --project src/ClipboardInspector.App     # start the GUI
```

The Windows integration tests are skipped on macOS / Linux, and the macOS integration tests on Linux. All other tests run. On macOS, the macOS integration tests overwrite the clipboard while they run (see [4.5](#45-macos-integration-test-caveats)).

#### Creating an executable

Build on the target OS (required for macOS, see below).

```bash
./scripts/build.sh --skip-tests --publish linux-x64     # Linux x64
./scripts/build.sh --skip-tests --publish linux-arm64   # Linux Arm64
./scripts/build.sh --skip-tests --publish osx-arm64     # macOS Apple silicon
./scripts/build.sh --skip-tests --publish osx-x64       # macOS Intel
```

The output is a self-contained single file `artifacts/publish/<RID>/ClipboardInspector` (about 90-110 MB). Start it from a terminal:

```bash
chmod +x artifacts/publish/linux-x64/ClipboardInspector   # when the executable bit is missing
./artifacts/publish/linux-x64/ClipboardInspector
```

#### Notes for macOS

- **Build on a Mac.** On Apple silicon, an executable without a code signature is not allowed to run. The .NET SDK adds an ad-hoc signature only when publishing on macOS, so a build made on Windows or Linux cannot be started as is. If you have such a file, sign it ad hoc on the Mac: `codesign --force --sign - ClipboardInspector`.
- When a file was downloaded from the internet, Gatekeeper may block it. Remove the quarantine attribute: `xattr -d com.apple.quarantine ClipboardInspector`.
- The output is a plain executable, not a `.app` bundle, and it has no Dock icon. Packaging as a `.app`, signing with a Developer ID and notarization are planned for phase 2.

#### Building from Windows (for reference)

`./scripts/build.ps1 -SkipTests -Publish -Runtime linux-x64,osx-arm64` also creates Linux and macOS executables on Windows. The Linux build works (confirmed under WSL), but the macOS build cannot be started without signing as described above.

## 4. Automated tests

### 4.1 Test projects

| Project                                     | Type        | Contents                                                                              | Platforms                        |
| ------------------------------------------- | ----------- | ------------------------------------------------------------------------------------- | -------------------------------- |
| `ClipboardInspector.Core.Tests`             | Unit        | Analyzers, text encodings, hex view, reports, CLI, robustness against malformed data  | All                              |
| `ClipboardInspector.Platform.Windows.Tests` | Integration | Writes to and reads from the real Windows clipboard                                   | Windows only (skipped elsewhere) |
| `ClipboardInspector.Platform.MacOS.Tests`   | Integration | Writes to and reads from the real macOS pasteboard; type classification unit tests    | macOS only (unit tests: all)     |
| `ClipboardInspector.App.Tests`              | Unit / UI   | View model, headless rendering of the window (Avalonia.Headless), English/Japanese UI | All                              |

### 4.2 Run with the scripts (recommended)

```powershell
./scripts/build.ps1                     # build, then run all tests
./scripts/build.ps1 -Coverage           # also collect coverage
./scripts/build.ps1 -RequireClipboard   # do not allow the Windows integration tests to be skipped
```

```bash
./scripts/build.sh                      # Linux / macOS: build, then run all tests
./scripts/build.sh --coverage           # also collect coverage
./scripts/build.sh --require-clipboard  # macOS: do not allow the macOS integration tests to be skipped
```

Use `-RequireClipboard` / `--require-clipboard` when you need to be sure the integration tests ran.
Without it, the integration tests are "skipped" where the clipboard cannot be used, and the overall result is still reported as passed.

### 4.3 Run with dotnet test

```bash
# Everything
dotnet test ClipboardInspector.slnx

# One project
dotnet test tests/ClipboardInspector.Core.Tests

# Filter by test class or test name (substring match)
dotnet test tests/ClipboardInspector.Core.Tests --filter "FullyQualifiedName~AnalyzerTests"
dotnet test tests/ClipboardInspector.Core.Tests --filter "FullyQualifiedName~Html"

# Detailed log (also shows skip reasons)
dotnet test ClipboardInspector.slnx --logger "console;verbosity=normal"
```

The environment variable below has the same effect as `-RequireClipboard`.

```powershell
# PowerShell
$env:CLIPBOARD_TESTS_REQUIRED = '1'
dotnet test tests/ClipboardInspector.Platform.Windows.Tests
```

```bash
# bash
CLIPBOARD_TESTS_REQUIRED=1 dotnet test tests/ClipboardInspector.Platform.Windows.Tests
```

### 4.4 Windows integration test caveats

- **The tests overwrite the clipboard.** The previous contents are backed up and restored afterwards, but only byte formats such as text can be restored; GDI formats such as bitmaps are lost. If the clipboard holds something important (an image, for example), paste and save it first.
- Using the clipboard (copying, for example) while the tests run can make them fail.
- The clipboard cannot be opened in the following situations, so the integration tests are skipped:
  - The workstation is locked (Win+L)
  - The remote desktop session is disconnected
  - The tests run from a service or a restricted sandbox
- The skip reason (Win32 error code) is shown in the detailed log ([4.3](#43-run-with-dotnet-test)).

### 4.5 macOS integration test caveats

- **The tests overwrite the clipboard.** Every item and type on the pasteboard is backed up before the tests and restored afterwards. All pasteboard data is bytes, so unlike Windows everything is restored, except data that the writing application only promised and could not provide.
- Copying while the tests run can make them fail, and what you copied is replaced by the restored contents.
- The tests are skipped when AppKit or the pasteboard cannot be used (for example, in a process without access to the window server). The skip reason is shown in the detailed log ([4.3](#43-run-with-dotnet-test)).

### 4.6 Test results and coverage output

| Output                               | Location                                                                                                      |
| ------------------------------------ | ------------------------------------------------------------------------------------------------------------- |
| Test results (TRX)                   | `artifacts/TestResults/*.trx` (when run with the scripts)                                                     |
| Coverage (Cobertura)                 | `artifacts/TestResults/<GUID>/coverage.cobertura.xml` (with `-Coverage` / `--coverage`; one per test project) |
| Screenshots of the headless UI tests | `tests/ClipboardInspector.App.Tests/bin/<configuration>/net10.0/screenshots/*.png`                            |

To view coverage as HTML, use a tool such as ReportGenerator (not included in this repository).

```bash
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"artifacts/TestResults/*/coverage.cobertura.xml" -targetdir:artifacts/coverage-report
```

## 5. CI (GitHub Actions)

`.github/workflows/ci.yml` runs the following on every push to `main` and on every pull request. It can also be started manually ("Run workflow" on the Actions page).

Changes that only touch documentation (`*.md`, files under `docs/`, `LICENSE`) do not run CI. If any other file is changed as well, CI runs.

| Job               | Description                                                                                                                                |
| ----------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| `build-test`      | Builds and runs all tests (with coverage) on Windows, Linux and macOS. Test results are saved as `test-results-<OS>`                       |
| `publish-windows` | After all `build-test` jobs succeed, creates the Windows executables (`win-x64`, `win-arm64`) and saves them as `ClipboardInspector-<RID>` |
| `publish-macos`   | After all `build-test` jobs succeed, creates the macOS executable (`osx-arm64`, ad-hoc signed) and saves the release zip `ClipboardInspector-<version>-osx-arm64-preview.zip` (with `LICENSE` and `THIRD-PARTY-NOTICES.md`) as `ClipboardInspector-osx-arm64` |

Saved files can be downloaded from "Artifacts" at the bottom of each run's page.

The clipboard may not be accessible on the Windows or macOS CI runners either. In that case the integration tests are skipped, so check their results locally.

## 6. Release procedure

1. Increase `<Version>` in `Directory.Build.props`, commit and push.
2. Confirm that all CI jobs succeeded.
3. Download `ClipboardInspector-win-x64`, `ClipboardInspector-win-arm64` and `ClipboardInspector-osx-arm64` from the Artifacts of that run.
4. Windows: add `LICENSE` and `THIRD-PARTY-NOTICES.md` to each and zip them as `ClipboardInspector-<version>-<RID>.zip`. macOS: the artifact already contains the finished `ClipboardInspector-<version>-osx-arm64-preview.zip`; take it out as is (do not re-zip it on Windows, which would drop the executable bit).
5. Create a GitHub release with the tag `v<version>` and attach the zip files. In the release notes, state that the macOS build is a preview (test build), and include the first-start steps for Gatekeeper (README "First start on macOS").

```bash
gh release create v0.4.0 --target <commit> --title "Clipboard Inspector 0.4.0" --notes-file notes.md \
    ClipboardInspector-0.4.0-win-x64.zip ClipboardInspector-0.4.0-win-arm64.zip \
    ClipboardInspector-0.4.0-osx-arm64-preview.zip
```

When you change the JSON report format, increase `ReportBuilder.SchemaVersion` and add a row to the version table in chapter 8 of the design document.

## 7. Coding conventions

- Follow `.editorconfig` for formatting.
- Warnings are errors. When you suppress a warning, keep the scope minimal and explain why in a comment.
- Name platform-specific code according to the naming policy in design section 13.4.
- Update both the English and the Japanese document when you change documentation.
- After a change, confirm that all tests pass with `./scripts/build.ps1 -RequireClipboard` (Windows) or `./scripts/build.sh --require-clipboard` (macOS).
