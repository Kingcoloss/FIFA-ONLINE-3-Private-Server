using System.Text.Json;
using System.Text.Json.Serialization;

namespace FO3.Domain.Clubs;

/// <summary>A player's place on the team sheet.</summary>
public sealed class SquadPosition
{
    /// <summary>The card.</summary>
    public required string Id { get; init; }
    public required int Spid { get; init; }
    /// <summary><see cref="Cards.Positions"/>: a place on the pitch or the bench.</summary>
    public required int Pos { get; set; }
    /// <summary>A starter's [attacking, defensive participation, x, y]; without it the client benches him.</summary>
    public double[]? Starting { get; set; }
}

/// <summary>A team sheet: eleven starters and the bench, the captain and who takes the set pieces.</summary>
public sealed class Squad
{
    /// <summary>Left corner, right corner, free kick, penalty, second free kick.</summary>
    public const int KickerCount = 5;
    public const int Starters = 11;

    public List<SquadPosition> Positions { get; set; } = [];
    public string Captain { get; set; } = "";
    public List<string> Kickers { get; set; } = [];
    public int? Formation { get; set; }
    public JsonElement? WorkRate { get; set; }

    [JsonIgnore] public IEnumerable<SquadPosition> Eleven => Positions.Where(p => Cards.Positions.IsStarter(p.Pos));
    public bool Has(string cardId) => Positions.Any(p => p.Id == cardId);

    /// <summary>A copy to change, or to keep as it is.</summary>
    public Squad Copy() => new()
    {
        Positions = [.. Positions.Select(p => new SquadPosition { Id = p.Id, Spid = p.Spid, Pos = p.Pos, Starting = p.Starting })],
        Captain = Captain,
        Kickers = [.. Kickers],
        Formation = Formation,
        WorkRate = WorkRate,
    };
}
