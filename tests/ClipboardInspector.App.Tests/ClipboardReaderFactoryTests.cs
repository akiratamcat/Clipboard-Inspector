using ClipboardInspector.App.Services;
using ClipboardInspector.Platform.MacOS;
using ClipboardInspector.Platform.Windows;

namespace ClipboardInspector.App.Tests;

public class ClipboardReaderFactoryTests
{
    [Fact]
    public void Native_reader_matches_the_operating_system()
    {
        var reader = ClipboardReaderFactory.TryCreateNative();
        if (OperatingSystem.IsWindows())
        {
            Assert.IsType<Win32ClipboardReader>(reader);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Assert.IsType<AppKitClipboardReader>(reader);
            Assert.Equal("macOS", reader!.PlatformName);
            Assert.True(reader.SupportsChangeDetection);
        }
        else
        {
            Assert.Null(reader); // Linux: phase 2
        }
    }
}
