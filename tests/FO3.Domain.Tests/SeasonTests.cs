using System.Text.Json;
using FO3.Domain.Matches;
using FO3.Domain.Randomness;

namespace FO3.Domain.Tests;

public sealed class SeasonTests
{
    /// <summary>Whole seasons of 2 to 10 teams as the Python server plays them with the same dice: who meets whom, the results made up, the table and the sponsor's goal after every round.</summary>
    [Fact]
    public void A_season_goes_as_on_the_reference_server()
    {
        const int me = 100;
        foreach (var golden in JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Golden", "season.json"))).RootElement.EnumerateArray())
        {
            var teams = golden.GetProperty("teams").Deserialize<int[]>()!;
            var strengths = teams.Zip(golden.GetProperty("strengths").Deserialize<double[]>()!).ToDictionary(t => t.First, t => t.Second);
            var season = Season.Start(13, teams, Season.FirstLevel, golden.GetProperty("sponsor").GetString(), DateTimeOffset.UnixEpoch);
            var random = new PyRandom(golden.GetProperty("seed").GetString()!);
            foreach (var (round, expected) in golden.GetProperty("rounds").EnumerateArray().Index())
            {
                var mine = expected.GetProperty("mine").Deserialize<int[]?>() is [var home, var away] ? new Goals(home, away) : null;
                var results = season.Play(round, me, mine, t => strengths[t], random);
                Assert.Equal(expected.GetProperty("results").Deserialize<int[][]>()!, results.Select(r => (int[])[r.Home, r.Away, r.Goals.Home, r.Goals.Away]));
                Assert.Equal(expected.GetProperty("table").Deserialize<int[][]>()!, season.League!.Statistics.Select(t => (int[])
                    [t.Key, t.Value.Rank, t.Value.Point, t.Value.Wins, t.Value.Draws, t.Value.Losses, t.Value.Goals, t.Value.GoalsConceded, t.Value.AwayGoals, t.Value.Before!.Rank]));
                var (progress, achieved) = Sponsors.ProgressOf(season, me);
                Assert.Equal((expected.GetProperty("mission")[0].GetInt32(), expected.GetProperty("mission")[1].GetBoolean()), (progress, achieved));
            }
        }
    }

    [Theory]
    [InlineData(7.55, 1, 7.5), InlineData(6.25, 1, 6.2), InlineData(6.35, 1, 6.3), InlineData(8.75, 1, 8.8), InlineData(0.125, 2, 0.12), InlineData(2.675, 2, 2.67)]
    public void Rounds_as_Python_does(double value, int digits, double expected) => Assert.Equal(expected, PyMath.Round(value, digits));
}
