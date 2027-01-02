using System.Globalization;
using System.Text.Json;
using FO3.Domain;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;
using Microsoft.Data.Sqlite;

namespace FO3.Infrastructure.Catalog;

/// <summary>
/// Reads what the launcher took out of the client: fifadb.sqlite (cards, names, licences, player
/// history), formations.json, stadiums.json and stadiumnames.json (the last three may be missing:
/// the game then shows less, and still plays).
/// </summary>
public static class ClientFiles
{
    public const string Cards = "fifadb.sqlite", Formations = "formations.json", Stadiums = "stadiums.json", StadiumNames = "stadiumnames.json";

    public static IReadOnlyList<string> Names { get; } = [Cards, Formations, Stadiums, StadiumNames];

    private static readonly Stat[] Stats = Enum.GetValues<Stat>();

    /// <summary>The data in a folder, or null when the cards are not there.</summary>
    public static GameData? Read(string folder)
    {
        var database = Path.Combine(folder, Cards);
        return File.Exists(database) ? new(ReadCards(database), ReadFormations(folder), ReadStadiums(folder)) : null;
    }

    /// <summary>Throws when the file is not what its name says.</summary>
    internal static void Check(string name, string path)
    {
        switch (name)
        {
            case Cards: ReadCards(path); break;
            case Formations: _ = JsonSerializer.Deserialize<Formations>(File.ReadAllBytes(path), SaveJson.Options); break;
            case Stadiums: _ = JsonSerializer.Deserialize<StadiumFile>(File.ReadAllBytes(path), SaveJson.Options); break;
            case StadiumNames: _ = JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllBytes(path), SaveJson.Options); break;
        }
    }

    private static CardCatalog ReadCards(string path)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ConnectionString);
        db.Open();
        var names = Rows(db, "SELECT playerid, jersey FROM namestha", r => (Id: r.GetInt32(0), Jersey: r.IsDBNull(1) ? "" : r.GetString(1)))
            .ToDictionary(n => n.Id, n => n.Jersey);
        // the 3Sea client's licences are Thailand's
        var columns = string.Join(", ", Stats.Select(s => "p." + s.ToString().ToLowerInvariant()));
        var cards = Rows(db, $"""
            SELECT p.spid, p.playerid, p.teamid, p.nationalteamid, p.leagueid, p.nationality, p.preferredposition1, p.overallrating,
                   p.height, p.birthdate, p.skillmoves, p.internationalrep, p.attackingworkrate, p.defensiveworkrate,
                   coalesce(l.licensed, 0), coalesce(l.transferable, 0), {columns}
            FROM players p LEFT JOIN permth l ON l.spid = p.spid ORDER BY p.spid
            """, r => new CardInfo
        {
            Spid = r.GetInt32(0),
            PlayerId = r.GetInt32(1),
            ClubId = r.GetInt32(2),
            NationalTeamId = r.GetInt32(3),
            LeagueId = r.GetInt32(4),
            Nationality = r.GetInt32(5),
            Position = r.GetInt32(6),
            OverallRating = r.GetInt32(7),
            Height = r.GetInt32(8),
            BirthYear = DateTime.TryParse(r.GetString(9), CultureInfo.InvariantCulture, out var born) ? born.Year : 0, // "10/29/1970 12:00:00 AM"
            SkillMoves = r.GetInt32(10),
            Reputation = r.GetInt32(11),
            AttackingWorkRate = r.GetInt32(12),
            DefensiveWorkRate = r.GetInt32(13),
            Licensed = r.GetInt32(14) == 1,
            Transferable = r.GetInt32(15) == 1,
            JerseyName = names.GetValueOrDefault(r.GetInt32(1), ""),
            Stats = [.. Enumerable.Range(16, Stats.Length).Select(r.GetInt16)],
        });
        return new(cards, names.Keys.ToHashSet(), Rows(db, "SELECT playerid, teamid FROM playerhistory", r => (r.GetInt32(0), r.GetInt32(1))));
    }

    private static List<T> Rows<T>(SqliteConnection db, string sql, Func<SqliteDataReader, T> row)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
            rows.Add(row(reader));
        return rows;
    }

    private static Formations ReadFormations(string folder) => ReadJson<Formations>(folder, Formations) ?? Domain.Clubs.Formations.None;

    private sealed record StadiumFile(Dictionary<int, Stadium> Stadiums, Dictionary<int, int> Teams);

    private static Stadiums ReadStadiums(string folder) => ReadJson<StadiumFile>(folder, Stadiums) is { } file
        ? new(file.Stadiums, file.Teams, ReadJson<Dictionary<int, string>>(folder, StadiumNames) ?? []) : Domain.Clubs.Stadiums.None;

    private static T? ReadJson<T>(string folder, string name) where T : class
    {
        var path = Path.Combine(folder, name);
        return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), SaveJson.Options) : null;
    }
}
