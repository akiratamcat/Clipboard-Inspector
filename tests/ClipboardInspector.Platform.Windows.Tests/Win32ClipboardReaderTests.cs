using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.Windows.Tests;

[Collection(ClipboardCollection.Name)]
[SupportedOSPlatform("windows")]
public class Win32ClipboardReaderTests
{
    private readonly Win32ClipboardReader _reader = new();

    private static byte[] Utf16Z(string s) => Encoding.Unicode.GetBytes(s + "\0");

    private static ClipboardFormatEntry Find(ClipboardSnapshot s, uint id) => s.Formats.Single(f => f.Win32FormatId == id);

    [WindowsFact]
    public async Task Reads_unicode_text_and_synthesized_formats()
    {
        ClipboardWriter.Set((Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("テスト text")));
        var snapshot = await _reader.CaptureAsync(CaptureOptions.Default);

        Assert.Equal("Windows", snapshot.Platform);
        var text = Find(snapshot, Win32ClipboardFormats.CF_UNICODETEXT);
        Assert.Equal(EntryStatus.Ok, text.Status);
        Assert.Equal("CF_UNICODETEXT", text.Name);
        Assert.Equal(FormatKind.Standard, text.Kind);
        Assert.Equal(Utf16Z("テスト text"), text.Data.AsSpan(0, Utf16Z("テスト text").Length).ToArray());
        Assert.Equal(0, text.Index);

        // Windows synthesizes CF_TEXT / CF_OEMTEXT / CF_LOCALE from CF_UNICODETEXT.
        Assert.Contains(snapshot.Formats, f => f.Win32FormatId == Win32ClipboardFormats.CF_TEXT && f.Status == EntryStatus.Ok);
        Assert.Contains(snapshot.Formats, f => f.Win32FormatId == Win32ClipboardFormats.CF_LOCALE);

        var analysis = AnalyzerRegistry.CreateDefault().Analyze(text);
        Assert.Equal("テスト text", analysis.Text);
    }

    [WindowsFact]
    public void Reads_registered_format()
    {
        var id = ClipboardWriter.Register("ClipboardInspector.Test.Custom");
        var data = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        ClipboardWriter.Set((id, data));

        var entry = Find(_reader.Capture(CaptureOptions.Default), id);
        Assert.Equal("ClipboardInspector.Test.Custom", entry.Name);
        Assert.Equal(FormatKind.Registered, entry.Kind);
        Assert.Equal(StorageKind.Bytes, entry.Storage);
        Assert.True(entry.OriginalSize >= 256);
        Assert.Equal(data, entry.Data.AsSpan(0, 256).ToArray());
        Assert.Equal("ClipboardInspector.Test.Custom", Win32ClipboardReader.GetFormatName(id));
    }

    [WindowsFact]
    public void Private_format_is_not_read()
    {
        ClipboardWriter.Set((Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("x")), (0x0200u, new byte[] { 1, 2, 3 }));
        var entry = Find(_reader.Capture(CaptureOptions.Default), 0x0200);
        Assert.Equal(EntryStatus.Unreadable, entry.Status);
        Assert.Equal(FormatKind.Win32Private, entry.Kind);
        Assert.Empty(entry.Data);
        Assert.Equal("Private 0x0200", entry.Name);
        Assert.NotNull(entry.Message);
    }

    [WindowsFact]
    public void Reads_hdrop()
    {
        var files = new[] { @"C:\Temp\a.txt", @"C:\Temp\日本語.png" };
        using var ms = new MemoryStream();
        var header = new byte[20];
        BitConverter.GetBytes(20u).CopyTo(header, 0);
        BitConverter.GetBytes(1u).CopyTo(header, 16);
        ms.Write(header);
        foreach (var f in files)
        {
            ms.Write(Utf16Z(f));
        }

        ms.Write(new byte[2]);
        ClipboardWriter.Set((Win32ClipboardFormats.CF_HDROP, ms.ToArray()));

        var entry = Find(_reader.Capture(CaptureOptions.Default), Win32ClipboardFormats.CF_HDROP);
        var analysis = AnalyzerRegistry.CreateDefault().Analyze(entry);
        Assert.Equal("2", analysis.Properties.Single(p => p.Name == "File count").Value);
        Assert.Equal(files[1], analysis.Properties.Single(p => p.Name == "File[1]").Value);
    }

