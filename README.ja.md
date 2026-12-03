# Clipboard Inspector

<img src="src/ClipboardInspector.App/Assets/app-512.png" alt="" width="96" height="96">

クリップボードの中身を、形式（フォーマット）ごとに生データから解析結果まで詳しく調べる GUI ツールです。
C# / .NET 10 と [Avalonia UI](https://avaloniaui.net/) で作っています。

[English README](README.md)

> 状況：開発初期（v0.4）。Windows は全機能に対応しています。macOS は OS ネイティブ（NSPasteboard）の読み取りで、
> 所有者プロセス以外のすべてに対応しています。Linux は現在、Avalonia API による基本表示（形式名とデータ）のみで、
> OS ネイティブの詳細読み取りは今後対応予定です。配布用の実行ファイルは、Windows 版と、**テスト版（preview）**の macOS（Apple シリコン）版があります。

## 機能

- クリップボード上の全形式を格納順に一覧表示：ID（10 進・16 進）、名前、種別（標準／登録／プライベート／GDI オブジェクト）、
  格納方式（バイト列／GDI ビットマップ／GDI 拡張メタファイル／GDI パレット）、サイズ、読み取り状態
- スナップショット情報：取得日時、シーケンス番号（macOS では changeCount）、所有者プロセスとウィンドウクラス（Windows）
- クリップボード変更時の自動更新（OFF 可）、**F5** で手動更新
- 選択した形式の表示
  - **概要**：基本情報と解析の要約
  - **テキスト**：文字コードを切り替えて表示（UTF-8、UTF-16LE/BE、ANSI、OEM、Latin-1）
  - **16進**：16 進ダンプ（先頭 64 KiB）
  - **解析**：構造の解析結果（下記）
  - **プレビュー**：画像（DIB/DIBV5、PNG、JPEG、GIF、BMP）
  - タブごとの文字サイズ、プレビューの表示倍率、テキストの折り返しの切り替え
- 解析対象：CF_TEXT / CF_UNICODETEXT、HTML Format（ヘッダとオフセットの検査）、CF_HDROP、FileName(W)、
  CF_DIB / CF_DIBV5、PNG / JPEG / GIF / BMP、CF_LOCALE、DropEffect、Rich Text Format（本文抽出）、URL、
  CF_BITMAP、CF_ENHMETAFILE、CF_METAFILEPICT、CF_PALETTE。その他はシグネチャから内容を推定
- 形式の生データ保存、クリップボード全体の JSON レポート保存（データの Base64 同梱も可）
- 自動化向けのコマンドラインモード
- 英語・日本語 UI（OS の表示言語に従う）。バージョン情報ダイアログ（**F1**）
- **コピー** ボタンを押したとき以外はクリップボードに書き込みません。ネットワーク通信もしません

## ダウンロード

