using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Battleships.Engine.Networking;

/// <summary>
/// A public IPv4 address and port as a short text that is easy to send or read aloud. It is not
/// encrypted: whoever has the code knows the address.
/// </summary>
public static class InviteCode
{
    // No I, L, O or U, which are easy to confuse.
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int Length = 13;

    /// <param name="version">Codes from a different version of the game do not parse.</param>
    public static string Create(IPEndPoint address, byte version)
    {
        Span<byte> bytes = stackalloc byte[8];
        bytes[0] = version;
        address.Address.GetAddressBytes().CopyTo(bytes[1..]);
        BinaryPrimitives.WriteUInt16BigEndian(bytes[5..], (ushort)address.Port);
        bytes[7] = Checksum(bytes[..7]);

        var number = BinaryPrimitives.ReadUInt64BigEndian(bytes);
        var text = new char[Length];
        for (var i = Length - 1; i >= 0; i--, number >>= 5)
            text[i] = Alphabet[(int)(number & 31)];
        return $"{new string(text, 0, 5)}-{new string(text, 5, 4)}-{new string(text, 9, 4)}";
    }

    public static bool TryParse(string text, byte version, [NotNullWhen(true)] out IPEndPoint? address)
    {
        address = null;
        var symbols = text.ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1')
            .Where(c => c != '-' && !char.IsWhiteSpace(c)).Select(c => Alphabet.IndexOf(c)).ToArray();
        // 13 symbols hold 65 bits, one more than needed.
        if (symbols.Length != Length || symbols.Contains(-1) || symbols[0] > 15)
            return false;

        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, symbols.Aggregate(0UL, (sum, symbol) => sum << 5 | (uint)symbol));
        var port = BinaryPrimitives.ReadUInt16BigEndian(bytes[5..]);
        var isOneComputer = bytes[1] is > 0 and < 224;
        if (bytes[0] != version || bytes[7] != Checksum(bytes[..7]) || port == 0 || !isOneComputer)
            return false;

        address = new IPEndPoint(new IPAddress(bytes[1..5]), port);
        return true;
    }

    private static byte Checksum(ReadOnlySpan<byte> bytes)
    {
        var sum = 0x5A;
        foreach (var value in bytes)
            sum = (sum * 31 + value) % 251;
        return (byte)sum;
    }
}