    [WindowsFact]
    public void Reads_dib_and_synthesized_bitmap_handle()
    {
        const int w = 4, h = 3;
        var dib = new byte[40 + (w * h * 4)];
        BitConverter.GetBytes(40).CopyTo(dib, 0);
        BitConverter.GetBytes(w).CopyTo(dib, 4);
        BitConverter.GetBytes(h).CopyTo(dib, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(dib, 12);
        BitConverter.GetBytes((ushort)32).CopyTo(dib, 14);
        ClipboardWriter.Set((Win32ClipboardFormats.CF_DIB, dib));

        var snapshot = _reader.Capture(CaptureOptions.Default);
        var registry = AnalyzerRegistry.CreateDefault();

        var dibEntry = Find(snapshot, Win32ClipboardFormats.CF_DIB);
        var dibAnalysis = registry.Analyze(dibEntry);
        Assert.NotNull(dibAnalysis.Image);
        Assert.Equal(w, dibAnalysis.Image!.Width);

        // CF_BITMAP is synthesized by Windows and read through GetObject.
        var bitmap = Find(snapshot, Win32ClipboardFormats.CF_BITMAP);
        Assert.Equal(StorageKind.GdiBitmap, bitmap.Storage);
        Assert.Equal(EntryStatus.Ok, bitmap.Status);
        var bmAnalysis = registry.Analyze(bitmap);
        Assert.Equal(w.ToString(System.Globalization.CultureInfo.InvariantCulture), bmAnalysis.Properties.Single(p => p.Name == "bmWidth").Value);
        Assert.Equal(h.ToString(System.Globalization.CultureInfo.InvariantCulture), bmAnalysis.Properties.Single(p => p.Name == "bmHeight").Value);
    }

    [WindowsFact]
    public void Sequence_number_changes_and_matches_current_value()
    {
        ClipboardWriter.Set((Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("one")));
        var first = _reader.Capture(CaptureOptions.Default);
        Assert.Equal(first.SequenceNumber, _reader.GetSequenceNumber()); // design D-01: no self-induced change after capture

        ClipboardWriter.Set((Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("two")));
        Assert.NotEqual(first.SequenceNumber, _reader.GetSequenceNumber());
        var second = _reader.Capture(CaptureOptions.Default);
        Assert.NotEqual(first.SequenceNumber, second.SequenceNumber);
    }

    [WindowsFact]
    public void Owner_process_is_reported()
    {
        var hwnd = ClipboardWriter.CreateMessageWindow();
        Assert.NotEqual(0, hwnd);
        try
        {
            ClipboardWriter.Set(hwnd, (Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("owned")));
            var snapshot = _reader.Capture(CaptureOptions.Default);
            Assert.NotNull(snapshot.Owner);
            Assert.Equal(Environment.ProcessId, snapshot.Owner!.ProcessId);
            Assert.Equal(Process.GetCurrentProcess().ProcessName, snapshot.Owner.ProcessName);
            Assert.Equal("Static", snapshot.Owner.WindowClass, ignoreCase: true);
        }
        finally
        {
            ClipboardWriter.Set((Win32ClipboardFormats.CF_UNICODETEXT, Utf16Z("released")));
            ClipboardWriter.DestroyWindow(hwnd);
        }
    }

    [WindowsFact]
    public void Large_data_is_truncated_at_the_limit()
    {
        var id = ClipboardWriter.Register("ClipboardInspector.Test.Large");
        ClipboardWriter.Set((id, new byte[1000]));
        var entry = Find(_reader.Capture(CaptureOptions.Default with { MaxBytesPerFormat = 100 }), id);
        Assert.Equal(EntryStatus.Truncated, entry.Status);
        Assert.Equal(100, entry.Data.Length);
        Assert.True(entry.OriginalSize >= 1000);
    }

    [WindowsFact]
    public void Empty_clipboard_has_no_formats()
    {
        ClipboardWriter.Set();
        Assert.Empty(_reader.Capture(CaptureOptions.Default).Formats);
    }

    [WindowsFact]
    public async Task Locked_clipboard_throws_after_retries()
    {
        using var opened = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            // The holder must open the clipboard with its own window. OpenClipboard succeeds when the
            // requested window equals the window that currently has it open, so if both sides passed
            // NULL the reader would be able to open the "locked" clipboard.
            var window = ClipboardWriter.CreateMessageWindow();
            if (window == 0)
            {
                return; // 'opened' stays unset and the test fails below instead of crashing the host.
            }

            try
            {
                try
                {
                    ClipboardWriter.Open(window);
                }
                catch (InvalidOperationException)
                {
                    return;
                }

                opened.Set();
                release.Wait();
                NativeMethods.CloseClipboard();
            }
            finally
            {
                ClipboardWriter.DestroyWindow(window);
            }
        });
        holder.Start();
        try
        {
            Assert.True(opened.Wait(TimeSpan.FromSeconds(5)));
            var options = CaptureOptions.Default with { AccessRetryCount = 3, AccessRetryInterval = TimeSpan.FromMilliseconds(10) };
            var ex = await Assert.ThrowsAsync<ClipboardAccessException>(() => _reader.CaptureAsync(options));
            Assert.Contains("3 attempts", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            release.Set();
            holder.Join();
        }

        // Works again once released.
        Assert.NotNull(_reader.Capture(CaptureOptions.Default));
    }

    [WindowsFact]
    public void Capture_of_10_MiB_completes_within_one_second()
    {
        var id = ClipboardWriter.Register("ClipboardInspector.Test.Perf");
        var data = new byte[10 * 1024 * 1024];
        new Random(1).NextBytes(data);
        ClipboardWriter.Set((id, data));

        _reader.Capture(CaptureOptions.Default); // warm-up
        var sw = Stopwatch.StartNew();
        var snapshot = _reader.Capture(CaptureOptions.Default);
        var analyses = snapshot.Formats.Select(AnalyzerRegistry.CreateDefault().Analyze).ToList();
        sw.Stop();

        Assert.Single(analyses);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), $"Took {sw.ElapsedMilliseconds} ms (NFR-01).");
    }
}
