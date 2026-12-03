# Clipboard Inspector 設計書

| 項目    | 内容                  |
| ------- | --------------------- |
| 文書 ID | DES-001               |
| 版      | 1.7                   |
| 作成日  | 2026-11-30            |
| 入力    | REQ-001 要件書 版 1.4 |

[English](design.md)

## 改版履歴

| 版  | 日付       | 内容                                                                                                                                                                                                                                                                                                    |
| --- | ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 0.1 | 2026-11-30 | 初版                                                                                                                                                                                                                                                                                                    |
| 1.0 | 2026-11-30 | レビュー（docs/reviews/design-review.ja.md、指摘 D-01〜D-20）を反映                                                                                                                                                                                                                                     |
| 1.1 | 2026-11-30 | 整合性確認（I-03 等）を反映。性能テスト、OSS 文書、自動更新の既定値を追記                                                                                                                                                                                                                               |
| 1.2 | 2026-12-01 | 実装時の変更を反映（レポートのデータ同梱はチェックボックスで指定、`IUserInteraction` の形、`ClipboardReaderFactory`、結合テストのスキップ条件）。13 章「macOS / Linux 版への拡張方針」を追加                                                                                                            |
| 1.3 | 2026-12-01 | 他 OS 対応に向けたシンボル名の見直し（`Win32FormatId`、`Win32ClipboardFormats`、`StorageKind`／`FormatKind` の値、`AccessRetry*`、`TryCreateNative`、`GetSequenceNumber`、`CfHtmlAnalyzer`、Windows 用解析器の名前空間、ANSI/OEM は Windows のみ）。レポートのスキーマを版 2 に。13.4「命名方針」を追加 |
| 1.4 | 2026-12-01 | 英語版を追加。実装と食い違っていた記述を修正（フォルダ構成、Avalonia 読み取りの値、選択維持、CI の OS、クラス名）                                                                                                                                                                                       |
| 1.5 | 2026-12-01 | 変更要求（要件 1.2、FR-15〜FR-18）を反映：スクロールバーを常に太く、折り返しの切り替え、タブごとのフォントサイズと表示倍率、About ダイアログ（7.3、7.4）。レビュー：docs/reviews/change-review-001.ja.md                                                                                                |
| 1.6 | 2026-12-03 | macOS のネイティブ読み取り（要件 1.3、フェーズ 2a）：`Platform.MacOS` と `AppKitClipboardReader`（4.4）を追加。2、4.3、7.1、9、10、11、13 章を更新。レビュー：docs/reviews/change-review-002.ja.md |
| 1.7 | 2026-12-03 | macOS（Apple シリコン）版のテスト版の配布（要件 1.4）：CI に `publish-macos` を追加（11 章、13.3）。バージョン 0.4.0。レビュー：docs/reviews/change-review-003.ja.md |

## 1. 技術選定

| 項目           | 選定                                                          | 理由                                                                                                                                           |
| -------------- | ------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| ランタイム     | .NET 10（LTS）                                                | 長期サポート版。開発環境に SDK 10 あり。                                                                                                       |
| GUI            | Avalonia 11.3 系（11.3.23）                                   | 安定版として実績がある。12 系は API 変更が大きく、周辺パッケージ（ヘッドレステスト等）の対応状況も読みにくいため見送る。将来の移行は別途検討。 |
| MVVM           | CommunityToolkit.Mvvm 8.4                                     | ソース生成で記述量が少ない。MIT。                                                                                                              |
| 表             | Avalonia.Controls.DataGrid 11.3                               | 列表示・並べ替えが可能。MIT。                                                                                                                  |
| Win32 呼び出し | `LibraryImport`（ソース生成 P/Invoke）                        | 外部依存なし。トリミング・AOT と相性がよい。                                                                                                   |
| JSON           | System.Text.Json（ソース生成）                                | 標準ライブラリ。トリミング対応。                                                                                                               |
| テスト         | xUnit 2.9 / Avalonia.Headless.XUnit 11.3 / coverlet.collector | Avalonia ヘッドレステストが xUnit 2 系に対応しているため 2 系で統一する。                                                                      |

いずれも MIT または Apache-2.0 で、C-03 に適合する。

## 2. 全体構成

```text
ClipboardInspector.App  (Avalonia GUI + CLI, WinExe, アセンブリ名 ClipboardInspector)
   ├─> ClipboardInspector.Core              (OS 非依存：モデル・解析・整形・レポート・CLI 解析)
   ├─> ClipboardInspector.Platform.Windows  (Win32 API による読み取り)
   │          └─> ClipboardInspector.Core
   └─> ClipboardInspector.Platform.MacOS    (AppKit NSPasteboard による読み取り)
              └─> ClipboardInspector.Core
```

| アセンブリ       | 責務                                                                                                                                        | 主な名前空間                                                                                                   |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Core             | データモデル、読み取りの抽象（`IClipboardReader`）、Windows 形式表、文字コード処理、16 進整形、形式解析器、レポート生成、CLI 引数解析・実行 | `Model`, `Formats`, `Text`, `Analysis`, `Analysis.Analyzers`, `Analysis.Analyzers.Windows`, `Reporting`, `Cli` |
| Platform.Windows | `Win32ClipboardReader`、P/Invoke 定義、所有者プロセス解決、コンソール接続                                                                   | `ClipboardInspector.Platform.Windows`                                                                          |
| Platform.MacOS   | `AppKitClipboardReader`、Objective-C ランタイムの P/Invoke 定義、`PasteboardTypes`（型の分類）                                              | `ClipboardInspector.Platform.MacOS`                                                                            |
| App              | 画面、ViewModel、ダイアログ、Avalonia API による Linux 用読み取り、ローカライズ、エントリポイント                                            | `Views`, `ViewModels`, `Services`, `Localization`, `Converters`                                                |

