using System.Collections.Frozen;

namespace FO3.Server.Game;

/// <summary>
/// Answers that never change, one file each: responses/static_db_PLAYLIMIT.json answers
/// /static/db/PLAYLIMIT. They were written by the Python server or for it (docs/phase-b.md).
/// </summary>
public sealed class ResponseFiles(string folder)
{
    private readonly FrozenDictionary<string, byte[]> _files = Directory.EnumerateFiles(folder, "*.json")
        .ToFrozenDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllBytes, StringComparer.Ordinal);

    public byte[]? Find(string path) => _files.GetValueOrDefault(path.Trim('/').Replace('/', '_'));

    /// <summary>A file the server builds an answer from.</summary>
    public byte[] this[string name] => _files[name];
}
