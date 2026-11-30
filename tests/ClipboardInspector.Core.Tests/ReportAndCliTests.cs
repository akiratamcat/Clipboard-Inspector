using System.Text.Json;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Cli;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Reporting;

namespace ClipboardInspector.Core.Tests;

internal sealed class FakeReader : IClipboardReader
{
    public ClipboardSnapshot? Snapshot { get; set; }

    public Exception? Error { get; set; }

    public string PlatformName => "Fake";

    public bool SupportsChangeDetection => true;

    public long? GetSequenceNumber() => Snapshot?.SequenceNumber;

    public Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default) =>
        Error is not null ? Task.FromException<ClipboardSnapshot>(Error) : Task.FromResult(Snapshot!);

    public static ClipboardSnapshot SampleSnapshot() => new(
        new DateTimeOffset(2026, 11, 30, 12, 34, 56, TimeSpan.FromHours(9)),
        "Fake",
        42,
        new ClipboardOwnerInfo(1234, "notepad", "Notepad"),
        [
            TestData.Entry(Win32ClipboardFormats.CF_UNICODETEXT, null, TestData.Utf16Z("hi")),
            TestData.Entry(0x0200, null, [], status: EntryStatus.Unreadable) with { Index = 1, Message = "Private", OriginalSize = -1 },
        ]);
}

public class ReportTests
{
    [Fact]
    public void Report_contains_snapshot_and_formats()
    {
        var doc = ReportBuilder.Build(FakeReader.SampleSnapshot(), AnalyzerRegistry.CreateDefault(), includeData: false);
        Assert.Equal(2, doc.SchemaVersion);
        Assert.Equal(2, doc.FormatCount);
        Assert.Equal(6, doc.TotalSize);
        Assert.Equal("notepad", doc.Owner!.ProcessName);
        Assert.Equal("0x000D", doc.Formats[0].IdHex);
        Assert.Equal("Text", doc.Formats[0].Analysis.Analyzer);
        Assert.Null(doc.Formats[0].DataBase64);
        Assert.Equal("Unreadable", doc.Formats[1].Status);
        Assert.Equal("Bytes", doc.Formats[0].Storage);
        Assert.Equal("Win32Private", doc.Formats[1].Kind);
    }

    [Fact]
    public void Json_uses_camel_case_and_round_trips()
    {
        var doc = ReportBuilder.Build(FakeReader.SampleSnapshot(), AnalyzerRegistry.CreateDefault(), includeData: true);
        var json = ReportBuilder.ToJson(doc);
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(42, root.GetProperty("sequenceNumber").GetInt64());
        var first = root.GetProperty("formats")[0];
        Assert.Equal(Convert.ToBase64String(TestData.Utf16Z("hi")), first.GetProperty("dataBase64").GetString());
        Assert.False(root.GetProperty("formats")[1].TryGetProperty("dataBase64", out _)); // unreadable has no data

        var back = ReportBuilder.FromJson(json)!;
        Assert.Equal(doc.Formats.Count, back.Formats.Count);
        Assert.Equal(doc.Formats[0].Analysis.Summary, back.Formats[0].Analysis.Summary);
    }

    [Fact]
    public async Task WriteAsync_writes_utf8_json()
    {
        var doc = ReportBuilder.Build(FakeReader.SampleSnapshot(), AnalyzerRegistry.CreateDefault(), false);
        using var ms = new MemoryStream();
        await ReportBuilder.WriteAsync(ms, doc);
        var text = System.Text.Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("\"tool\": \"Clipboard Inspector\"", text, StringComparison.Ordinal);
    }
}

