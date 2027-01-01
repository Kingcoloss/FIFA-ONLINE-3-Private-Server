using System.Collections.Concurrent;

namespace FO3.Server.Game;

/// <summary>
/// How long somebody plays: the time between the game's requests, added to the manager when his save
/// changes next. A whole match can pass without one; a longer silence is time away.
/// </summary>
public sealed class PlayTime
{
    private static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(20);
    private readonly ConcurrentDictionary<long, (DateTimeOffset Last, TimeSpan Played)> _accounts = new();

    public void Note(long account, DateTimeOffset now) => _accounts.AddOrUpdate(account, (now, TimeSpan.Zero), (_, a) =>
        (now, now > a.Last && now - a.Last <= LongestGap ? a.Played + (now - a.Last) : a.Played));

    /// <summary>The whole seconds not added yet.</summary>
    public long Take(long account)
    {
        while (_accounts.TryGetValue(account, out var a))
        {
            var seconds = (long)a.Played.TotalSeconds;
            if (_accounts.TryUpdate(account, (a.Last, a.Played - TimeSpan.FromSeconds(seconds)), a))
                return seconds;
        }
        return 0;
    }
}
