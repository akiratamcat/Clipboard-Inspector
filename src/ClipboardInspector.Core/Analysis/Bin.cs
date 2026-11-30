using System.Buffers.Binary;

namespace ClipboardInspector.Core.Analysis;

/// <summary>Bounds-checked little/big endian reads. Out-of-range reads return <c>null</c> instead of throwing.</summary>
public static class Bin
{
    /// <summary>Reads an unsigned 16-bit little endian value.</summary>
    public static ushort? U16(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 2) ? BinaryPrimitives.ReadUInt16LittleEndian(d[offset..]) : null;

    /// <summary>Reads a signed 16-bit little endian value.</summary>
    public static short? I16(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 2) ? BinaryPrimitives.ReadInt16LittleEndian(d[offset..]) : null;

    /// <summary>Reads an unsigned 32-bit little endian value.</summary>
    public static uint? U32(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 4) ? BinaryPrimitives.ReadUInt32LittleEndian(d[offset..]) : null;

    /// <summary>Reads a signed 32-bit little endian value.</summary>
    public static int? I32(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 4) ? BinaryPrimitives.ReadInt32LittleEndian(d[offset..]) : null;

    /// <summary>Reads an unsigned 16-bit big endian value.</summary>
    public static ushort? U16BE(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 2) ? BinaryPrimitives.ReadUInt16BigEndian(d[offset..]) : null;

    /// <summary>Reads an unsigned 32-bit big endian value.</summary>
    public static uint? U32BE(ReadOnlySpan<byte> d, int offset) =>
        InRange(d, offset, 4) ? BinaryPrimitives.ReadUInt32BigEndian(d[offset..]) : null;

    /// <summary>Returns true when <paramref name="length"/> bytes are available at <paramref name="offset"/>.</summary>
    public static bool InRange(ReadOnlySpan<byte> d, long offset, long length) =>
        offset >= 0 && length >= 0 && offset + length <= d.Length;

    /// <summary>Formats a value as hexadecimal (<c>0x0000000D</c>).</summary>
    public static string Hex(uint value) => $"0x{value:X8}";
}
