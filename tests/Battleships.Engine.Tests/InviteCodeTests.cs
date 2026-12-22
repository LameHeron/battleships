using System.Net;
using Battleships.Engine.Networking;
using Xunit;

namespace Battleships.Engine.Tests;

public class InviteCodeTests
{
    private static readonly IPEndPoint Address = new(IPAddress.Parse("203.0.113.200"u8), 54321);

    [Fact]
    public void ReadsBackWhatItWrote()
    {
        var random = new Random(1);
        for (var i = 0; i < 1000; i++)
        {
            var address = new IPEndPoint(
                new IPAddress([(byte)random.Next(1, 224), (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)]),
                random.Next(1, 65536));
            Assert.True(InviteCode.TryParse(InviteCode.Create(address, 1), 1, out var parsed));
            Assert.Equal(address, parsed);
        }
    }

    [Fact]
    public void ForgivesCaseSpacesAndSimilarLetters()
    {
        var code = InviteCode.Create(Address, 1).ToLowerInvariant().Replace('0', 'o').Replace('1', 'l').Replace("-", " ");
        Assert.True(InviteCode.TryParse($" {code}\n", 1, out var parsed));
        Assert.Equal(Address, parsed);
    }

    [Fact]
    public void CatchesEveryWrongCharacter()
    {
        var code = InviteCode.Create(Address, 1);
        for (var i = 0; i < code.Length; i++)
            foreach (var other in "0123456789ABCDEFGHJKMNPQRSTVWXYZ")
                if (code[i] != '-' && code[i] != other)
                    Assert.False(InviteCode.TryParse(code[..i] + other + code[(i + 1)..], 1, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("ZZZZZ-ZZZZ-ZZZZ")]
    [InlineData("привет-привет")]
    public void RejectsOtherText(string text) => Assert.False(InviteCode.TryParse(text, 1, out _));

    [Fact]
    public void RejectsOtherVersionsAndUnusableAddresses()
    {
        Assert.False(InviteCode.TryParse(InviteCode.Create(Address, 2), 1, out _));
        Assert.False(InviteCode.TryParse(InviteCode.Create(new IPEndPoint(IPAddress.Broadcast, 5), 1), 1, out _));
        Assert.False(InviteCode.TryParse(InviteCode.Create(new IPEndPoint(IPAddress.Loopback, 0), 1), 1, out _));
    }
}
