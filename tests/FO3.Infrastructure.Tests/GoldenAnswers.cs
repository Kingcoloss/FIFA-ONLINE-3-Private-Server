using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace FO3.Infrastructure.Tests;

/// <summary>The Python server's answers, and what an answer may not differ in. See docs/phase-b.md, Golden files.</summary>
internal static partial class GoldenAnswers
{
    public static JsonNode Read(string name) => JsonNode.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Golden", name)))!;

    /// <summary>Where a step's answer is not the expected one, but for what the step lists as "other".</summary>
    public static IEnumerable<string> Wrong(JsonNode step, JsonNode expected, JsonNode answer)
    {
        var other = step["other"]!.AsArray().Select(o => (string)o!).ToHashSet();
        return Differences(expected, answer).Where(d => !other.Contains(Index().Replace(d.Split(':')[0], "[]"))).Select(d => $"{step["request"]} {d}");
    }

    public static void None(IEnumerable<string> differences)
    {
        var first = differences.Take(10).ToList();
        Assert.True(first.Count == 0, string.Join(Environment.NewLine, first));
    }

    public static IEnumerable<string> Differences(JsonNode? a, JsonNode? b, string path = "")
    {
        switch (a, b)
        {
            case (JsonObject x, JsonObject y):
                foreach (var key in x.Select(p => p.Key).Union(y.Select(p => p.Key)))
                    if (!y.ContainsKey(key))
                        yield return $"{path}.{key}: missing {x[key]?.ToJsonString()}";
                    else if (!x.ContainsKey(key))
                        yield return $"{path}.{key}: added {y[key]?.ToJsonString()}";
                    else
                        foreach (var d in Differences(x[key], y[key], $"{path}.{key}"))
                            yield return d;
                break;
            case (JsonArray x, JsonArray y) when x.Count == y.Count:
                for (var i = 0; i < x.Count; i++)
                    foreach (var d in Differences(x[i], y[i], $"{path}[{i}]"))
                        yield return d;
                break;
            case (JsonValue x, JsonValue y) when x.GetValueKind() == JsonValueKind.Number && y.GetValueKind() == JsonValueKind.Number && (double)x == (double)y:
                break;
            default:
                if (!JsonNode.DeepEquals(a, b))
                    yield return $"{path}: {a?.ToJsonString()} -> {b?.ToJsonString()}";
                break;
        }
    }

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex Index();
}
