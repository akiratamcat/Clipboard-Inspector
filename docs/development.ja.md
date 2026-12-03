# 開発ガイド

Clipboard Inspector をビルドし、自動テストを実行するための手順です。
利用者向けの概要は [README.ja.md](../README.ja.md)、設計の詳細は [design.ja.md](design/design.ja.md) を参照してください。

[English](development.md)

## 1. 必要なもの

| 必要なもの                                           | 備考                                                                                            |
| ---------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| [.NET SDK 10](https://dotnet.microsoft.com/download) | `dotnet --version` で 10.0.x と表示されること                                                   |
| PowerShell                                           | Windows では `scripts/build.ps1` を使う（Windows PowerShell 5.1 / PowerShell 7 のどちらでも可） |
| bash                                                 | Linux / macOS では `scripts/build.sh` を使う                                                    |
| Git                                                  |                                                                                                 |

IDE は任意です（Visual Studio、VS Code + C# Dev Kit、JetBrains Rider など）。
ソリューションファイルは `ClipboardInspector.slnx` です。

## 2. フォルダ構成

```text
src/
  ClipboardInspector.Core/              OS に依存しない部分（データモデル、解析器、レポート、CLI）
  ClipboardInspector.Platform.Windows/  Windows のクリップボード読み取り（Win32 API）
  ClipboardInspector.Platform.MacOS/    macOS のペーストボード読み取り（AppKit NSPasteboard）
  ClipboardInspector.App/               GUI（Avalonia）とエントリポイント
tests/
  ClipboardInspector.Core.Tests/              単体テスト
  ClipboardInspector.Platform.Windows.Tests/  Windows の結合テスト（実際のクリップボードを使う）
  ClipboardInspector.Platform.MacOS.Tests/    macOS の結合テスト（実際のペーストボードを使う）
  ClipboardInspector.App.Tests/               ViewModel とヘッドレス UI のテスト
scripts/        ビルドスクリプト
artifacts/      ビルドスクリプトの出力先（Git の管理対象外）
docs/           要件書・設計書・レビュー記録・テスト報告・本書
```

パッケージのバージョンは `Directory.Packages.props` で一括管理しています。
共通設定は `Directory.Build.props` にあり、警告はすべてエラー扱い（`TreatWarningsAsErrors`）です。

ドキュメントはすべて英語版（`*.md`）と日本語版（`*.ja.md`）の両方があります。片方を変えたら、もう片方も更新してください。

## 3. ビルド

### 3.1 スクリプトでビルドする（推奨）

リポジトリのルートで実行します。パッケージの復元、ビルド、自動テストまでを順に行います。

```powershell
# Windows
./scripts/build.ps1
```

```bash
# Linux / macOS
./scripts/build.sh
```

`build.ps1` のオプション：

| オプション                      | 内容                                                                                                              | 既定値           |
| ------------------------------- | ----------------------------------------------------------------------------------------------------------------- | ---------------- |
| `-Configuration Debug\|Release` | ビルド構成                                                                                                        | `Release`        |
| `-SkipTests`                    | 自動テストを実行しない                                                                                            | （実行する）     |
| `-Coverage`                     | コードカバレッジを集める                                                                                          | （集めない）     |
| `-RequireClipboard`             | クリップボードを開けないとき、Windows 結合テストをスキップせず失敗にする（[4.4](#44-windows-結合テストの注意点)） | （スキップする） |
| `-Publish`                      | 配布用の実行ファイルを作る（[3.3](#33-配布用の実行ファイルを作る)）                                               | （作らない）     |
| `-Runtime <RID>[,<RID>...]`     | `-Publish` の対象。複数指定可（例：`-Runtime win-x64,win-arm64`）                                                 | `win-x64`        |

`build.sh` のオプション：

| オプション                       | 内容                                                       | 既定値       |
| -------------------------------- | ---------------------------------------------------------- | ------------ |
| `--configuration Debug\|Release` | ビルド構成。環境変数 `CONFIGURATION` でも指定可            | `Release`    |
| `--skip-tests`                   | 自動テストを実行しない                                     | （実行する） |
| `--coverage`                     | コードカバレッジを集める                                   | （集めない） |
| `--publish <RID>`                | 配布用の実行ファイルを作る（例：`linux-x64`、`osx-arm64`） | （作らない） |
| `--require-clipboard`            | ペーストボードを使えないとき、macOS 結合テストをスキップせず失敗にする（[4.5](#45-macos-結合テストの注意点)） | （スキップする） |

オプションにかかわらず、Windows 結合テストは Linux / macOS では、macOS 結合テストは Linux では常にスキップされます。
`Permission denied` と表示される場合は、`bash scripts/build.sh` のように bash から実行してください。

### 3.2 dotnet コマンドで直接ビルドする

```bash
dotnet build ClipboardInspector.slnx                 # Debug 構成
dotnet build ClipboardInspector.slnx -c Release      # Release 構成
```

### 3.3 配布用の実行ファイルを作る

.NET のインストールが不要な、単一ファイルの実行ファイルを作ります。

```powershell
./scripts/build.ps1 -Publish -Runtime win-x64              # Windows x64
./scripts/build.ps1 -Publish -Runtime win-x64,win-arm64    # x64 と Arm64
./scripts/build.ps1 -SkipTests -Publish -Runtime win-x64   # テストを省いて作る
```

出力先は `artifacts/publish/<RID>/` です（Windows では `ClipboardInspector.exe`）。

### 3.4 ソースから実行する

```bash
dotnet run --project src/ClipboardInspector.App
dotnet run --project src/ClipboardInspector.App -- --report -    # CLI モード（JSON を標準出力へ）
```

`--` より後ろはアプリへの引数です。CLI の使い方は README の「コマンドライン」を参照してください。

### 3.5 アプリのアイコン

アイコンはスクリプト `scripts/icon/generate-icon.cs` で描いて生成しています（描画には SkiaSharp を使用）。
デザインを変えるときはスクリプトを編集し、次を実行してから生成されたファイルをコミットしてください。

```bash
dotnet run scripts/icon/generate-icon.cs
```

| 生成されるファイル                              | 用途                                                                                                                         |
| ----------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| `src/ClipboardInspector.App/Assets/app.ico`     | Windows の実行ファイルに埋め込むアイコン（`ApplicationIcon`）と、ウィンドウのアイコン（全 OS）。16〜256 ピクセルの 10 サイズ |
| `src/ClipboardInspector.App/Assets/app-512.png` | README 用。将来の macOS（.icns）・Linux（.desktop）のパッケージ作成にも使う                                                  |

24 ピクセル以下では、細部を省いた簡略版を描きます。

### 3.6 macOS / Linux 向けのビルド

macOS 版は、AppKit（NSPasteboard）でペーストボードを直接読みます（設計書 4.4）。シーケンス番号（changeCount）、自動更新、コマンドラインでのレポート出力（`--report`）も使えます。使えないのは、macOS が提供しない所有者プロセスの表示だけです。
Linux 版は、いまもフェーズ 1 の**基本版**です（設計書 13 章）。GUI で形式名の一覧、テキスト・バイト列の表示、解析、レポート保存ができます。所有者やシーケンス番号の表示、自動更新、コマンドラインでのレポート出力はまだできません。
Apple シリコンの macOS 版は、**テスト版（preview）**としてリリースに添付しています（`-osx-arm64-preview.zip`）。Intel Mac 版と Linux 版の配布ファイルは用意していないので、次の手順で自分でビルドしてください。

#### 必要なもの

| 項目 | Linux | macOS |
| --- | --- | --- |
| ビルドに必要 | .NET SDK 10、bash | .NET SDK 10、bash（zsh でも可） |
| 実行に必要 | X11 のデスクトップ環境。Avalonia 11 は X11 を使うため、Wayland のセッションでは XWayland が必要（多くのデスクトップでは既定で有効） | .NET 10 が対応する macOS（[対応 OS の一覧](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)） |
| 実行に必要なライブラリ | ICU（`libicu`）、`libX11`、`libICE`、`libSM`、`fontconfig`（下記） | なし |

Linux のライブラリは、パッケージマネージャーで入れます。例：

```bash
# Debian / Ubuntu（libicu のパッケージ名にはバージョンが付く。例：libicu74）
sudo apt install libicu-dev libx11-6 libice6 libsm6 libfontconfig1

# Fedora
sudo dnf install libicu libX11 libICE libSM fontconfig
```

デスクトップ向けのディストリビューションには普通は入っています。コンテナや WSL などの最小構成の環境では ICU がないことがあり、その場合は起動直後に「Couldn't find a valid ICU package」と表示して止まります。.NET ランタイムが必要とするその他のライブラリは、[Linux での .NET の依存関係](https://learn.microsoft.com/dotnet/core/install/linux)を参照してください。

#### macOS に .NET SDK 10 を入れる

次のどちらかで入れます。どちらも管理者パスワードが必要です。

- Homebrew：`brew install --cask dotnet-sdk@10`
- インストーラー：[dotnet.microsoft.com/download](https://dotnet.microsoft.com/download/dotnet/10.0) から、自分の Mac に合った .NET 10 SDK の `.pkg`（Apple シリコンは Arm64、Intel は x64）をダウンロードして実行する

入れたら、ターミナルを開き直して `dotnet --list-sdks` を実行し、`10.0.x` の行があることを確認してください。

- **`@10` の付かない `dotnet-sdk` だけを入れないでください。** この cask は最新の SDK（執筆時点では 11）で、最新のランタイムしか含みません。SDK 11 でもビルドはできますが、テストと `dotnet run` には .NET 10 のランタイムが必要なので失敗します。自己完結型の実行ファイルの作成は、どちらでもできます。
- `dotnet-sdk@10` は依存パッケージとして `dotnet-sdk`（SDK 11）も入れるので、両方が入ります。リポジトリに `global.json` がないので、ビルドには最新の SDK（11）が使われます。SDK 11 で警告なくビルドできることは確認済みです。

#### ソースからビルドして実行する

```bash
./scripts/build.sh                                  # 復元・ビルド・テスト
dotnet run --project src/ClipboardInspector.App     # GUI を起動
```

macOS / Linux では Windows 結合テストが、Linux では macOS 結合テストがスキップされます。それ以外のテストはすべて実行されます。macOS では、macOS 結合テストの実行中にクリップボードの中身が書き換わります（[4.5](#45-macos-結合テストの注意点)）。

#### 実行ファイルを作る

対象の OS 上でビルドしてください（macOS では必須。下記）。

```bash
./scripts/build.sh --skip-tests --publish linux-x64     # Linux x64
./scripts/build.sh --skip-tests --publish linux-arm64   # Linux Arm64
./scripts/build.sh --skip-tests --publish osx-arm64     # macOS（Apple シリコン）
./scripts/build.sh --skip-tests --publish osx-x64       # macOS（Intel）
```

出力は自己完結型の単一ファイル `artifacts/publish/<RID>/ClipboardInspector`（約 90〜110 MB）です。ターミナルから起動します。

```bash
chmod +x artifacts/publish/linux-x64/ClipboardInspector   # 実行権限がない場合
./artifacts/publish/linux-x64/ClipboardInspector
```

#### macOS での注意点

- **Mac 上でビルドしてください。** Apple シリコンの Mac では、署名のない実行ファイルは起動できません。.NET SDK が簡易署名（ad-hoc 署名）を付けるのは macOS 上で発行したときだけなので、Windows や Linux で作ったものはそのままでは起動できません。そうしたファイルは、Mac 上で `codesign --force --sign - ClipboardInspector` と簡易署名すれば起動できます。
- インターネットからダウンロードしたファイルは、Gatekeeper に止められることがあります。その場合は `xattr -d com.apple.quarantine ClipboardInspector` で隔離属性を外してください。
- 出力は `.app` 形式ではない単体の実行ファイルで、Dock にアイコンは出ません。`.app` 化、Developer ID での署名、公証はフェーズ 2 で検討します。

#### Windows でビルドする場合（参考）

Windows でも `./scripts/build.ps1 -SkipTests -Publish -Runtime linux-x64,osx-arm64` で Linux 版・macOS 版の実行ファイルを作れます。Linux 版は動作します（WSL で確認）が、macOS 版は上記のとおり署名しないと起動できません。

## 4. 自動テスト

### 4.1 テストプロジェクト

| プロジェクト                                | 種類     | 内容                                                                 | 動く OS                              |
| ------------------------------------------- | -------- | -------------------------------------------------------------------- | ------------------------------------ |
| `ClipboardInspector.Core.Tests`             | 単体     | 解析器、文字コード、16 進表示、レポート、CLI、壊れたデータへの耐性   | すべて                               |
| `ClipboardInspector.Platform.Windows.Tests` | 結合     | 実際の Windows クリップボードに書き込んで読み取る                    | Windows のみ（他の OS ではスキップ） |
| `ClipboardInspector.Platform.MacOS.Tests`   | 結合・単体 | 実際の macOS ペーストボードに書き込んで読み取る。型の分類の単体テスト | macOS のみ（単体テストはすべて）     |
| `ClipboardInspector.App.Tests`              | 単体・UI | ViewModel、画面のヘッドレス描画（Avalonia.Headless）、英日の表示切替 | すべて                               |

### 4.2 スクリプトで実行する（推奨）

```powershell
./scripts/build.ps1                     # ビルドしてから全テストを実行
./scripts/build.ps1 -Coverage           # カバレッジも集める
./scripts/build.ps1 -RequireClipboard   # Windows 結合テストのスキップを許さない
```

```bash
./scripts/build.sh                      # Linux / macOS：ビルドしてから全テストを実行
./scripts/build.sh --coverage           # カバレッジも集める
./scripts/build.sh --require-clipboard  # macOS：macOS 結合テストのスキップを許さない
```

結合テストまで確実に確かめたいときは `-RequireClipboard`（`build.sh` では `--require-clipboard`）を付けてください。
付けないと、クリップボードを使えない環境では結合テストが「スキップ」になり、全体は成功と表示されます。

### 4.3 dotnet test で直接実行する

```bash
# すべて
dotnet test ClipboardInspector.slnx

# プロジェクトを指定
dotnet test tests/ClipboardInspector.Core.Tests

# テストクラスやテスト名で絞り込む（部分一致）
dotnet test tests/ClipboardInspector.Core.Tests --filter "FullyQualifiedName~AnalyzerTests"
dotnet test tests/ClipboardInspector.Core.Tests --filter "FullyQualifiedName~Html"

# 詳しいログ（スキップ理由も表示される）
dotnet test ClipboardInspector.slnx --logger "console;verbosity=normal"
```

`-RequireClipboard` と同じ効果は、環境変数で指定できます。

```powershell
# PowerShell
$env:CLIPBOARD_TESTS_REQUIRED = '1'
dotnet test tests/ClipboardInspector.Platform.Windows.Tests
```

```bash
# bash
CLIPBOARD_TESTS_REQUIRED=1 dotnet test tests/ClipboardInspector.Platform.Windows.Tests
```

### 4.4 Windows 結合テストの注意点

- **テスト中はクリップボードの中身が書き換わります。** テスト前の中身は退避して、終了後に戻します。ただし戻せるのはテキストなどのバイト列の形式だけで、ビットマップなどの GDI 形式は戻りません。大事な画像などがクリップボードにあるときは、先に貼り付けて保存しておいてください。
- テスト中にクリップボードを使う操作（コピーなど）をすると、テストが失敗することがあります。
- 次のような状況ではクリップボードを開けないため、結合テストはスキップされます。
  - 画面がロックされている（Win+L）
  - リモートデスクトップが切断されている
  - サービスや制限付きのサンドボックスから実行している
- スキップの理由（Win32 のエラー番号）は、詳しいログ（[4.3](#43-dotnet-test-で直接実行する)）で確認できます。

### 4.5 macOS 結合テストの注意点

- **テスト中はクリップボードの中身が書き換わります。** テスト前にペーストボードの全アイテム・全型を退避し、終了後に戻します。ペーストボードのデータはすべてバイト列なので、Windows と違って全部戻せます。ただし、書き込んだアプリが「あとで渡す」と約束しただけで実際には渡せなかったデータは戻りません。
- テスト中にコピーすると、テストが失敗することがあります。また、コピーした内容は、復元した元の中身で上書きされます。
- AppKit やペーストボードを使えない環境（ウィンドウサーバーに接続できないプロセスなど）では、結合テストはスキップされます。スキップの理由は、詳しいログ（[4.3](#43-dotnet-test-で直接実行する)）で確認できます。

### 4.6 テスト結果とカバレッジの出力先

| 出力                                     | 場所                                                                                                                            |
| ---------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| テスト結果（TRX 形式）                   | `artifacts/TestResults/*.trx`（スクリプトで実行した場合）                                                                       |
| カバレッジ（Cobertura 形式）             | `artifacts/TestResults/<GUID>/coverage.cobertura.xml`（`-Coverage` / `--coverage` を付けた場合。テストプロジェクトごとに 1 つ） |
| ヘッドレス UI テストのスクリーンショット | `tests/ClipboardInspector.App.Tests/bin/<構成>/net10.0/screenshots/*.png`                                                       |

カバレッジを HTML で見たい場合は、ReportGenerator などのツールを使ってください（本リポジトリには含めていません）。

```bash
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"artifacts/TestResults/*/coverage.cobertura.xml" -targetdir:artifacts/coverage-report
```

## 5. CI（GitHub Actions）

`.github/workflows/ci.yml` で、`main` への push とプルリクエストのたびに次を実行します。手動でも実行できます（Actions 画面の「Run workflow」）。

ドキュメント（`*.md`、`docs/` 配下、`LICENSE`）だけの変更では CI は動きません。それ以外のファイルも変更していれば動きます。

| ジョブ            | 内容                                                                                                                             |
| ----------------- | -------------------------------------------------------------------------------------------------------------------------------- |
| `build-test`      | Windows / Linux / macOS の 3 つで、ビルドと全テストを実行（カバレッジ付き）。テスト結果は `test-results-<OS>` として保存         |
| `publish-windows` | `build-test` がすべて成功したら、Windows 版（`win-x64`、`win-arm64`）の実行ファイルを作り、`ClipboardInspector-<RID>` として保存 |
| `publish-macos`   | `build-test` がすべて成功したら、macOS 版（`osx-arm64`、簡易署名付き）の実行ファイルを作り、リリース用の zip `ClipboardInspector-<版>-osx-arm64-preview.zip`（`LICENSE` と `THIRD-PARTY-NOTICES.md` 入り）を `ClipboardInspector-osx-arm64` として保存 |

保存したファイルは、各実行のページ下部の「Artifacts」からダウンロードできます。

CI の Windows・macOS 環境でもクリップボードを使えない場合があります。そのときは結合テストがスキップされるので、結合テストの結果は手元で確認してください。

## 6. リリース手順

1. `Directory.Build.props` の `<Version>` を上げてコミットし、push する。
2. CI が全ジョブ成功したことを確認する。
3. その実行の Artifacts から `ClipboardInspector-win-x64`、`ClipboardInspector-win-arm64`、`ClipboardInspector-osx-arm64` をダウンロードする。
4. Windows 版：それぞれに `LICENSE` と `THIRD-PARTY-NOTICES.md` を加えて、`ClipboardInspector-<版>-<RID>.zip` にまとめる。macOS 版：Artifact の中に完成した `ClipboardInspector-<版>-osx-arm64-preview.zip` が入っているので、そのまま取り出す（Windows で zip し直すと実行権限が消えるため、作り直さない）。
5. GitHub でタグ `v<版>` を付けたリリースを作り、zip を添付する。リリースノートには、macOS 版がテスト版（preview）であることと、Gatekeeper に止められたときの初回起動の手順（README「macOS で初めて起動するとき」）を書く。

```bash
gh release create v0.4.0 --target <コミット> --title "Clipboard Inspector 0.4.0" --notes-file notes.md \
    ClipboardInspector-0.4.0-win-x64.zip ClipboardInspector-0.4.0-win-arm64.zip \
    ClipboardInspector-0.4.0-osx-arm64-preview.zip
```

JSON レポートの形式を変えたときは、`ReportBuilder.SchemaVersion` を上げ、設計書 8 章の版の表に追記してください。

## 7. コーディングの決まり

- 書式は `.editorconfig` に従います。
- 警告はエラー扱いです。警告を抑止するときは、範囲を最小にして理由をコメントに書いてください。
- OS 固有の名前の付け方は、設計書 13.4「命名方針」に従います。
- ドキュメントを変えたら、英語版と日本語版の両方を更新してください。
- 変更したら、`./scripts/build.ps1 -RequireClipboard`（Windows）または `./scripts/build.sh --require-clipboard`（macOS）で全テストが通ることを確認してください。