Platform.Windows と Platform.MacOS は `net10.0`（`-windows` などの OS 指定なし）で作り、それぞれ `[SupportedOSPlatform("windows")]`、`[SupportedOSPlatform("macos")]` を付ける。これにより、どの OS の CI でもソリューション全体をビルドできる。

### 2.1 フォルダ構成

| パス                     | 内容                                                                                  |
| ------------------------ | ------------------------------------------------------------------------------------- |
| `docs/requirements/`     | 要件書                                                                                |
| `docs/design/`           | 設計書                                                                                |
| `docs/reviews/`          | レビュー記録、整合性確認                                                              |
| `docs/test/`             | テスト報告                                                                            |
| `docs/development.ja.md` | 開発ガイド（ビルド・テストの手順）                                                    |
| `src/`                   | 製品コード（3 プロジェクト）。アプリのアイコンは `src/ClipboardInspector.App/Assets/` |
| `tests/`                 | テストコード（3 プロジェクト）                                                        |
| `scripts/`               | ビルド・テスト・発行スクリプト、アイコン生成（`scripts/icon/`）                       |
| `.github/workflows/`     | CI 定義                                                                               |

ドキュメントはすべて英語版（`*.md`）と日本語版（`*.ja.md`）の両方を用意する。

## 3. データモデル（Core/Model）

```csharp
enum FormatKind { Standard, Registered, Win32Private, GdiObject, Other, Unclassified }   // Win32Private・GdiObject・Other は Windows のみ。分類情報がない場合は Unclassified
enum StorageKind { Bytes, GdiBitmap, GdiEnhancedMetafile, GdiPalette, None }   // Gdi* は Windows のみ
enum EntryStatus { Ok, Truncated, Unreadable, Error }

sealed record ClipboardFormatEntry(
    int Index,              // 0 起点、列挙順
    uint? Win32FormatId,    // Windows の形式番号（CF_* / 登録形式）。他 OS では常に null（X11 の Atom なども入れない。解析器が CF_* と比較するため）
    string Name,
    FormatKind Kind,
    StorageKind Storage,
    long OriginalSize,      // OS 上のデータサイズ（不明なら -1）
    byte[] Data,            // 読み取ったデータ。読まなかった場合は空配列
    EntryStatus Status,
    string? Message);       // Unreadable/Error の理由、Truncated の説明

sealed record ClipboardOwnerInfo(int? ProcessId, string? ProcessName, string? WindowClass);

sealed record ClipboardSnapshot(
    DateTimeOffset CapturedAt, string Platform, long? SequenceNumber,
    ClipboardOwnerInfo? Owner, IReadOnlyList<ClipboardFormatEntry> Formats)
{
    long TotalSize { get; }  // Formats の OriginalSize（>=0 のもの）の合計
}
```

- 切り詰め時は `Data.Length < OriginalSize` かつ `Status = Truncated`（D-04）。
- ID の表示は `13 (0x000D)` 形式。ID なしは空欄、レポートでは `null`（D-11）。

## 4. 読み取り

### 4.1 抽象（Core/Model）

```csharp
interface IClipboardReader {
    string PlatformName { get; }
    bool SupportsChangeDetection { get; }
    long? GetSequenceNumber();   // 軽量。クリップボードが変われば値が変わる。非対応なら null
    Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken ct = default);
}
sealed record CaptureOptions {
    long MaxBytesPerFormat = 256 MiB;
    int AccessRetryCount = 10;
    TimeSpan AccessRetryInterval = 30 ms;
}
class ClipboardAccessException : Exception  // クリップボードを開けない等
```

### 4.2 Win32ClipboardReader（Platform.Windows）

`CaptureAsync` は `Task.Run` でスレッドプール上で実行する（NFR-02, D-03）。`OpenClipboard(NULL)` は呼び出しスレッドを問わない。

1. `OpenClipboard(NULL)` を `AccessRetryCount` 回、`AccessRetryInterval` 間隔で試行（FR-05）。すべて失敗したら `ClipboardAccessException`（Win32 エラーコード付き）。
2. `EnumClipboardFormats` で順に列挙。
3. 形式ごとに格納方式を決めて読み取る（下表）。個々の失敗はその形式の `Error` とし、処理は続ける。
4. `GetClipboardOwner` → `GetWindowThreadProcessId`・`GetClassName` → `Process.GetProcessById` で所有者を求める。失敗した項目は null。
5. `CloseClipboard`（finally で必ず実行）。
6. **閉じた後に** `GetClipboardSequenceNumber` を読み、スナップショットに記録する（D-01）。

