using System.Text;
using ClipboardInspector.Core.Analysis.Analyzers.Windows;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers;

/// <summary>Fallback analyzer that guesses the content type from leading bytes (FR-14).</summary>
public sealed class SignatureSniffer : IFormatAnalyzer
{
    private const int TextPreviewBytes = 64 * 1024;

    /// <inheritdoc/>
    public string Name => "Signature";

    /// <summary>Guesses the content type of <paramref name="d"/>.</summary>
    public static string Sniff(ReadOnlySpan<byte> d)
    {
        if (d.IsEmpty)
        {
            return "Empty";
        }

        if (ImageSignatures.Detect(d) is { } image)
        {
            return image + " image";
        }

        if (d.StartsWith("PK\x03\x04"u8))
        {
            return "ZIP archive (or Office Open XML)";
        }

        if (d.StartsWith("%PDF-"u8))
        {
            return "PDF document";
        }

        if (d.StartsWith(@"{\rtf"u8))
        {
            return "Rich Text Format";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]))
        {
            return "OLE compound document";
        }

        if (d.Length >= 44 && Bin.U32(d, 0) == 1 && Bin.U32(d, 40) == EnhMetaFileAnalyzer.EmfSignature)
        {
            return "Enhanced metafile (EMF)";
        }

        if (d.StartsWith("RIFF"u8))
        {
            return "RIFF container";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return "UTF-8 text (BOM)";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return "UTF-16LE text (BOM)";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return "UTF-16BE text (BOM)";
        }

        if (TextDecoder.LooksLikeUtf16LE(d))
        {
            return "UTF-16LE text (guessed)";
        }

        if (LooksLikeText(d))
        {
            var head = Encoding.ASCII.GetString(d[..Math.Min(d.Length, 256)]).TrimStart().ToLowerInvariant();
            if (head.StartsWith("<?xml", StringComparison.Ordinal))
            {
                return "XML text";
            }

            if (head.StartsWith("<!doctype html", StringComparison.Ordinal) || head.StartsWith("<html", StringComparison.Ordinal))
            {
                return "HTML text";
            }

            if (head.StartsWith('{') || head.StartsWith('['))
            {
                return "Text (possibly JSON)";
            }

            return "ASCII/UTF-8 text (guessed)";
        }

        return "Binary data";
    }

    /// <summary>Returns true when the bytes look like ASCII/UTF-8 text.</summary>
    public static bool LooksLikeText(ReadOnlySpan<byte> d)
    {
        var length = Math.Min(d.Length, 4096);
        var terminator = d[..length].IndexOf((byte)0);
        if (terminator >= 0)
        {
            // A single trailing NUL terminator is allowed.
            if (d[terminator..length].ContainsAnyExcept((byte)0))
            {
                return false;
            }

            length = terminator;
        }

        if (length == 0)
        {
            return false;
        }

        var sample = d[..length];
        var control = 0;
        foreach (var b in sample)
        {
            if (b < 0x20 && b is not (byte)'\t' and not (byte)'\n' and not (byte)'\r')
            {
                control++;
            }
        }

        if (control > length / 100)
        {
            return false;
        }

        return Utf8IsMostlyValid(sample);
    }

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => true;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var kind = Sniff(d);
        var b = new ResultBuilder { Summary = kind };
        b.Add("Detected content", kind)
            .Add("Size", d.Length)
            .Add("First bytes", Convert.ToHexString(d, 0, Math.Min(d.Length, 16)));

        if (kind.Contains("text", StringComparison.OrdinalIgnoreCase) || kind.Contains("XML", StringComparison.Ordinal) || kind.Contains("Rich Text", StringComparison.Ordinal))
        {
            var encoding = TextDecoder.Detect(d);
            b.Text = TextDecoder.Decode(d, encoding, TextPreviewBytes).Text;
            b.Add("Encoding (guessed)", encoding);
        }

        if (ImageSignatures.Detect(d) is { } image)
        {
            b.Image = new ImagePreview(d, image, null, null);
        }

        return b.Build(Name);
    }

    private static bool Utf8IsMostlyValid(ReadOnlySpan<byte> d)
    {
        // Allow a truncated sequence at the end of the sample.
        var status = System.Text.Unicode.Utf8.ToUtf16(d, new char[d.Length], out var read, out _, replaceInvalidSequences: false, isFinalBlock: false);
        return status is System.Buffers.OperationStatus.Done or System.Buffers.OperationStatus.NeedMoreData || read >= d.Length - 3;
    }
}
