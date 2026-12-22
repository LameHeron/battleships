using System.Security.Cryptography;

namespace Battleships.Core;

/// <summary>
/// A fleet and a random salt. Players swap the hash before the match and the secret after it, so
/// neither can move ships or lie about shots without being found out.
/// </summary>
internal sealed class FleetSecret
{
    private const int SaltSize = 16;
    private const int BytesPerShip = 4;

    private readonly byte[] _bytes;

    private FleetSecret(byte[] bytes) => _bytes = bytes;

    public static int Size => SaltSize + GameRules.Fleet.Count * BytesPerShip;

    public ReadOnlySpan<byte> Bytes => _bytes;

    public byte[] Hash() => SHA256.HashData(_bytes);

    public static FleetSecret Create(PlayerBoard board)
    {
        var bytes = new byte[Size];
        RandomNumberGenerator.Fill(bytes.AsSpan(0, SaltSize));
        var position = SaltSize;
        foreach (var ship in board.Ships)
        {
            bytes[position++] = (byte)ship.Start.Column;
            bytes[position++] = (byte)ship.Start.Row;
            bytes[position++] = (byte)ship.Length;
            bytes[position++] = (byte)ship.Orientation;
        }

        return new FleetSecret(bytes);
    }

    /// <summary>Checks the secret against the hash and rebuilds the board from it.</summary>
    public static PlayerBoard Open(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> hash)
    {
        if (bytes.Length != Size || !SHA256.HashData(bytes).AsSpan().SequenceEqual(hash))
            throw new ProtocolException("The opponent's fleet is not the one they started with");

        var board = new PlayerBoard();
        for (var i = SaltSize; i < Size; i += BytesPerShip)
        {
            var ship = new Ship(new Coordinate(bytes[i], bytes[i + 1]), bytes[i + 2], (Orientation)bytes[i + 3]);
            if (!Enum.IsDefined(ship.Orientation) || !board.CanPlace(ship))
                throw new ProtocolException("The opponent's fleet breaks the rules");
            board.Place(ship);
        }

        return board;
    }
}
