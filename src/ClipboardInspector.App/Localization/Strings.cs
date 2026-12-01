using System.Globalization;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.App.Localization;

/// <summary>UI strings in English and Japanese, chosen from the UI culture at startup (NFR-07).</summary>
public static class Strings
{
    /// <summary>Gets a value indicating whether Japanese strings are used.</summary>
    public static bool IsJapanese { get; private set; } =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";

    /// <summary>Selects the language from <paramref name="culture"/>.</summary>
    public static void Initialize(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        IsJapanese = culture.TwoLetterISOLanguageName == "ja";
    }

#pragma warning disable CS1591 // Self-describing string properties.
    public static string AppTitle => "Clipboard Inspector";
    public static string Refresh => T("Refresh", "更新");
    public static string RefreshTip => T("Read the clipboard again (F5)", "クリップボードを再読み込み（F5）");
    public static string AutoRefresh => T("Auto refresh", "自動更新");
    public static string AutoRefreshTip => T("Refresh automatically when the clipboard changes", "クリップボードが変わったら自動で再読み込み");
    public static string SaveData => T("Save data...", "データ保存...");
    public static string SaveDataTip => T("Save the raw data of the selected format to a file", "選択した形式の生データをファイルに保存");
    public static string SaveReport => T("Save report...", "レポート保存...");
    public static string SaveReportTip => T("Save all formats and analysis results as JSON", "全形式と解析結果を JSON で保存");
    public static string IncludeData => T("Include data", "データを含める");
    public static string IncludeDataTip => T("Embed the data of each format in the report (Base64)", "各形式のデータを Base64 でレポートに含める");
    public static string Copy => T("Copy", "コピー");
    public static string Wrap => T("Wrap", "折り返す");
    public static string WrapTip => T("Wrap long lines at the right edge", "長い行を右端で折り返す");
    public static string FontSize => T("Font size:", "文字サイズ:");
    public static string Zoom => T("Zoom:", "表示倍率:");
    public static string About => T("About", "バージョン情報");
    public static string AboutTip => T("Show version and license information (F1)", "バージョンとライセンスの情報を表示（F1）");
    public static string AboutTitle => T("About Clipboard Inspector", "Clipboard Inspector のバージョン情報");
    public static string Close => T("Close", "閉じる");
    public static string LabelVersion => T("Version", "バージョン");
    public static string LabelPlatformName => T("Platform", "プラットフォーム");
    public static string LabelLicense => T("License", "ライセンス");
    public static string LabelWebsite => T("Website", "Web サイト");

    public static string ColumnIndex => "#";
    public static string ColumnId => "ID";
    public static string ColumnName => T("Name", "名前");
    public static string ColumnKind => T("Kind", "種別");
    public static string ColumnStorage => T("Storage", "格納");
    public static string ColumnSize => T("Size", "サイズ");
    public static string ColumnStatus => T("Status", "状態");
    public static string ColumnSummary => T("Content", "内容");
    public static string ColumnProperty => T("Property", "項目");
    public static string ColumnValue => T("Value", "値");

    public static string TabOverview => T("Overview", "概要");
    public static string TabText => T("Text", "テキスト");
    public static string TabHex => T("Hex", "16進");
    public static string TabAnalysis => T("Analysis", "解析");
    public static string TabPreview => T("Preview", "プレビュー");
    public static string Encoding => T("Encoding:", "文字コード:");
    public static string NoPreview => T("No preview available for this format.", "この形式のプレビューはありません。");
    public static string NoSelection => T("Select a format.", "形式を選択してください。");
    public static string Warnings => T("Warnings", "警告");
    public static string AnalyzedText => T("Text content", "テキスト内容");

    public static string LabelCaptured => T("Captured", "取得");
    public static string LabelSequence => T("Sequence", "シーケンス番号");
    public static string LabelOwner => T("Owner", "所有者");
    public static string LabelFormats => T("Formats", "形式");
    public static string LabelTotal => T("Total", "合計");
    public static string LabelPlatform => T("Platform", "OS");
    public static string Unknown => T("(unknown)", "（不明）");
    public static string NotCaptured => T("Not captured yet.", "未取得です。");

    public static string PropId => "ID";
    public static string PropName => T("Name", "名前");
    public static string PropKind => T("Kind", "種別");
    public static string PropStorage => T("Storage", "格納方式");
    public static string PropOriginalSize => T("Size on clipboard", "クリップボード上のサイズ");
    public static string PropReadSize => T("Bytes read", "読み取りサイズ");
    public static string PropStatus => T("Status", "状態");
    public static string PropMessage => T("Message", "メッセージ");
    public static string PropAnalyzer => T("Analyzer", "解析器");
    public static string PropSummary => T("Summary", "要約");
    public static string PropError => T("Analysis error", "解析エラー");

    public static string StatusReady => T("Ready.", "準備完了。");
    public static string StatusReading => T("Reading the clipboard...", "クリップボードを読み取り中...");
    public static string StatusCaptured => T("Read {0} formats at {1:HH:mm:ss}.", "{1:HH:mm:ss} に {0} 個の形式を読み取りました。");
    public static string StatusSaved => T("Saved: {0}", "保存しました: {0}");
    public static string StatusCopied => T("Copied to the clipboard.", "クリップボードにコピーしました。");
    public static string StatusError => T("Error: {0}", "エラー: {0}");
    public static string StatusAutoRefreshUnavailable => T(
        "Auto refresh is not available on this platform yet.",
        "この OS では自動更新はまだ使えません。");

    public static string SaveDataTitle => T("Save format data", "形式データの保存");
    public static string SaveReportTitle => T("Save report", "レポートの保存");
    public static string BinaryFileType => T("Binary file", "バイナリファイル");
    public static string JsonFileType => T("JSON file", "JSON ファイル");
#pragma warning restore CS1591

    /// <summary>Returns the display name of a format kind.</summary>
    public static string KindName(FormatKind kind) => kind switch
    {
        FormatKind.Standard => T("Standard", "標準"),
        FormatKind.Registered => T("Registered", "登録"),
        FormatKind.Win32Private => T("Private", "プライベート"),
        FormatKind.GdiObject => T("GDI object", "GDI オブジェクト"),
        FormatKind.Other => T("Other", "その他"),
        _ => T("Unclassified", "未分類"),
    };

    /// <summary>Returns the display name of a storage kind.</summary>
    public static string StorageName(StorageKind storage) => storage switch
    {
        StorageKind.Bytes => T("Bytes", "バイト列"),
        StorageKind.GdiBitmap => T("GDI bitmap", "GDI ビットマップ"),
        StorageKind.GdiEnhancedMetafile => T("GDI EMF", "GDI EMF"),
        StorageKind.GdiPalette => T("GDI palette", "GDI パレット"),
        _ => T("None", "なし"),
    };

    /// <summary>Returns the display name of an entry status.</summary>
    public static string StatusName(EntryStatus status) => status switch
    {
        EntryStatus.Ok => T("OK", "正常"),
        EntryStatus.Truncated => T("Truncated", "切り詰め"),
        EntryStatus.Unreadable => T("Unreadable", "読み取り不可"),
        _ => T("Error", "エラー"),
    };

    /// <summary>Formats a localized string.</summary>
    public static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    private static string T(string english, string japanese) => IsJapanese ? japanese : english;
}
