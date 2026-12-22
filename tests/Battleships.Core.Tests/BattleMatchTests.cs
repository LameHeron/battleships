using Xunit;

namespace Battleships.Core.Tests;

public class BattleMatchTests
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task HitKeepsTheTurnAndMissPassesIt()
    {
        var enemy = PlayerBoard.CreateRandom(new Random(1));
        var match = new BattleMatch(
            PlayerBoard.CreateRandom(new Random(2)), new ComputerOpponent(enemy, new Random(3)), Side.Player);
        var ship = enemy.Ships[0];
        var water = ship.Start.Neighbours(GameRules.BoardSize).First(cell => enemy.ShipAt(cell) is null);

        Assert.Equal(ShotResult.Hit, await match.FireAsync(ship.Start, Token));
        Assert.Equal(Side.Player, match.Turn);
        Assert.Equal(ShotResult.Miss, await match.FireAsync(water, Token));
        Assert.Equal(Side.Opponent, match.Turn);
        await Assert.ThrowsAsync<InvalidOperationException>(() => match.FireAsync(new Coordinate(9, 9), Token));
    }

    [Fact]
    public async Task ComputerPlaysWholeMatchesLegally()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var match = new BattleMatch(
                PlayerBoard.CreateRandom(random),
                new ComputerOpponent(PlayerBoard.CreateRandom(random), random),
                Side.Opponent);

            while (match.Winner is null)
            {
                if (match.Turn == Side.Opponent)
                    await match.WaitForOpponentAsync(Token);
                else
                    await match.FireAsync(RandomUnknown(match.Target, random), Token);
            }

            await Assert.ThrowsAsync<InvalidOperationException>(() => match.WaitForOpponentAsync(Token));
        }
    }

    [Fact]
    public async Task ComputerNeedsFarFewerShotsThanRandomFire()
    {
        const int games = 100;
        var (computerShots, randomShots) = (0, 0);
        for (var seed = 0; seed < games; seed++)
        {
            var random = new Random(seed);
            var board = PlayerBoard.CreateRandom(random);
            var computer = new ComputerOpponent(PlayerBoard.CreateRandom(random), random);
            while (!board.IsDefeated)
            {
                var shot = await computer.ChooseShotAsync(Token);
                await computer.ReportShotAsync(shot, board.ReceiveShot(shot), Token);
                computerShots++;
            }

            board = PlayerBoard.CreateRandom(random);
            var target = new TargetBoard();
            while (!board.IsDefeated)
            {
                var shot = RandomUnknown(target, random);
                target.Record(shot, board.ReceiveShot(shot));
                randomShots++;
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Average shots: computer {(double)computerShots / games}, random {(double)randomShots / games}");
        Assert.True(computerShots < randomShots * 0.85, $"{computerShots} against {randomShots}");
    }

    private static Coordinate RandomUnknown(TargetBoard target, Random random)
    {
        var cells = (
            from row in Enumerable.Range(0, GameRules.BoardSize)
            from column in Enumerable.Range(0, GameRules.BoardSize)
            let cell = new Coordinate(column, row)
            where target.CanShoot(cell)
            select cell).ToArray();
        return cells[random.Next(cells.Length)];
    }
}