public class CommandLineTests
{
    [Theory]
    [InlineData(new string[0], RunMode.Gui)]
    [InlineData(new[] { "--help" }, RunMode.Help)]
    [InlineData(new[] { "-h" }, RunMode.Help)]
    [InlineData(new[] { "--version" }, RunMode.Version)]
    [InlineData(new[] { "--report" }, RunMode.Error)]
    [InlineData(new[] { "--report", "--include-data" }, RunMode.Error)]
    [InlineData(new[] { "--include-data" }, RunMode.Error)]
    [InlineData(new[] { "--bogus" }, RunMode.Error)]
    public void Parse_modes(string[] args, RunMode expected) => Assert.Equal(expected, CommandLineParser.Parse(args).Mode);

    [Fact]
    public void Parse_report_options()
    {
        var o = CommandLineParser.Parse(["--include-data", "--report", "out.json"]);
        Assert.Equal(RunMode.Report, o.Mode);
        Assert.Equal("out.json", o.ReportPath);
        Assert.True(o.IncludeData);
        Assert.Equal("-", CommandLineParser.Parse(["--report", "-"]).ReportPath);
    }

    [Fact]
    public async Task Runner_writes_report_file()
    {
        var path = Path.Combine(Path.GetTempPath(), $"ci-test-{Guid.NewGuid():N}.json");
        try
        {
            var reader = new FakeReader { Snapshot = FakeReader.SampleSnapshot() };
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var code = await CliRunner.RunAsync(new CommandLineOptions(RunMode.Report, path), reader, AnalyzerRegistry.CreateDefault(), stdout, stderr);
            Assert.Equal(ExitCodes.Success, code);
            var doc = ReportBuilder.FromJson(await File.ReadAllTextAsync(path))!;
            Assert.Equal(2, doc.FormatCount);
            Assert.Contains("Report written", stdout.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Runner_writes_to_stdout_with_dash()
    {
        var reader = new FakeReader { Snapshot = FakeReader.SampleSnapshot() };
        using var stdout = new StringWriter();
        var code = await CliRunner.RunAsync(new CommandLineOptions(RunMode.Report, "-"), reader, AnalyzerRegistry.CreateDefault(), stdout, TextWriter.Null);
        Assert.Equal(0, code);
        Assert.NotNull(ReportBuilder.FromJson(stdout.ToString()));
    }

    [Fact]
    public async Task Runner_exit_codes()
    {
        var registry = AnalyzerRegistry.CreateDefault();
        Assert.Equal(ExitCodes.Usage, await CliRunner.RunAsync(new CommandLineOptions(RunMode.Report, "x.json"), null, registry, TextWriter.Null, TextWriter.Null));
        Assert.Equal(ExitCodes.Usage, await CliRunner.RunAsync(new CommandLineOptions(RunMode.Error, ErrorMessage: "bad"), null, registry, TextWriter.Null, TextWriter.Null));

        var failing = new FakeReader { Error = new ClipboardAccessException("locked", 5) };
        using var stderr = new StringWriter();
        Assert.Equal(ExitCodes.Failure, await CliRunner.RunAsync(new CommandLineOptions(RunMode.Report, "x.json"), failing, registry, TextWriter.Null, stderr));
        Assert.Contains("locked", stderr.ToString(), StringComparison.Ordinal);

        using var stdout = new StringWriter();
        Assert.Equal(ExitCodes.Success, await CliRunner.RunAsync(new CommandLineOptions(RunMode.Version), null, registry, stdout, TextWriter.Null));
        Assert.Contains("Clipboard Inspector", stdout.ToString(), StringComparison.Ordinal);
        Assert.Equal(ExitCodes.Success, await CliRunner.RunAsync(new CommandLineOptions(RunMode.Help), null, registry, TextWriter.Null, TextWriter.Null));
    }

    [Fact]
    public async Task Runner_reports_io_errors()
    {
        var reader = new FakeReader { Snapshot = FakeReader.SampleSnapshot() };
        var badPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing-dir", "r.json");
        var code = await CliRunner.RunAsync(new CommandLineOptions(RunMode.Report, badPath), reader, AnalyzerRegistry.CreateDefault(), TextWriter.Null, TextWriter.Null);
        Assert.Equal(ExitCodes.Failure, code);
    }
}
