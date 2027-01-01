using FO3.Server.Game;

namespace FO3.Server.Tests;

public sealed class PlayTimeTests
{
    [Fact]
    public void Counts_the_time_between_requests_but_not_a_long_silence()
    {
        var (played, start) = (new PlayTime(), DateTimeOffset.UnixEpoch);
        foreach (var seconds in (double[])[0, 1.5, 3, 903, 903 + 1201, 903 + 1202])
            played.Note(1, start.AddSeconds(seconds));
        played.Note(2, start);
        Assert.Equal((904, 0, 0, 0), (played.Take(1), played.Take(1), played.Take(2), played.Take(3)));
    }
}
