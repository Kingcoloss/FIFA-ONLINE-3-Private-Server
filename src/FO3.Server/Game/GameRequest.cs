using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FO3.Server.Game;

/// <summary>
/// A request as fifazf.exe means it: larger bodies come gzipped without a header saying so, and a
/// PUT or DELETE often comes as a POST with "_method" in its body.
/// </summary>
public sealed record GameRequest(string Method, JsonObject Body)
{
    public static async ValueTask<GameRequest> BindAsync(HttpContext http)
    {
        using var raw = new MemoryStream();
        await http.Request.Body.CopyToAsync(raw, http.RequestAborted);
        raw.Position = 0;
        var body = raw.Length > 1 && raw.GetBuffer() is [0x1f, 0x8b, ..]
            ? await ParseAsync(new GZipStream(raw, CompressionMode.Decompress), http.RequestAborted)
            : await ParseAsync(raw, http.RequestAborted);
        var method = body["_method"] is JsonValue v && v.TryGetValue(out string? m) ? m.ToUpperInvariant() : http.Request.Method;
        return new GameRequest(method, body);
    }

    public int? Int(string name) => Body[name] is JsonValue v && v.TryGetValue(out int n) ? n : null;
    /// <summary>A switch that is on unless the request turns it off.</summary>
    public bool IsOn(string name) => Body[name]?.GetValueKind() is not JsonValueKind.False;
    public string Text(string name) => Body[name] is JsonValue v && v.TryGetValue(out string? text) ? text : "";
    public IReadOnlyList<int> Ints(string name) => [.. (Body[name] as JsonArray ?? []).OfType<JsonValue>().Where(v => v.TryGetValue(out int _)).Select(v => v.GetValue<int>())];

    private static async Task<JsonObject> ParseAsync(Stream body, CancellationToken ct)
    {
        try { return await JsonNode.ParseAsync(body, cancellationToken: ct) as JsonObject ?? []; }
        catch (JsonException) { return []; } // no body, or none of ours to read
    }
}
