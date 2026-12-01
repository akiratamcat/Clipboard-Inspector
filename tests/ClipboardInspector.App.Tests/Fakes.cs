using System.Text;
using ClipboardInspector.App.Services;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.App.Tests;

internal sealed class FakeReader : IClipboardReader
{
    private readonly Queue<Func<Task<ClipboardSnapshot>>> _queue = new();

    public bool SupportsChangeDetection { get; init; } = true;

    public string PlatformName => "Fake";

    public long CurrentSequenceNumber { get; set; } = 1;

    public int CaptureCalls { get; private set; }

    public ClipboardSnapshot Default { get; set; } = Samples.Snapshot(1);

    public void Enqueue(ClipboardSnapshot snapshot) => _queue.Enqueue(() => Task.FromResult(snapshot));

    public void Enqueue(Exception error) => _queue.Enqueue(() => Task.FromException<ClipboardSnapshot>(error));

    public void Enqueue(Func<Task<ClipboardSnapshot>> pending) => _queue.Enqueue(pending);

    public long? GetSequenceNumber() => SupportsChangeDetection ? CurrentSequenceNumber : null;

    public Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default)
    {
        CaptureCalls++;
        return _queue.Count > 0 ? _queue.Dequeue()() : Task.FromResult(Default);
    }
}

internal sealed class FakeUi : IUserInteraction
{
    public bool Cancel { get; set; }

    public MemoryStream? LastStream { get; private set; }

    public string? LastSuggestedName { get; private set; }

    public List<string> ClipboardTexts { get; } = [];

    public Task<SaveTarget?> PickSaveFileAsync(string title, string suggestedFileName, string fileTypeName, string extension)
    {
        LastSuggestedName = suggestedFileName;
        if (Cancel)
        {
            return Task.FromResult<SaveTarget?>(null);
        }

        LastStream = new MemoryStream();
        return Task.FromResult<SaveTarget?>(new SaveTarget(LastStream, "memory://" + suggestedFileName));
    }

    public Task SetClipboardTextAsync(string text)
    {
        ClipboardTexts.Add(text);
        return Task.CompletedTask;
    }

    public List<AboutInfo> AboutShown { get; } = [];

    public Task ShowAboutAsync(AboutInfo info)
    {
        AboutShown.Add(info);
        return Task.CompletedTask;
    }
}

internal static class Samples
{
    public static readonly byte[] Png1x1 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public static ClipboardFormatEntry Entry(int index, uint id, string name, byte[] data, EntryStatus status = EntryStatus.Ok) =>
        new(index, id, name, Win32ClipboardFormats.Classify(id), Win32ClipboardFormats.GetStorage(id), data.Length, data, status,
            status == EntryStatus.Unreadable ? "Private format" : null);

    public static ClipboardSnapshot Snapshot(long sequence, string text = "Hello クリップボード") => new(
        new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
        "Fake",
        sequence,
        new ClipboardOwnerInfo(4321, "notepad", "Notepad"),
        [
            Entry(0, Win32ClipboardFormats.CF_UNICODETEXT, "CF_UNICODETEXT", Encoding.Unicode.GetBytes(text + "\0")),
            Entry(1, 0xC0A0, "PNG", Png1x1),
            Entry(2, 0xC0A1, "HTML Format", Encoding.UTF8.GetBytes("Version:0.9\r\nStartHTML:-1\r\nEndHTML:-1\r\nStartFragment:0000000089\r\nEndFragment:0000000100\r\n<b>bold</b>")),
            Entry(3, 0x0200, "Private 0x0200", [], EntryStatus.Unreadable),
        ]);
}
