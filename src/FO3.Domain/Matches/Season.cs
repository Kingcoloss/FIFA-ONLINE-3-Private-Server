using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using FO3.Domain.Clubs;
using FO3.Domain.Randomness;

namespace FO3.Domain.Matches;

/// <summary>
/// Single > League: a club and nine others, each against each at home and away. The client builds the
/// calendar itself from the teams and the opening day; the server keeps the results and the table.
/// </summary>
public sealed class Season
{
    public const int FirstLevel = 10, UltimateLevel = 20, TopLevel = 24;

    public int? LeagueId { get; set; }
    /// <summary>10 to 19 normal, 20 to 24 ultimate.</summary>
    public int DifficultySelect { get; set; } = FirstLevel;
    /// <summary>Which of <see cref="Sponsors"/> the manager signed with.</summary>
    public JsonNode? Sponsor { get; set; }
    /// <summary>"league:3" tells the client which day it is.</summary>
    public string LastStatus { get; set; } = "";
    /// <summary>In milliseconds since 1970.</summary>
    public long? OpeningDay { get; set; }
    public SponsorOffice SponsorOffice { get; set; } = new(new("none"));
    public LeagueTable? League { get; set; }
    /// <summary>What the manager's players did in the season's matches, by card.</summary>
    public Dictionary<string, PlayerRecord> PlayerRecords { get; set; } = [];
    /// <summary>The match being played.</summary>
    public PendingMatch? Pending { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Started and not ended: an ended one stays until the next starts, its reward screen reads it.</summary>
    [JsonIgnore] public bool IsFinished => SponsorOffice.Season.Status == "finished";

    public static Season Start(int leagueId, IReadOnlyList<int> teams, int difficulty, JsonNode? sponsor, DateTimeOffset now) => new()
    {
        LeagueId = leagueId,
        DifficultySelect = difficulty,
        Sponsor = sponsor,
        LastStatus = "opening",
        OpeningDay = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).ToUnixTimeMilliseconds(),
        SponsorOffice = new(new("started")),
        League = new() { Teams = [.. teams], MaxRound = 2 * (teams.Count - 1) - 1, Statistics = LeagueTable.Rank(teams, [], null) },
    };

    /// <summary>Plays a round: the manager's match ends as he played it, the others are made up from the teams' strength.</summary>
    /// <param name="mine">Null when his team has no match in this round.</param>
    /// <returns>The round's results; one already played stays as it is.</returns>
    public IReadOnlyList<LeagueResult> Play(int round, int me, Goals? mine, Func<int, double> strength, PyRandom random)
    {
        var league = League!;
        if (league.MatchRecords.Exists(r => r.Round == round))
            return [.. league.MatchRecords.Where(r => r.Round == round)];
        var played = LeagueTable.Fixtures(league.Teams, round)
            .Select(f => new LeagueResult(round, f.Home, f.Away, mine is not null && (f.Home == me || f.Away == me) ? mine : Goals.Simulate(random, strength(f.Home), strength(f.Away)))).ToList();
        league.MatchRecords.AddRange(played);
        league.Statistics = LeagueTable.Rank(league.Teams, league.MatchRecords, league.Statistics);
        league.NextRound = round + 1;
        LastStatus = $"league:{round}";
        return played;
    }

    /// <summary>Adds a played match to the season's records of the players in it.</summary>
    public void Count(IEnumerable<(Card Card, PlayerReport Report)> players)
    {
        foreach (var (card, report) in players.Where(p => p.Report.Rating > 0)) // a substitute who stayed on the bench has none
        {
            if (!PlayerRecords.TryGetValue(card.Id, out var record))
                PlayerRecords[card.Id] = record = new() { Id = card.Id };
            record.Spid = card.Spid;
            record.Role = report.Role;
            record.Matches++;
            record.Ratings = PyMath.Round(record.Ratings + report.Rating, 2);
            record.Goals += report.Goals;
            record.Assists += report.Assists;
            record.Saves += report.Saves;
            record.Passes += report.Passes.Done;
            record.PassTries += report.Passes.Tried;
            record.Tackles += report.Tackles.Done;
        }
    }
}

public sealed record SponsorOffice(SeasonStatus Season);
/// <param name="Status">"started" and "finished" open the season's screen, anything else the one that starts it.</param>
public sealed record SeasonStatus(string Status);
public sealed record PendingMatch(string Id, int Round, int Home, int Away);
public sealed record Fixture(int Home, int Away);

