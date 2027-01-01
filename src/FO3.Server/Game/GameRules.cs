using System.Text.Json.Nodes;
using FO3.Domain.Clubs;
using FO3.Domain.Matches;

namespace FO3.Server.Game;

/// <summary>Rules the client is told too: read from the same files it gets, so that both go by the same.</summary>
public sealed class GameRules
{
    private readonly Dictionary<int, IReadOnlyList<ItemCount>> _levels;
    private readonly Dictionary<int, JsonNode> _items = [];
    private readonly JsonNode _difficulty, _reward;

    public GameRules(ResponseFiles files)
    {
        JsonObject Read(string name) => JsonNode.Parse(files[name])!.AsObject();
        _levels = Read("static_db_REWARDS_coachlevelup").ToDictionary(l => int.Parse(l.Key), l => (IReadOnlyList<ItemCount>)
            [.. l.Value!["items"]!.AsArray().Select(i =>
            {
                _items[(int)i!["itemid"]!] = i["staticdata"]!;
                return new ItemCount((int)i["itemid"]!, (long)i["count"]!);
            })]);
        _difficulty = Read("static_db_LEAGUE2DIFFICULTY");
        _reward = Read("static_db_LEAGUE2REWARD")["sponsor"]!;
    }

    /// <summary>What a manager gets for reaching a level.</summary>
    public IReadOnlyList<ItemCount> LevelReward(int level) => _levels.GetValueOrDefault(level) ?? [];

    /// <summary>What the client shows of an item: its name, icon and kind.</summary>
    public JsonNode? Item(int itemId) => _items.GetValueOrDefault(itemId);

    /// <summary>Up, down and the sponsors' money at a level of League.</summary>
    public SeasonLevel League(int level)
    {
        var group = _difficulty["league2difficulty"]![level.ToString()]?["groupId"]?.ToString() ?? "";
        var promote = _difficulty["league2promote"]![group];
        return new((int?)promote?["promote_rank"] ?? 0, (int?)promote?["demote_rank"] ?? 0,
            Sponsors.All.ToDictionary(s => s.Mission, s => (int?)_reward[s.SponsorId]?[level.ToString()]?["count"] ?? 0));
    }
}
