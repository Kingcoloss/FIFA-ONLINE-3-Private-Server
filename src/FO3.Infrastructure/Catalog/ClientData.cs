using System.Data.Common;
using System.Text.Json;
using FO3.Domain;

namespace FO3.Infrastructure.Catalog;

/// <summary>
/// The client's data on this server. The server may run where there is no client (a container), so
/// the launcher brings the files; until the cards are there the game cannot get past its sign-in.
/// </summary>
public sealed class ClientData(string folder)
{
    private readonly Lock _gate = new();
    private GameData? _current;

    /// <summary>Read at the first use and after a change; null without the cards.</summary>
    public GameData? Current
    {
        get
        {
            lock (_gate)
                return _current ??= ClientFiles.Read(folder);
        }
    }

    /// <summary>Puts one of <see cref="ClientFiles.Names"/> in place, if it is what its name says: null, else what is wrong.</summary>
    public async Task<string?> ReplaceAsync(string name, Stream content, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folder);
        var arrived = Path.Combine(folder, $"{name}.{Guid.NewGuid():N}.new");
        try
        {
            await using (var file = File.Create(arrived))
                await content.CopyToAsync(file, ct);
            ClientFiles.Check(name, arrived);
            lock (_gate)
            {
                File.Move(arrived, Path.Combine(folder, name), overwrite: true);
                _current = null;
            }
            return null;
        }
        catch (Exception e) when (e is DbException or JsonException or InvalidCastException)
        {
            return e.Message;
        }
        finally
        {
            File.Delete(arrived); // nothing there when it was moved
        }
    }
}