| 形式                                        | 格納方式            | 読み取り                                                                               |
| ------------------------------------------- | ------------------- | -------------------------------------------------------------------------------------- |
| CF_BITMAP(2), CF_DSPBITMAP(0x82)            | GdiBitmap           | `GetObject` で BITMAP 構造体を取得。解析は先頭 20 バイト（ポインタ前まで）のみ（D-09） |
| CF_ENHMETAFILE(14), CF_DSPENHMETAFILE(0x8E) | GdiEnhancedMetafile | `GetEnhMetaFileBits`                                                                   |
| CF_PALETTE(9)                               | GdiPalette          | `GetPaletteEntries`（PALETTEENTRY × 件数）                                             |
| CF_OWNERDISPLAY(0x80)                       | None                | 読まない（Unreadable：所有者描画）                                                     |
| 0x0200〜0x02FF                              | None                | 読まない（Unreadable：プライベート形式）（FR-06）                                      |
| 0x0300〜0x03FF                              | None                | 読まない（Unreadable：GDI オブジェクト形式）（FR-06）                                  |
| 上記以外                                    | Bytes               | `GlobalSize` / `GlobalLock` / 上限までコピー / `GlobalUnlock`                          |

異常時（D-08）：`GetClipboardData` が 0 → `Error`「GetClipboardData failed (Win32 error N)」。`GlobalLock` が NULL → `Error`。`GlobalSize` が 0 → 空データの `Ok`。

形式名：標準形式は内部表（`Win32ClipboardFormats`）、0xC000 以上は `GetClipboardFormatName`、その他は `"Private 0x0200"`、`"GDI object 0x0300"`、`"Unknown 0x0042"` 等の生成名。

`GetSequenceNumber()` は `GetClipboardSequenceNumber()` を返す。

### 4.3 AvaloniaClipboardReader（App、Linux 用・フェーズ 1 基本版）

- `IClipboard.GetFormatsAsync()` で形式名を列挙し、`GetDataAsync(name)` を取得。`byte[]` はそのまま、`string` は UTF-8 に変換して `Message` に「文字列として取得」と記す。それ以外の型は `Unreadable`。
- UI スレッドで実行する（Avalonia の制約）。`Win32FormatId = null`、`Kind = Unclassified`、`Storage = Bytes`（読まない場合は `None`）、`SupportsChangeDetection = false`（自動更新は無効表示）。

### 4.4 AppKitClipboardReader（Platform.MacOS、フェーズ 2a）

AppKit の `NSPasteboard`（`generalPasteboard`）を読む。Objective-C ランタイムの `objc_msgSend` を `LibraryImport` で呼び、外部のバインディングライブラリは使わない。

- `CaptureAsync` は `Task.Run` でスレッドプール上で実行する（NSPasteboard はどのスレッドからでも読める。NFR-02）。読み取りのたびに自動解放プール（`objc_autoreleasePoolPush` / `Pop`）を作る。
- GUI では Avalonia が AppKit を読み込むが、CLI とテストでは読み込まれない。そのため最初に `NativeLibrary.TryLoad` で `AppKit.framework` を読み込む。読み込めないとき、または `generalPasteboard` が得られないときは `ClipboardAccessException`。
- 手順：
  1. `changeCount` を読む（前）。
  2. `pasteboardItems` の各アイテムについて、`types` の順に `dataForType:` で読む。（アイテム, 型）の組 1 つが `ClipboardFormatEntry` 1 つになる。`Index` は通し番号。
  3. `changeCount` を読む（後）。前と違えば、読み取りの間に他のアプリが書き換えたということなので、`AccessRetryInterval` 待ってから最初から読み直す（最大 `AccessRetryCount` 回。最後の回の結果はそのまま返す）（FR-05）。
  4. スナップショットの `SequenceNumber` には「後」の `changeCount` を入れる。
- 各項目：`Win32FormatId = null`、`Name` は型の識別子（UTI）、`Kind` は `PasteboardTypes.Classify` で決める（`public.*` → Standard、`dyn.*` と空文字 → Unclassified、それ以外 → Registered）。`Storage = Bytes`。
- アイテムが複数あるときは、`Message` に「Pasteboard item 2 of 3.」の形でアイテムの位置を書く（切り詰めの説明があれば、その後ろに続ける）。選択維持（D-13）は `Name` で探すので、同じ型が複数のアイテムにあるときは最初のものが選ばれる。
- `dataForType:` が nil を返したとき（書き込んだアプリが遅延データを用意できない等）は、`Storage = None`、`Error`「The pasteboard returned no data for this type.」とする。上限を超える分は読まず、`Truncated` とする（FR-07）。
- `Owner` は常に null（macOS は書き込んだアプリを知らせない）。安全に読めない形式はないので、`Unreadable` は使わない。
- `GetSequenceNumber()` は `changeCount` を返す（AppKit がなければ null）。`SupportsChangeDetection = true` なので、GUI の自動更新（7.1、300 ms ごと）がそのまま使える。
- 型の分類とアイテムの注記は、OS に依存しない静的クラス `PasteboardTypes` に置き、どの OS でも単体テストできるようにする。

## 5. 解析（Core/Analysis）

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

`AnalyzerRegistry.Analyze(entry)`：

1. データが空で `Status` が Unreadable/Error なら、その旨の結果を返す。
2. 優先順に `CanAnalyze` を調べ、最初に真になった解析器を使う。
3. どれも該当しなければ `SignatureSniffer`（D-05）。
4. 解析器が例外を投げたら捕捉し、`Error` に内容を入れた結果を返す（D-06, NFR-04）。