配布用の実行ファイルは [Releases](https://github.com/akiratamcat/Clipboard-Inspector/releases) ページにあります。どの zip にも、自己完結型の実行ファイル 1 つ（.NET のインストールは不要）と、`LICENSE`、`THIRD-PARTY-NOTICES.md` が入っています。

| OS                       | ファイル                                                                          |
| ------------------------ | --------------------------------------------------------------------------------- |
| Windows（x64 / Arm64）   | `ClipboardInspector-<版>-win-x64.zip` / `ClipboardInspector-<版>-win-arm64.zip`   |
| macOS（Apple シリコン）**テスト版** | `ClipboardInspector-<版>-osx-arm64-preview.zip`                        |

macOS 版は**テスト版（preview）**です。Windows 版ほど確認が進んでおらず、不具合があるかもしれません。見つけたら [Issues](https://github.com/akiratamcat/Clipboard-Inspector/issues) で知らせてください。Intel Mac と Linux では、[ソースからビルド](#macos-でビルドする)してください。

### macOS で初めて起動するとき

macOS 版は Apple の Developer ID での署名と公証をしていないため、初回は Gatekeeper に止められます（「Apple は、…を検証できませんでした」など）。次のどちらかで、一度だけ許可してください。

- ターミナルで隔離属性を外してから起動する：

  ```bash
  cd ~/Downloads/ClipboardInspector-0.4.0-osx-arm64-preview
  xattr -d com.apple.quarantine ClipboardInspector
  ./ClipboardInspector
  ```

- ダブルクリックして警告を閉じたあと、**システム設定** > **プライバシーとセキュリティ** を開き、ClipboardInspector の **このまま開く** をクリックする。

`.app` 形式ではない単体の実行ファイルです。Finder から起動すると、ターミナルのウィンドウも開きます。

## コマンドライン

```text
ClipboardInspector --report clipboard.json [--include-data]
ClipboardInspector --report -          # JSON を標準出力へ
ClipboardInspector --version
ClipboardInspector --help
```

終了コード：`0` 成功、`1` 失敗（クリップボードがロックされている等）、`2` 引数誤り・非対応 OS。

## ビルド

必要なもの：[.NET SDK 10](https://dotnet.microsoft.com/download)

ビルド・テストの詳しい手順（オプション、テストの絞り込み、出力先、CI、リリース手順）は [開発ガイド](docs/development.ja.md) を参照してください。

```powershell
./scripts/build.ps1                                  # 復元・ビルド・テスト（Release）
./scripts/build.ps1 -Coverage                        # カバレッジ収集付き
./scripts/build.ps1 -Publish -Runtime win-x64        # 自己完結・単一 exe を artifacts/publish に出力
```

### macOS でビルドする

Apple シリコン用の実行ファイル（テスト版）は Releases ページにあります（[ダウンロード](#ダウンロード)）。自分でビルドする場合や Intel Mac では、次の手順で作ってください。

```bash
# 1. .NET SDK 10 を入れる（Homebrew の場合。管理者パスワードを聞かれます）
brew install --cask dotnet-sdk@10

# 2. ソースを取得する
git clone https://github.com/akiratamcat/Clipboard-Inspector.git
cd Clipboard-Inspector

# 3. 実行ファイルを作る（Apple シリコンは osx-arm64、Intel は osx-x64）
./scripts/build.sh --skip-tests --publish osx-arm64

# 4. 起動する
./artifacts/publish/osx-arm64/ClipboardInspector
```

- SDK を入れたら、ターミナルを開き直してください。開き直さないと `dotnet` コマンドが見つかりません。
- `uname -m` を実行すると、Apple シリコンでは `arm64`、Intel では `x86_64` と表示されます。
- `--skip-tests` を外すと、自動テストも実行します。テスト中はクリップボードの中身が書き換わり、終了後に元に戻ります。
- できあがるのは、.NET が入っていない Mac でも動く単一ファイル（約 100 MB）です。SDK のほかの入れ方や注意点は [開発ガイド](docs/development.ja.md#36-macos--linux-向けのビルド) を参照してください。

### Linux でビルドする

`./scripts/build.sh --publish linux-x64`。必要なライブラリと注意点は [開発ガイド](docs/development.ja.md#36-macos--linux-向けのビルド) を参照してください。

ソースから実行：`dotnet run --project src/ClipboardInspector.App`

### テスト

| プロジェクト                                | 内容                                                                            |
| ------------------------------------------- | ------------------------------------------------------------------------------- |
| `ClipboardInspector.Core.Tests`             | 解析器、テキスト・16 進整形、レポート、CLI、壊れたデータへの耐性の単体テスト    |
| `ClipboardInspector.Platform.Windows.Tests` | 実際の Windows クリップボードを使う結合テスト（テスト前に退避し、終了後に復元） |
| `ClipboardInspector.Platform.MacOS.Tests`   | 実際の macOS ペーストボードを使う結合テスト（テスト前に退避し、終了後に復元）   |
| `ClipboardInspector.App.Tests`              | ViewModel のテストとヘッドレス UI テスト（Avalonia.Headless）                   |

結合テストは、それぞれ対象の OS でだけ実行され、他の OS ではスキップされます。また、テストプロセスがクリップボードを開けない状況（画面ロック中、切断されたリモートデスクトップ、制限付きサンドボックス等）では Windows 結合テストが、ペーストボードを使えない状況では macOS 結合テストがスキップされます。
`CLIPBOARD_TESTS_REQUIRED=1`（または `build.ps1 -RequireClipboard`、`build.sh --require-clipboard`）を指定すると、スキップせず失敗にします。

## フォルダ構成

```text
docs/        要件書・設計書・レビュー記録・テスト報告・開发ガイド（英語版と日本語版）
src/         ClipboardInspector.Core / .Platform.Windows / .Platform.MacOS / .App
tests/       テストプロジェクト
scripts/     ビルドスクリプト
.github/     CI（Windows・Linux・macOS）
```

## ライセンス

[MIT](LICENSE)。第三者コンポーネントは [THIRD-PARTY-NOTICES.ja.md](THIRD-PARTY-NOTICES.ja.md) を参照してください。
