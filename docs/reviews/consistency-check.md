# 要件書・設計書 整合性確認

| 項目 | 内容 |
| --- | --- |
| 対象 | REQ-001 版 1.0 / DES-001 版 1.0 |
| 確認日 | 2026-11-30 |
| 結論 | 不整合 3 件を検出し、要件書を 1.1、設計書を 1.1 に修正して解消した。 |

## 1. 要件 → 設計 対応表

| 要件 | 設計 | テスト | 判定 |
| --- | --- | --- | --- |
| C-01 C# / Avalonia | 1 章 | ― | OK |
| C-02 多 OS・フェーズ | 2 章、4.2、4.3 | CI（Windows / Linux ビルド） | OK |
| C-03 MIT | 1 章（依存ライセンス） | ― | OK |
| C-04 自動化 | 10、11 章 | ― | OK |
| FR-01 形式一覧 | 3 章、4.2、7 章 | Win 結合、UI | OK |
| FR-02 スナップショット情報 | 3 章、4.2 手順 4・6、7 章 | Win 結合、VM | OK |
| FR-03 手動更新 | 7.1 `RefreshCommand`、F5 | VM | OK |
| FR-04 自動更新・選択維持 | 7.1 `CheckForChangesAsync`、`ChangeMonitor`、選択維持 | VM | **不整合 I-01** → 解消 |
| FR-05 ロック時再試行 | 4.1 `CaptureOptions`、4.2 手順 1、7.1 失敗時 | Win 結合、VM | OK |
| FR-06 読み取り不可形式 | 4.2 表 | Win 結合 | OK |
| FR-07 読み取り上限 | 3 章、4.1 | Win 結合 | OK |
| FR-10 16 進表示 | 6 章 `HexDumpFormatter` | 単体 | OK |
| FR-11 テキスト表示 | 6 章 `TextDecoder` | 単体 | OK |
| FR-12 画像プレビュー | 5 章 DibAnalyzer / ImageAnalyzer、7.1 コンバーター | 単体、UI | OK |
| FR-13 / 5.3 解析 | 5 章 解析器表 | 単体 | OK（設計で METAFILEPICT・PALETTE を追加。要件の上位互換） |
| FR-14 シグネチャ推定 | 5 章 SignatureSniffer | 単体 | OK |
| FR-20 データ保存 | 7.1 `SaveFormatDataCommand` | VM | OK |
| FR-21 レポート保存 | 8 章、7.1 `SaveReportCommand` | 単体、VM | OK |
| FR-22 コピー | 7.1 `CopyHexCommand` / `CopyTextCommand` | VM | OK |
| FR-23 CLI | 9 章 | 単体 | **不整合 I-02** → 解消 |
| NFR-01 1 秒以内 | 4.2（バックグラウンド読み取り） | ― | **不整合 I-03** → 解消 |
| NFR-02 UI 非ブロック | 4.2 `Task.Run` | ― | OK |
| NFR-03 検知 1 秒以内 | 7.1 `ChangeMonitor` 300 ms | ― | OK |
| NFR-04 壊れたデータ | 5 章 Registry 例外捕捉、`ByteReader` | 頑健性テスト | OK |
| NFR-05 書き込み制限 | 7.1（書き込みは Copy コマンドのみ） | ― | OK |
| NFR-06 通信なし・自動保存なし | 全体（通信処理なし。保存は利用者操作のみ） | ― | OK |
| NFR-07 英日 UI | 7.2 | App 単体 | OK |
| NFR-08 環境 | 1 章、11 章 publish | ― | OK |
| NFR-09 分離 | 2 章 | ― | OK |
| NFR-10 テスト | 10 章 | ― | OK |
| NFR-11 自動化 | 11 章 | ― | OK |
| NFR-12 OSS 文書 | （設計に記載なし） | ― | OK（README・LICENSE・THIRD-PARTY-NOTICES を成果物として作成。設計 11 章に追記） |

## 2. 検出した不整合と対応

| No | 内容 | 対応 |
| --- | --- | --- |
| I-01 | 要件 FR-04 は「必須」だが、設計 4.3 では非 Windows の Avalonia 読み取りは変更検知に非対応。要件 3.1 のフェーズ 1 範囲と FR-04 の記述が一致していない。 | 要件 3.1 に「FR-02 のシーケンス番号・所有者、FR-04、FR-06、FR-07、FR-23 は Windows のみ。他 OS はフェーズ 2」と明記（要件 1.1）。 |
| I-02 | 要件 FR-23 は OS を限定していないが、設計 9 章は非 Windows で終了コード 2。 | I-01 と同じ修正で解消。 |
| I-03 | NFR-01（1 秒以内）を確認するテストが設計 10 章にない。 | 設計 10 章の Win 結合テストに「10 MiB の登録形式を置き、取得が 1 秒以内」を追加（設計 1.1）。 |

## 3. 用語・数値の一致確認

| 項目 | 要件 | 設計 | 判定 |
| --- | --- | --- | --- |
| 読み取り上限 | 256 MiB | `MaxBytesPerFormat = 256 MiB` | 一致 |
| 16 進表示上限 | 64 KiB | `HexDumpFormatter maxBytes = 64 KiB` | 一致 |
| テキスト表示上限 | 1 MiB | `TextDecoder maxBytes = 1 MiB` | 一致 |
| 文字コード | UTF-8 / UTF-16LE / UTF-16BE / ANSI / OEM / Latin-1 | `TextEncodingKind` 6 種 | 一致 |
| 自動更新の既定 | ON | `IsAutoRefresh` 既定 true（7.1 に追記） | 一致 |
| CLI 引数 | `--report <path>` | 9 章 | 一致 |
| プライベート形式範囲 | 0x0200〜0x02FF | 同左 | 一致 |
| GDI オブジェクト範囲 | 0x0300〜0x03FF | 同左 | 一致 |
