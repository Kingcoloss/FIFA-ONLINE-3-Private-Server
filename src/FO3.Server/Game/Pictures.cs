using System.IO.Compression;
using System.Text.RegularExpressions;

namespace FO3.Server.Game;

/// <summary>
/// The pictures of Garena's dead CDN (GET /cdn/externalAssets/...: crests, faces, kits, shop art),
/// from the repository's folders first and then the packed copy. Asked without a session, so an
/// answer never depends on who asks.
/// </summary>
public sealed partial class Pictures : IDisposable
{
    private const string Prefix = "externalAssets/";
    private readonly string[] _folders;
    private readonly ZipArchive _archive;
    private readonly Dictionary<string, ZipArchiveEntry> _packed;

    /// <param name="root">The folder that holds assets/, externalAssets/ and cdn/fo3id-cdn.zip.</param>
    public Pictures(string root)
    {
        _folders = [Path.Combine(root, "assets", "externalAssets"), Path.Combine(root, "externalAssets")];
        _archive = ZipFile.OpenRead(Path.Combine(root, "cdn", "fo3id-cdn.zip"));
        _packed = _archive.Entries.ToDictionary(e => e.FullName, StringComparer.Ordinal);
    }

    /// <summary>The picture's type and bytes, or null (the game then shows its own default).</summary>
    public (string Type, byte[] Bytes)? Find(string path)
    {
        // the client has no art for a staff pack: that staff's picture; the "default ball" (0) has
        // none either: the plain ball (6); only the big flags exist
        path = StaffPack().Replace(path, "externalAssets/staffs/$1.png");
        path = path == "externalAssets/balls/ball_0.png" ? "externalAssets/balls/ball_6.png" : path;
        path = path.Replace("externalAssets/countries/smallFlags/", "externalAssets/countries/", StringComparison.Ordinal);
        // a crest missing in one size is its other size
        var other = path.Contains("crests/large/") ? path.Replace("crests/large/", "crests/small/") : path.Replace("crests/small/", "crests/large/");
        var bytes = Read(path) ?? (other == path ? null : Read(other));
        return bytes is null ? null : (Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".swf" => "application/x-shockwave-flash",
            _ => "application/octet-stream",
        }, bytes);
    }

    private byte[]? Read(string path)
    {
        if (!path.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        foreach (var folder in _folders)
        {
            var file = Path.GetFullPath(path[Prefix.Length..], folder);
            if (file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(file))
                return File.ReadAllBytes(file);
        }
        if (!_packed.TryGetValue(path, out var entry))
            return null;
        lock (_archive) // an archive reads one entry at a time
        {
            var bytes = new byte[entry.Length];
            using var packed = entry.Open();
            packed.ReadExactly(bytes);
            return bytes;
        }
    }

    public void Dispose() => _archive.Dispose();

    [GeneratedRegex(@"^externalAssets/shop/staffpack_(\d+)\.png$")]
    private static partial Regex StaffPack();
}
