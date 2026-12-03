using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Cli;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.MacOS.Tests;

/// <summary>Integration tests that write to the real macOS pasteboard and read it back.</summary>
[Collection(PasteboardCollection.Name)]
[SupportedOSPlatform("macos")]
public class AppKitClipboardReaderTests
{
    private const string CustomType = "com.github.akiratamcat.clipboardinspector.test";

    private readonly AppKitClipboardReader _reader = new();

    private static ClipboardFormatEntry Find(ClipboardSnapshot s, string type) => s.Formats.Single(f => f.Name == type);

    [MacFact]
    public async Task Reads_utf8_text()
    {
        var text = Encoding.UTF8.GetBytes("テスト text");
        PasteboardWriter.Set((PasteboardWriter.Utf8Text, text));
        var snapshot = await _reader.CaptureAsync(CaptureOptions.Default);

        Assert.Equal("macOS", snapshot.Platform);
        Assert.Null(snapshot.Owner);
        var entry = Find(snapshot, PasteboardWriter.Utf8Text);
        Assert.Equal(EntryStatus.Ok, entry.Status);
        Assert.Null(entry.Win32FormatId);
        Assert.Equal(FormatKind.Standard, entry.Kind);
        Assert.Equal(StorageKind.Bytes, entry.Storage);
        Assert.Equal(text.Length, entry.OriginalSize);
        Assert.Equal(text, entry.Data);
        Assert.Null(entry.Message); // a single item has no item note

        var analysis = AnalyzerRegistry.CreateDefault().Analyze(entry);
        Assert.Equal("テスト text", analysis.Text);
    }

    [MacFact]
    public void Reads_application_defined_type_exactly()
    {
        var data = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        PasteboardWriter.Set((CustomType, data));

        var entry = Find(_reader.Capture(CaptureOptions.Default), CustomType);
        Assert.Equal(FormatKind.Registered, entry.Kind);
        Assert.Equal(EntryStatus.Ok, entry.Status);
        Assert.Equal(256, entry.OriginalSize);
        Assert.Equal(data, entry.Data);
    }

    [MacFact]
    public void Lists_every_type_of_an_item_with_consecutive_indexes()
    {
        PasteboardWriter.Set((PasteboardWriter.Utf8Text, "a"u8.ToArray()), (CustomType, [1, 2, 3]));

        var snapshot = _reader.Capture(CaptureOptions.Default);
        Assert.Contains(snapshot.Formats, f => f.Name == PasteboardWriter.Utf8Text);
        Assert.Contains(snapshot.Formats, f => f.Name == CustomType);
        Assert.Equal(Enumerable.Range(0, snapshot.Formats.Count), snapshot.Formats.Select(f => f.Index));
    }

    [MacFact]
    public void Lists_multiple_items_in_order_with_item_notes()
    {
        PasteboardWriter.SetItems(
            [(PasteboardWriter.Utf8Text, "first"u8.ToArray())],
            [(PasteboardWriter.Utf8Text, "second"u8.ToArray())]);

        var texts = _reader.Capture(CaptureOptions.Default).Formats.Where(f => f.Name == PasteboardWriter.Utf8Text).ToList();
        Assert.Equal(2, texts.Count);
        Assert.Equal("first"u8.ToArray(), texts[0].Data);
        Assert.Equal("second"u8.ToArray(), texts[1].Data);
        Assert.Equal("Pasteboard item 1 of 2.", texts[0].Message);
        Assert.Equal("Pasteboard item 2 of 2.", texts[1].Message);
    }

    [MacFact]
    public void Png_is_analyzed_and_previewed()
    {
        PasteboardWriter.Set(("public.png", TinyPng(3, 2)));

        var entry = Find(_reader.Capture(CaptureOptions.Default), "public.png");
        var analysis = AnalyzerRegistry.CreateDefault().Analyze(entry);
        Assert.NotNull(analysis.Image);
        Assert.Equal(3, analysis.Image!.Width);
        Assert.Equal(2, analysis.Image.Height);
    }