| 優先 | 解析器               | 対象                                                           | 主な出力                                                                                                                                                       |
| ---- | -------------------- | -------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1    | BitmapHandleAnalyzer | Storage = GdiBitmap                                            | bmType, bmWidth, bmHeight, bmWidthBytes, bmPlanes, bmBitsPixel                                                                                                 |
| 2    | EnhMetaFileAnalyzer  | Storage = GdiEnhancedMetafile                                  | rclBounds, rclFrame, nVersion, nBytes, nRecords, nHandles, 説明文字列                                                                                          |
| 3    | PaletteAnalyzer      | Storage = GdiPalette                                           | 件数、先頭 16 件の RGB                                                                                                                                         |
| 4    | TextAnalyzer         | ID 1/7/13、名前 text/plain 系                                  | 文字コード、文字数、行数、終端 NUL                                                                                                                             |
| 5    | CfHtmlAnalyzer       | 名前 "HTML Format"                                             | ヘッダ各値、オフセット検査、フラグメント本文                                                                                                                   |
| 6    | HdropAnalyzer        | ID 15                                                          | pFiles, pt, fNC, fWide, ファイル一覧                                                                                                                           |
| 7    | FileNameAnalyzer     | "FileName", "FileNameW"                                        | パス                                                                                                                                                           |
| 8    | DibAnalyzer          | ID 8 / 17                                                      | ヘッダ各項目、色マスク、BMP 化してプレビュー                                                                                                                   |
| 9    | MetafilePictAnalyzer | ID 3 / 0x83                                                    | mm（写像モード名）、xExt, yExt                                                                                                                                 |
| 10   | LocaleAnalyzer       | ID 16                                                          | LCID、カルチャ名                                                                                                                                               |
| 11   | DropEffectAnalyzer   | 名前に "DropEffect" を含む、"Paste Succeeded"                  | 値、DROPEFFECT フラグ名                                                                                                                                        |
| 12   | RtfAnalyzer          | "Rich Text Format" 系、または先頭が `{\rtf`                    | rtf 版、charset、ansicpg、生成元、本文の概略                                                                                                                   |
| 13   | UrlAnalyzer          | "UniformResourceLocator(W)", "text/uri-list", "text/x-moz-url" | URL                                                                                                                                                            |
| 14   | ImageAnalyzer        | 名前 PNG/JFIF/GIF/image/* またはシグネチャ一致                 | 形式、幅、高さ、ビット深度、プレビュー                                                                                                                         |
| 末尾 | SignatureSniffer     | その他すべて                                                   | 推定した内容の種類（PNG, JPEG, GIF, BMP, ZIP, PDF, RTF, OLE 複合文書, XML, HTML, UTF-8/UTF-16 BOM, UTF-16LE テキスト推定, ASCII/UTF-8 テキスト推定, バイナリ） |

Windows 固有の形式だけを扱う解析器（BitmapHandle、EnhMetaFile、Palette、CfHtml、Hdrop、FileName、Dib、MetafilePict、Locale、DropEffect）は `Analysis/Analyzers/Windows`（名前空間 `ClipboardInspector.Core.Analysis.Analyzers.Windows`）に置く。他は複数 OS の形式名を扱う共通の解析器。レポートに出る解析器名（`Name`）はクラス名と独立しており、改名しても変わらない。

DibAnalyzer の BMP 化：`bfOffBits = 14 + biSize + マスク（BI_BITFIELDS かつ biSize==40 なら 12、BI_ALPHABITFIELDS なら 16）+ 色テーブル（biClrUsed、0 かつ biBitCount<=8 なら 2^biBitCount）× 4`。

バイト列の読み出しは境界検査付きの `Bin`（リトルエンディアン）で行う。範囲外は例外ではなく null を返し、`Warnings` に記録する。

## 6. 文字コード・16 進整形（Core/Text）

- `TextEncodingKind { Utf8, Utf16LE, Utf16BE, Ansi, Oem, Latin1 }`
- `TextDecoder.DefaultFor(entry)`：ID 13 → Utf16LE、ID 1 → Ansi、ID 7 → Oem、"HTML Format"/"Rich Text Format" → Utf8（RTF は ASCII 互換のため）、名前の末尾が "W" の既知形式 → Utf16LE、その他はシグネチャ（BOM、UTF-16 推定）で判定、既定は Utf8。
- ANSI/OEM は `CultureInfo.CurrentCulture.TextInfo.ANSICodePage / OEMCodePage` と `CodePagesEncodingProvider` を使う。Windows のコードページの概念なので、選択肢（`TextDecoder.GetSelectableEncodings`）に出すのは Windows だけ。他 OS で自動判定が ANSI/OEM になった場合は UTF-8 で表示する。
- `TextDecoder.Decode(bytes, kind, maxBytes)`：BOM を除き、最初の NUL（UTF-16 は 2 バイト単位）で打ち切る。`maxBytes`（1 MiB）超は切り詰めて `IsTruncated` を返す（D-14）。
- `HexDumpFormatter.Format(bytes, maxBytes = 64 KiB)`：`00000000  48 65 6C 6C 6F 00 ...  |Hello.|` 形式（8 バイトごとに区切り空白）。超過時は末尾に省略行を付ける（D-14）。

## 7. 画面（App）

```text
+------------------------------------------------------------------------+
| [更新 F5] [x 自動更新] [データ保存] [レポート保存] [バージョン情報 F1]   |
+------------------------------------------------------------------------+
| 取得: 12:34:56  シーケンス番号: 1234  所有者: notepad (PID 5678)  形式: 6  合計: 2KB |
+------------------------------+-----------------------------------------+
| # | ID | 名前 | 種別 | 格納 |  | [概要][テキスト][16進][解析][プレビュー]   |
|   サイズ | 状態  (DataGrid)  |                                         |
+------------------------------+-----------------------------------------+
| ステータス / エラー                                                       |
+------------------------------------------------------------------------+
```

| タブ       | 内容                                                                                                                                                            |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 概要       | 形式の基本情報（ID、名前、種別、格納、サイズ、状態、メッセージ）と解析の要約                                                                                    |
| テキスト   | 文字コード選択（ComboBox）、[x 折り返す] チェックボックス（FR-16）、文字サイズ（FR-17）＋読み取り専用テキスト。[コピー] ボタン                                  |
| 16進       | 16 進ダンプ（等幅）。文字サイズ（FR-17）。折り返さず、長い行は横スクロール。[コピー] ボタン                                                                     |
| 解析       | 解析器名、項目と値の表、警告・エラー、解析テキスト（HTML フラグメント等）と [x 折り返す] チェックボックス（FR-16）。文字サイズ（FR-17）は表と解析テキストに適用 |
| プレビュー | 画像（`ImagePreview` があるとき）。なければ「プレビューなし」。表示倍率（FR-17）                                                                                |

### 7.1 ViewModel

- `MainWindowViewModel(IClipboardReader reader, IUserInteraction ui, AnalyzerRegistry analyzers)`
  - 状態（`IsAutoRefresh` の既定は true）：`Formats`（`ObservableCollection<FormatEntryViewModel>`）、`SelectedFormat`、`Snapshot`、`SnapshotSummary`、`IsAutoRefresh`、`IsAutoRefreshAvailable`、`IsBusy`、`StatusMessage`、`HasError`。
  - 選択形式の表示：`HexText`、`SelectedEncoding`、`TextContent`、`AnalysisResult`、`PreviewImageData`（`byte[]?`、D-12）。
  - コマンド：`RefreshCommand`、`SaveFormatDataCommand`、`SaveReportCommand`（データ同梱はツールバーのチェックボックス `IncludeDataInReport` で指定。確認ダイアログは使わない）、`CopyHexCommand`、`CopyTextCommand`、`ShowAboutCommand`（FR-18）。
  - 文字サイズと表示倍率（FR-17）：`TextFontSize`（既定 14）、`HexFontSize`（既定 16）、`AnalysisFontSize`（既定 14）を `FontSizes`（8、9、10、11、12、13、14、16、18、20、24、28、32）から選ぶ。`PreviewZoom`（既定 1.0）を `PreviewZooms`（0.25、0.5、0.75、1、1.5、2、3、4、6、8）から選ぶ。タブごとに独立し、アプリの実行中だけ保持し（保存しない）、再読み込みでは戻さない。`PreviewWidth` / `PreviewHeight` は画像のサイズ × `PreviewZoom`（`ImagePreview.Width/Height` から計算。不明なら NaN＝元のサイズ）。
  - 折り返し（FR-16）：`IsTextWrapped`（テキストタブ）、`IsAnalysisTextWrapped`（解析タブ）。互いに独立。既定は false。アプリの実行中だけ保持する（保存しない）。
  - `ShowAboutCommand`：`AboutInfo.Create()` で情報を作り、`IUserInteraction.ShowAboutAsync` を呼ぶ。[バージョン情報] ボタンと F1 キーに割り当てる。
  - `CheckForChangesAsync()`：`GetSequenceNumber()` が前回値と異なれば `RefreshAsync()`。
  - 重複防止（D-02）：取得中に要求が来たら `_pendingRefresh = true` とし、完了後に 1 回だけ再実行。後から来た要求の呼び出し元にも実行中のタスクを返し、それを含む更新の完了まで待てるようにする（B-06）。
  - 選択維持（D-13）：再取得前の選択の `Win32FormatId`（なければ `Name`）で新しい一覧から探す。なければ先頭。
  - 失敗時（FR-05）：前回の一覧を残し、`StatusMessage` にエラー、`HasError = true`。
- `FormatEntryViewModel`：表示用文字列と、解析結果・16 進・テキストの遅延計算（キャッシュ）。
- 変更監視（View 側）：`DispatcherTimer` 300 ms で `CheckForChangesAsync()` を呼ぶ（NFR-03）。`IsAutoRefresh` が偽、または非対応なら何もしない。
- `IUserInteraction`：`PickSaveFileAsync(title, suggestedName, fileTypeName, extension)` → `SaveTarget?`（書き込みストリームと表示名）、`SetClipboardTextAsync(text)`、`ShowAboutAsync(AboutInfo)`。実装は `AvaloniaUserInteraction`（`TopLevel.StorageProvider` / `Clipboard`）。
- `ClipboardReaderFactory`：OS に応じて読み取りクラスを選ぶ唯一の場所。`TryCreateNative()`（CLI 用、Windows は `Win32ClipboardReader`、macOS は `AppKitClipboardReader`、Linux は現状 null）と `Create(TopLevel)`（GUI 用、ネイティブ読み取りがなければ `AvaloniaClipboardReader`）。
- `BytesToBitmapConverter`：`byte[]` → `Bitmap`。失敗時は null。

### 7.2 ローカライズ（D-15）

`Localization/Strings` 静的クラス。起動時に `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja"` なら日本語辞書、そうでなければ英語辞書を選ぶ。XAML からは `{x:Static loc:Strings.Refresh}` で参照。列挙値の表示名も同クラスで提供。解析結果の項目名は英語固定。

### 7.3 About ダイアログ（FR-18）

- `AboutInfo(ProductName, Version, Platform, License, Copyright, RepositoryUrl)`（App/Services）。`AboutInfo.Create()` で作る。
  - `ProductName`："Clipboard Inspector"。
  - `Version`：`ReportBuilder.ToolVersion`（`--version` と同じ値）。
  - `Platform`：`RuntimeInformation.OSDescription` と `RuntimeInformation.OSArchitecture`。例："Microsoft Windows 10.0.26300 (X64)"。
  - `License`："MIT License"。`Copyright`：`AssemblyCopyrightAttribute`（`Directory.Build.props`）。
  - `RepositoryUrl`：`https://github.com/akiratamcat/Clipboard-Inspector`。
- `AboutWindow`：メインウィンドウを親とするモーダルダイアログ。固定サイズ（サイズ変更不可）で、アプリのアイコンを付ける。上記を「項目名：値」の行で表示する。URL は `HyperlinkButton` で、クリックしたときだけ既定のブラウザーに渡す（NFR-06）。[閉じる] ボタン（既定ボタン兼キャンセルボタン）と Esc で閉じる。
- ツールバー末尾の [バージョン情報] ボタンと F1 キーで開く。
- 追加する文字列（7.2）：Font size / 文字サイズ、Zoom / 表示倍率、About / バージョン情報、About のツールチップ、Wrap / 折り返す、Close / 閉じる、Version / バージョン、Platform / プラットフォーム、License / ライセンス、Website / Web サイト。

### 7.4 スタイルと文字サイズ（FR-15、FR-17）

- スクロールバー：`App.axaml` で、すべての `ScrollViewer` と `ScrollBar` に `AllowAutoHide = False` を、すべての `TextBox` と `DataGrid` に添付プロパティ `ScrollViewer.AllowAutoHide = False` を設定し、常に太い状態で表示する。TextBox と DataGrid は、自分の添付プロパティの値をテンプレート内の ScrollViewer やスクロールバーにテンプレートバインドで渡し、それが部品へのスタイルより優先されるため（実装時にヘッドレステストで判明。DataGrid は ScrollViewer の外に自前のスクロールバーを持つ）。
- 文字サイズ：各タブのテキストボックス（解析タブは項目と値の表も）の `FontSize` を ViewModel にバインドする。各タブの操作行に「文字サイズ」の ComboBox を置く。16 進表示には `wrap` クラスを付けない。
- プレビューの表示倍率：「表示倍率」の ComboBox（値は % で表示）。画像の幅・高さを `PreviewWidth` / `PreviewHeight` にバインドし、`Stretch = Fill` とする。100 % を超える拡大では最近傍補間にして画素をくっきり表示する。Avalonia 11.3 では `RenderOptions.BitmapInterpolationMode` を XAML のスタイルから設定できないため、バインドできる添付プロパティ `ImageScaling.NearestNeighbor`（Views）で `RenderOptions.SetBitmapInterpolationMode` を呼んで設定する。
- 折り返し：折り返しが ON のとき、読み取り専用テキストボックスに `wrap` クラスを付ける（`TextWrapping = Wrap`）。

## 8. レポート（Core/Reporting、D-17）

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
      "dataBase64": "..."   // includeData のときのみ
    }
  ]
}
```

スキーマの版：

| 版  | ツール     | 変更                                                                                                                                                                                                                                                                                                                                                             |
| --- | ---------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 1   | 0.1.0      | 初版                                                                                                                                                                                                                                                                                                                                                             |
| 2   | 0.2.0 以降 | 他 OS 対応に向けた列挙値の改名。`storage`：Memory→Bytes、Bitmap→GdiBitmap、EnhMetaFile→GdiEnhancedMetafile、Palette→GdiPalette。`kind`：Private→Win32Private。Other は「Windows の既知範囲外の番号」に限定し、分類情報がない形式（macOS / Linux の基本読み取り）は新設の Unclassified。`id`／`idHex` は名前を変えず、Windows の形式番号（他 OS では null）を表す |

`ReportBuilder.Build(snapshot, analyzers, includeData)` → `ReportDocument`、`ReportBuilder.WriteAsync(stream, doc)`（インデント付き、`JsonSerializerContext` 使用）。

## 9. CLI（Core/Cli, D-16）

- 引数：`--report <path>`、`--include-data`、`--help`/`-h`、`--version`。引数なしは GUI 起動。
- `CommandLineParser.Parse(args)` → `CommandLineOptions`（Mode = Gui / Report / Help / Version / Error）。
- `CliRunner.RunAsync(options, reader, analyzers, output)` → 終了コード。0 成功、1 取得・書き込み失敗、2 引数誤り・非対応 OS。
- Linux の CLI レポートは 2 を返す（Avalonia 読み取りは GUI 前提のため）。Windows と macOS はネイティブ読み取りで出力する。
- Windows では `AttachConsole(ATTACH_PARENT_PROCESS)` で親コンソールへ出力する（WinExe のため）。

## 10. テスト

| プロジェクト           | 種別     | 内容                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| ---------------------- | -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Core.Tests             | 単体     | HexDumpFormatter、TextDecoder、Win32ClipboardFormats・分類、各解析器（正常・異常）、AnalyzerRegistry、ReportBuilder（JSON 往復）、CommandLineParser、CliRunner（偽の reader）                                                                                                                                                                                                                                                                                                                                                               |
| Core.Tests             | 頑健性   | 固定シード乱数・切り詰めデータを全解析器に与え、例外が出ないこと（D-19）                                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| Platform.Windows.Tests | 結合     | 実クリップボードにテキスト・登録形式・HDROP・DIB・プライベート形式を置いて読み取り、シーケンス番号・所有者・ロック時の例外を確認。退避・復元フィクスチャ、`WindowsFact`、直列実行（D-18）。10 MiB の登録形式の取得が 1 秒以内であること（NFR-01）                                                                                                                                                                                                                                                                                           |
| Platform.MacOS.Tests   | 結合     | 実ペーストボードに UTF-8 テキスト・アプリ定義の型・複数の型・複数のアイテム・PNG を書いて読み取り、内容・種別・順序・アイテムの注記・解析結果を確認。`changeCount` がシーケンス番号になること、空のペーストボード、切り詰め、CLI レポート（JSON）。全アイテム・全型の退避・復元フィクスチャ、`MacFact`、直列実行。10 MiB の取得が 1 秒以内であること（NFR-01）。型の分類（`PasteboardTypes`）はどの OS でも動く単体テスト |
| App.Tests              | 単体・UI | ViewModel（偽 reader・偽 IUserInteraction：更新、選択維持、エラー保持、重複防止、保存、About コマンドと表示内容、折り返しと文字サイズの既定値・独立性、表示倍率からのプレビューのサイズ）、ヘッドレスで MainWindow 表示・選択・タブ内容、2 つの領域の折り返しの切り替え、各タブの文字サイズの選択が部品に反映されること、表示倍率が画像のサイズに反映されること、16 進表示が折り返さないこと、すべての ScrollBar で `AllowAutoHide` が false かつ `IsExpanded` が true、About ダイアログの内容とリンク先、F1 の割り当て、Strings の英日切替、`ClipboardReaderFactory.TryCreateNative()` が OS に合った読み取りクラスを返すこと |

## 11. ビルド・CI（D-20）

- `Directory.Build.props`：`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true`、`Version=0.4.0`、著作権表記。
- `Directory.Packages.props`：中央パッケージ管理。
- `scripts/build.ps1`（Windows）/`scripts/build.sh`（Linux/macOS）：restore → build → test（任意でカバレッジ収集）→ 任意で publish（`win-x64`/`win-arm64`、`build.sh` は `osx-arm64` / `linux-x64` 等。自己完結・単一ファイル）。
- GitHub Actions `ci.yml`：push / PR で windows-latest、ubuntu-latest、macos-latest の 3 つでビルドとテスト。続けて Windows 版の実行ファイルを発行（`publish-windows`）し、macOS 版のリリース用 zip を作る（`publish-macos`、下記）。ドキュメント（`*.md`、`docs/**`、`LICENSE`）だけの変更では動かない（`paths-ignore`）。
- `publish-macos`（macos-latest、`osx-arm64`）：`build.sh --skip-tests --publish osx-arm64` で発行する。macOS 上で発行するので、.NET SDK が簡易署名（ad-hoc）を付ける（Apple シリコンは署名のない実行ファイルを起動しない）。`codesign --verify` で署名を確かめ、実行ファイル・`LICENSE`・`THIRD-PARTY-NOTICES.md` を `ClipboardInspector-<版>-osx-arm64-preview.zip` にまとめる。`upload-artifact` は実行権限を落とすため、zip は `ditto -c -k --norsrc --noextattr` で CI の中で作る（実行権限を保ち、`._*` ファイルを入れない）。ファイル名の `-preview` は、テスト版であることを示す（要件 NFR-08）。
- OSS 文書：`LICENSE`（MIT）、`README.md` / `README.ja.md`、`THIRD-PARTY-NOTICES.md` / `THIRD-PARTY-NOTICES.ja.md`（NFR-12）。

結合テスト（Platform.Windows.Tests、Platform.MacOS.Tests）は、対象の OS でないときと、実行プロセスがクリップボードを使えない環境（Windows：画面ロック中、制限付きジョブ、サービスセッション等。macOS：AppKit を読み込めない等）では理由付きでスキップする。環境変数 `CLIPBOARD_TESTS_REQUIRED=1`（`build.ps1 -RequireClipboard`、`build.sh --require-clipboard`）を指定すると、クリップボードを使えないときにスキップせず失敗として扱う（対象外の OS では常にスキップ）。

## 12. 要件との対応

docs/reviews/consistency-check.ja.md を参照。

## 13. macOS / Linux 版への拡張方針（フェーズ 2）

最終的に macOS 版・Linux 版も Windows 版と同等の詳細さで提供する。そのため、フェーズ 1 から次の点を守る。

macOS は版 1.6 でフェーズ 2a として実装した（4.4）。13.2 の macOS 列は、実装の元になった案として残す。残りは Linux のネイティブ読み取りと、macOS の配布形式（13.3）。

### 13.1 構成

```text
ClipboardInspector.App
   ├─> ClipboardInspector.Core                 （変更不要：OS 非依存）
   ├─> ClipboardInspector.Platform.Windows     （実装済み）
   ├─> ClipboardInspector.Platform.MacOS       （実装済み、4.4）
   └─> ClipboardInspector.Platform.Linux       （フェーズ 2 で追加）
```

- 新しい OS 対応は、`IClipboardReader` を実装したアセンブリを追加し、`ClipboardReaderFactory` に分岐を足すだけで済むようにする。Core・ViewModel・画面・レポート・CLI は変更しない。
- 各 Platform アセンブリは `net10.0` で作り `[SupportedOSPlatform]` を付ける。どの OS でもソリューション全体がビルドできる状態を保つ（CI は Windows / Linux / macOS の 3 OS でビルド・テストする）。

### 13.2 OS ごとの読み取り方式（案）

| 項目                         | macOS                                                                                                           | Linux                                                                                                                                                      |
| ---------------------------- | --------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| API                          | AppKit `NSPasteboard`（Objective-C ランタイムを P/Invoke で呼ぶ：`objc_msgSend`）                               | X11：`CLIPBOARD` セレクションと `TARGETS`（Xlib を P/Invoke）。Wayland：`wl-paste --list-types` / `wl-paste --type` もしくは `wlr-data-control` プロトコル |
| 形式の識別                   | UTI（`public.utf8-plain-text`、`public.png` 等）。`pasteboardItems` 単位で複数アイテム                          | MIME 型（`text/plain;charset=utf-8`、`image/png` 等）と X11 アトム（`UTF8_STRING`、`TARGETS` 等）                                                          |
| 変更検知                     | `changeCount`（Windows のシーケンス番号に相当）                                                                 | X11：XFixes `SelectionNotify`。Wayland：data-control の offer イベント。非対応環境ではポーリング＋内容ハッシュ                                             |
| 所有者                       | 取得不可（`NSWorkspace.frontmostApplication` での推定のみ）。`WindowClass` は常に null                          | X11：`XGetSelectionOwner` → `_NET_WM_PID`、`WindowClass` には `WM_CLASS` を入れる。Wayland：取得不可                                                       |
| `Win32FormatId`              | null                                                                                                            | null（X11 アトム番号も入れない。解析器が CF_* と比較するため）                                                                                             |
| `FormatKind` / `StorageKind` | 分類できるなら `Standard`（`public.*` 等）/ `Registered`、できなければ `Unclassified`。格納は `Bytes` か `None` | 同左（`Gdi*`、`Win32Private`、`Other` は使わない）                                                                                                         |

### 13.3 フェーズ 1 で用意済みの備え

- モデル：`Win32FormatId`・`Owner`・`SequenceNumber` は null 許容。UI とレポートは null を前提に表示する。Windows 固有の列挙値には `Win32`／`Gdi` を付けて区別している。
- 解析器：MIME / UTI の形式名も判定対象にしている（`text/plain*`、`text/uri-list`、`text/x-moz-url`、`text/rtf`、`public.rtf`、`public.png`、`public.utf8-plain-text`、`image/*` 等）。macOS / Linux 固有の形式は解析器を追加するだけで対応できる。
- 変更検知：`IClipboardReader.SupportsChangeDetection` / `GetSequenceNumber()` で抽象化済み。macOS の `changeCount` はそのまま当てはまる。
- CLI：`ClipboardReaderFactory.TryCreateNative()` がネイティブ読み取りを返せば、そのまま CLI レポートが使える。
- 配布：`build.sh --publish osx-arm64` / `linux-x64` で自己完結版を作れる。macOS（Apple シリコン）版は版 1.7 からテスト版として配布する（11 章）。macOS の `.app` 化と Developer ID での署名・公証、Intel Mac 向けの配布、Linux の AppImage 等はフェーズ 2 で検討する。

### 13.4 命名方針

| 対象                                      | 方針                                                                                     | 例                                                                                                              |
| ----------------------------------------- | ---------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------- |
| プロジェクト（アセンブリ）                | OS 名で分ける                                                                            | `Platform.Windows`、`Platform.MacOS`、`Platform.Linux`                                                          |
| 読み取りクラス                            | 使う API の名前を付ける。1 つの OS に複数の方式があり得るため（Linux は X11 と Wayland） | `Win32ClipboardReader`、`AppKitClipboardReader`（NSPasteboard）、`X11ClipboardReader`、`WaylandClipboardReader` |
| Core にある OS 固有の型・メンバー・列挙値 | 名前に OS / API を入れ、汎用名にしない                                                   | `Win32ClipboardFormats`、`Win32FormatId`、`FormatKind.Win32Private`、`StorageKind.GdiBitmap`                    |
| OS 固有の形式だけを扱う解析器             | OS ごとの名前空間に置く                                                                  | `Analysis.Analyzers.Windows`（将来 `Analysis.Analyzers.MacOS` 等）                                              |
| ネイティブ読み取りの生成                  | `ClipboardReaderFactory.TryCreateNative()` に OS ごとの分岐を足す                        |                                                                                                                 |
