namespace ClipboardInspector.App.Services;

/// <summary>User interactions that need the UI (file dialogs, clipboard writes). Abstracted for testing.</summary>
public interface IUserInteraction
{
    /// <summary>Asks the user for a file to save. Returns a writable stream and its display name, or <c>null</c> if cancelled.</summary>
    Task<SaveTarget?> PickSaveFileAsync(string title, string suggestedFileName, string fileTypeName, string extension);

    /// <summary>Puts <paramref name="text"/> on the clipboard (only on explicit user request, NFR-05).</summary>
    Task SetClipboardTextAsync(string text);

    /// <summary>Shows the About dialog and waits until it is closed (FR-18).</summary>
    Task ShowAboutAsync(AboutInfo info);
}

/// <summary>A file chosen by the user.</summary>
/// <param name="Stream">Writable stream; the caller disposes it.</param>
/// <param name="DisplayName">Name shown in status messages.</param>
public sealed record SaveTarget(Stream Stream, string DisplayName);