    [MacFact]
    public void Change_count_is_the_sequence_number()
    {
        PasteboardWriter.Set((PasteboardWriter.Utf8Text, "one"u8.ToArray()));
        var first = _reader.Capture(CaptureOptions.Default);
        Assert.NotNull(first.SequenceNumber);
        Assert.Equal(first.SequenceNumber, _reader.GetSequenceNumber()); // reading does not change it

        PasteboardWriter.Set((PasteboardWriter.Utf8Text, "two"u8.ToArray()));
        Assert.NotEqual(first.SequenceNumber, _reader.GetSequenceNumber());
        var second = _reader.Capture(CaptureOptions.Default);
        Assert.NotEqual(first.SequenceNumber, second.SequenceNumber);
        Assert.True(_reader.SupportsChangeDetection);
    }

    [MacFact]
    public void Empty_pasteboard_has_no_formats()
    {
        PasteboardWriter.Set();
        Assert.Empty(_reader.Capture(CaptureOptions.Default).Formats);
    }

    [MacFact]
    public void Large_data_is_truncated_at_the_limit()
    {
        PasteboardWriter.Set((CustomType, new byte[1000]));
        var entry = Find(_reader.Capture(CaptureOptions.Default with { MaxBytesPerFormat = 100 }), CustomType);
        Assert.Equal(EntryStatus.Truncated, entry.Status);
        Assert.Equal(100, entry.Data.Length);
        Assert.Equal(1000, entry.OriginalSize);
        Assert.Equal("Only the first 100 of 1,000 bytes were read.", entry.Message);
    }

    [MacFact]
    public void Capture_of_10_MiB_completes_within_one_second()
    {
        var data = new byte[10 * 1024 * 1024];
        new Random(1).NextBytes(data);
        PasteboardWriter.Set((CustomType, data));

        _reader.Capture(CaptureOptions.Default); // warm-up
        var sw = Stopwatch.StartNew();
        var snapshot = _reader.Capture(CaptureOptions.Default);
        var analyses = snapshot.Formats.Select(AnalyzerRegistry.CreateDefault().Analyze).ToList();
        sw.Stop();

        Assert.Single(analyses);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), $"Took {sw.ElapsedMilliseconds} ms (NFR-01).");
    }

    [MacFact]
    public async Task Command_line_report_works_on_macOS()
    {
        PasteboardWriter.Set((PasteboardWriter.Utf8Text, "report"u8.ToArray()));
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var exitCode = await CliRunner.RunAsync(
            new CommandLineOptions(RunMode.Report, "-"), _reader, AnalyzerRegistry.CreateDefault(), stdout, stderr);

        Assert.Equal(0, exitCode);
        using var json = JsonDocument.Parse(stdout.ToString());
        Assert.Equal("macOS", json.RootElement.GetProperty("platform").GetString());
        var format = json.RootElement.GetProperty("formats")[0];
        Assert.Equal(PasteboardWriter.Utf8Text, format.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, format.GetProperty("id").ValueKind);
    }

    /// <summary>Builds a PNG signature and IHDR chunk, which is all the analyzer needs for the size.</summary>
    private static byte[] TinyPng(int width, int height)
    {
        var png = new byte[8 + 25];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(8), 13);
        "IHDR"u8.CopyTo(png.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20), (uint)height);
        png[24] = 8; // bit depth
        png[25] = 6; // RGBA
        return png;
    }
}

/// <summary>Unit tests that do not touch the pasteboard (run on every OS).</summary>
public class AppKitClassificationTests
{
    [Theory]
    [InlineData("public.utf8-plain-text", FormatKind.Standard)]
    [InlineData("public.png", FormatKind.Standard)]
    [InlineData("com.apple.webarchive", FormatKind.Registered)]
    [InlineData("org.chromium.source-url", FormatKind.Registered)]
    [InlineData("dyn.ah62d4rv4gu8yc6durvwwaznwmuuha2pxsvw0e55bsmwca7d3sbwu", FormatKind.Unclassified)]
    [InlineData("", FormatKind.Unclassified)]
    public void Classifies_type_identifiers(string type, FormatKind expected) =>
        Assert.Equal(expected, PasteboardTypes.Classify(type));

    [Fact]
    public void Item_note_is_given_only_for_multiple_items()
    {
        Assert.Null(PasteboardTypes.ItemNote(0, 1));
        Assert.Equal("Pasteboard item 2 of 3.", PasteboardTypes.ItemNote(1, 3));
    }
}
