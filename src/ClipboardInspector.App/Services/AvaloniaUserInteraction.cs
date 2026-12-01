using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ClipboardInspector.App.Views;

namespace ClipboardInspector.App.Services;

/// <summary><see cref="IUserInteraction"/> implemented with Avalonia storage and clipboard APIs.</summary>
public sealed class AvaloniaUserInteraction : IUserInteraction
{
    private readonly TopLevel _topLevel;

    /// <summary>Initializes a new instance of the <see cref="AvaloniaUserInteraction"/> class.</summary>
    public AvaloniaUserInteraction(TopLevel topLevel)
    {
        _topLevel = topLevel;
    }

    /// <inheritdoc/>
    public async Task<SaveTarget?> PickSaveFileAsync(string title, string suggestedFileName, string fileTypeName, string extension)
    {
        var file = await _topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType(fileTypeName) { Patterns = [$"*.{extension}"] },
                FilePickerFileTypes.All,
            ],
        });
        if (file is null)
        {
            return null;
        }

        var stream = await file.OpenWriteAsync();
        return new SaveTarget(stream, file.TryGetLocalPath() ?? file.Name);
    }

    /// <inheritdoc/>
    public async Task SetClipboardTextAsync(string text)
    {
        if (_topLevel.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    /// <inheritdoc/>
    public Task ShowAboutAsync(AboutInfo info)
    {
        var dialog = new AboutWindow { DataContext = info };
        return _topLevel is Window owner ? dialog.ShowDialog(owner) : ShowNonModalAsync(dialog);
    }

    private static Task ShowNonModalAsync(Window dialog)
    {
        var closed = new TaskCompletionSource();
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.Show();
        return closed.Task;
    }
}