public sealed record Goals(int Home, int Away)
{
    /// <summary>Goals as likely as the teams' ratings make them; the home team counts for 3 more.</summary>
    public static Goals Simulate(PyRandom random, double home, double away)
    {
        var gap = (home + 3 - away) / 10;
        return new(Poisson(Math.Max(0.3, 1.4 + 0.6 * gap)), Poisson(Math.Max(0.2, 1.1 - 0.6 * gap)));

        int Poisson(double mean)
        {
            var (limit, goals, chance) = (Math.Exp(-mean), 0, random.Random());
            for (; chance > limit; chance *= random.Random())
                goals++;
            return goals;
        }
    }
}

public sealed record LeagueResult(int Round, int Home, int Away, Goals Goals)
{
    public string Type => "league";
    public string MatchType => "league";
}

public sealed class LeagueTable
{
    public List<int> Teams { get; set; } = [];
    /// <summary>The last round; the first is 0.</summary>
    public int MaxRound { get; set; }
    public int NextRound { get; set; }
    public List<LeagueResult> MatchRecords { get; set; } = [];
    /// <summary>The table, by team.</summary>
    public Dictionary<int, Standing> Statistics { get; set; } = [];

    /// <summary>
    /// A round as the client's calendar has it (LeagueCupProxy.createSchedule): the first team stays, the
    /// others go round; the second half swaps home and away. With an odd number of teams one has no match.
    /// </summary>
    public static IEnumerable<Fixture> Fixtures(IReadOnlyList<int> teams, int round)
    {
        var size = teams.Count + teams.Count % 2;
        var (half, turn) = Math.DivRem(round, size - 1);
        for (var k = 0; k < size / 2; k++)
        {
            if (At(k) is not { } a || At(size - 1 - k) is not { } b)
                continue;
            var swapped = half % 2 == 1 ^ (k == 0 && turn % 4 > 1);
            yield return swapped ? new(b, a) : new(a, b);
        }

        int? At(int i) => (i == 0 ? 0 : (i - 1 + turn) % (size - 1) + 1) is var at && at < teams.Count ? teams[at] : null;
    }

    /// <param name="before">The table of the round before, for the arrows up and down.</param>
    public static Dictionary<int, Standing> Rank(IReadOnlyList<int> teams, IEnumerable<LeagueResult> results, IReadOnlyDictionary<int, Standing>? before)
    {
        var table = teams.ToDictionary(t => t, _ => new Standing());
        foreach (var r in results)
        {
            table[r.Home].Count(r.Goals.Home, r.Goals.Away);
            table[r.Away].Count(r.Goals.Away, r.Goals.Home);
            table[r.Away].AwayGoals += r.Goals.Away;
        }
        var rank = 0;
        foreach (var (_, team) in table.OrderByDescending(t => t.Value.Point).ThenByDescending(t => t.Value.Goals - t.Value.GoalsConceded)
                     .ThenByDescending(t => t.Value.Goals).ThenByDescending(t => t.Value.AwayGoals))
            team.Rank = ++rank;
        foreach (var (id, team) in table)
        {
            var last = before?.GetValueOrDefault(id) ?? team;
            team.Before = new(last.Rank, last.Point);
        }
        return table;
    }
}

public sealed class Standing
{
    public int Wins { get; set; }
    public int Draws { get; set; }
    public int Losses { get; set; }
    public int Goals { get; set; }
    public int GoalsConceded { get; set; }
    public int AwayGoals { get; set; }
    public int Point { get; set; }
    public int Rank { get; set; }
    public Place? Before { get; set; }

    internal void Count(int goals, int conceded)
    {
        Goals += goals;
        GoalsConceded += conceded;
        if (goals > conceded)
            (Wins, Point) = (Wins + 1, Point + 3);
        else if (goals == conceded)
            (Draws, Point) = (Draws + 1, Point + 1);
        else
            Losses++;
    }
}

public sealed record Place(int Rank, int Point);

/// <summary>A card's season. Ratings is the sum of its matches' ratings.</summary>
public sealed class PlayerRecord
{
    public required string Id { get; init; }
    public int Spid { get; set; }
    /// <summary>The position he played last.</summary>
    public int Role { get; set; }
    public int Matches { get; set; }
    public double Ratings { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Passes { get; set; }
    public int PassTries { get; set; }
    public int Tackles { get; set; }
    public int Saves { get; set; }

    [JsonIgnore] public double Average => Matches == 0 ? 0 : PyMath.Round(Ratings / Matches, 1);
}
