namespace Battleships.Core;

/// <summary>The other player's game sent something that the rules do not allow.</summary>
public sealed class ProtocolException(string message, Exception? inner = null) : Exception(message, inner);
