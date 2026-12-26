using System.Collections.Concurrent;

namespace FO3.Server.Fallback;

/// <summary>
/// The client requests no endpoint handles, counted by method and path: the live list of what is
/// still to be ported (GET /fallbacks on the admin port).
/// </summary>
public sealed class FallbackMonitor
{
    public sealed record Hit(string Method, string Path, long Count, DateTimeOffset First, DateTimeOffset Last);

    private readonly ConcurrentDictionary<(string, string), Hit> _hits = new();

    public void Record(string method, string path, DateTimeOffset at) =>
        _hits.AddOrUpdate((method, path), _ => new Hit(method, path, 1, at, at),
            (_, h) => h with { Count = h.Count + 1, Last = at });

    public IReadOnlyList<Hit> Snapshot() =>
        _hits.Values.OrderByDescending(h => h.Count).ThenBy(h => h.Path, StringComparer.Ordinal).ToList();
}
