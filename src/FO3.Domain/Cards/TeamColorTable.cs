using static FO3.Domain.Cards.Stat;

namespace FO3.Domain.Cards;

/// <summary>
/// The team colors: which there are, what they give and which cards count. The client keeps only
/// their names and one line about each (LANGUAGESTRING TEAMCOLOR_ATTRIBUTES_TEAM and TOOLTIP);
/// player lists and boosts were server data and are ours. Descriptions are shown as sent.
/// </summary>
internal static class TeamColorTable
{
    public const int AnyClub = 17, AnyNation = 131, Season = 50000, WorldCup2018 = 60000;

    public static readonly BoostGroup[] ClubGroups = [Tier(4, 5, 1), Tier(6, 7, 2), Tier(8, 9, 3), Tier(10, 11, 4)];
    public static readonly BoostGroup[] Groups = [Tier(5, 6, 1), Tier(7, 8, 2), Tier(9, 11, 3)];

    /// <summary>Colors of upgraded cards: (id, grade, name, tiers).</summary>
    public static readonly (int Id, int Grade, string Name, BoostGroup[] Groups)[] Upgrades =
    [
        (10002, 2, "TEAMCOLOR_ATTRIBUTES_EVOLVE24", Groups),
        (10005, 5, "TEAMCOLOR_ATTRIBUTES_EVOLVE10011", [Tier(5, 6, 2), Tier(7, 8, 3), Tier(9, 11, 4)]),
        (10008, 8, "TEAMCOLOR_ATTRIBUTES_EVOLVE810", [Tier(5, 6, 3), Tier(7, 8, 4), Tier(9, 11, 5)]),
        // a whole eleven of +3 or more: one point more than the color of five to eleven of them
        .. new[] { (3, 4), (4, 4), (5, 5), (6, 5), (7, 5), (8, 6), (9, 6), (10, 7) }
            .Select(u => (10100 + u.Item1, u.Item1, $"TEAMCOLOR_ATTRIBUTES_EVOLVE{u.Item1}", new[] { Tier(11, 11, u.Item2) })),
    ];

    /// <summary>(id, club, boost): a player counts for his club and his former ones.</summary>
    public static readonly (int Id, int Club, (string Line, string Stat, int Amount) Boost)[] Clubs =
    [
        (1, 243, ("fw", "sprintspeed", 2)), (2, 241, ("mf", "agility", 3)), (3, 9, ("fw", "balance", 1)), (4, 10, ("fw", "longpassing", 2)),
        (5, 11, ("fw", "reactions", 2)), (6, 1, ("mf", "stamina", 2)), (7, 5, ("mf", "dribbling", 1)), (8, 18, ("mf", "acceleration", 2)),
        (9, 22, ("mf", "positioning", 2)), (10, 32, ("fw", "sprintspeed", 8)), (11, 21, ("mf", "finishing", 2)), (12, 47, ("fw", "positioning", 1)),
        (13, 45, ("df", "stamina", 2)), (14, 44, ("fw", "dribbling", 1)), (15, 73, ("fw", "ballcontrol", 2)), (16, 982, ("mf", "stamina", 12)),
        (43, 240, ("", "ovr", 1)), (44, 52, ("", "ovr", 1)), (45, 236, ("", "ballcontrol", 3)), (46, 69, ("", "stamina", 2)),
        (47, 110374, ("", "positioning", 3)), (48, 48, ("", "dribbling", 2)), (146, 981, ("", "ovr", 1)), (885, 110955, ("", "headingaccuracy", 4)),
        (20054, 112172, ("", "ovr", 1)), (20059, 72, ("", "ovr", 1)), (20060, 1477, ("", "ovr", 1)),
    ];

    public static readonly (int Id, int Nation, (string Line, string Stat, int Amount) Boost)[] Nations =
    [
        (101, 45, ("mf", "ballcontrol", 2)), (102, 21, ("fw", "positioning", 3)), (103, 54, ("fw", "dribbling", 2)),
        (104, 38, ("fw", "dribbling", 2)), (105, 52, ("fw", "balance", 2)), (106, 60, ("fw", "agility", 2)), (107, 56, ("mf", "shotpower", 3)),
        (108, 27, ("mf", "shortpassing", 3)), (109, 14, ("mf", "stamina", 1)), (110, 7, ("mf", "ballcontrol", 2)), (111, 95, ("fw", "jumping", 2)),
        (112, 34, ("fw", "reactions", 1)), (113, 18, ("fw", "positioning", 2)), (114, 10, ("fw", "headingaccuracy", 2)),
        (115, 40, ("fw", "ballcontrol", 2)), (116, 83, ("fw", "reactions", 2)), (117, 108, ("mf", "reactions", 2)),
        (118, 117, ("mf", "shortpassing", 2)), (119, 167, ("mf", "aggression", 2)), (120, 163, ("mf", "shortpassing", 2)),
        (121, 195, ("fw", "positioning", 2)), (122, 55, ("fw", "sprintspeed", 2)), (123, 49, ("fw", "finishing", 1)),
        (124, 50, ("fw", "reactions", 2)), (125, 46, ("fw", "shotpower", 2)), (126, 13, ("fw", "headingaccuracy", 2)),
        (127, 51, ("fw", "jumping", 2)), (128, 103, ("fw", "acceleration", 2)), (129, 133, ("fw", "sprintspeed", 1)),
        (130, 12, ("fw", "positioning", 2)),
    ];

    /// <summary>(label, the seasons' codes: a card's spid / 1,000,000).</summary>
    public static readonly (string Label, int[] Codes)[] Seasons =
    [
        ("07", [7]), ("06", [6]), ("06U", [63]), ("06WC", [65]), ("08", [8]), ("08E", [67]), ("09", [9]), ("10", [10]), ("10U", [69]),
        ("10WC", [47]), ("11", [11]), ("14", [14]), ("14WC", [77]), ("14T", [53]), ("15", [15]), ("16", [16]), ("17", [88]), ("16EC", [35]),
        ("16TH", [45]), ("WB", [91]), ("WL", [93]), ("UB", [28]), ("UL", [30]), ("EL", [27]), ("LP", [23]), ("CP", [22]), ("CC", [24]),
        ("17TH", [44]), ("TCO92", [49]), ("MUA", [55]), ("ML", [71]), ("TL", [51]), ("VL", [61]), ("CL", [89]), ("KL02", [95]), ("CEL", [31, 33]),
        ("U23", [29]), ("KXI", [97]), ("MUL", [48]), ("VS", [73]), ("26 LIVE", [300]), ("25 LIVE", [325]), ("WC18", [78]),
    ];

    /// <summary>The seasons the client has a name of its own for; one it has no text for is shown as given.</summary>
    public static readonly Dictionary<int, (string Name, (string Line, string Stat, int Amount) Boost)> SeasonNames = new()
    {
        [91] = ("TEAMCOLOR_ATTRIBUTES_TEAM18", ("", "ovr", 5)), [93] = ("TEAMCOLOR_ATTRIBUTES_TEAM100", ("", "ovr", 3)),
        [95] = ("TEAMCOLOR_ATTRIBUTES_TEAM19", ("", "ovr", 3)), [77] = ("TEAMCOLOR_ATTRIBUTES_TEAM42", ("", "reactions", 1)),
        [65] = ("TEAMCOLOR_ATTRIBUTES_TEAM140", ("", "ovr", 3)), [53] = ("TEAMCOLOR_ATTRIBUTES_TEAM141", ("", "ovr", 3)),
        [47] = ("TEAMCOLOR_ATTRIBUTES_TEAM142", ("", "ovr", 3)), [63] = ("TEAMCOLOR_ATTRIBUTES_TEAM143", ("", "ovr", 3)),
        [69] = ("TEAMCOLOR_ATTRIBUTES_TEAM137", ("", "ovr", 3)), [67] = ("TEAMCOLOR_ATTRIBUTES_TEAM138", ("", "ovr", 3)),
        [35] = ("TEAMCOLOR_ATTRIBUTES_TEAM145", ("", "ovr", 3)), [27] = ("TEAMCOLOR_ATTRIBUTES_TEAM20044", ("", "ovr", 3)),
        [78] = ("2018 WC All-Star", ("", "reactions", 1)),
    };

    private static readonly (int Id, int Nation, (string, string, int) Boost)[] Nations2014 =
    [
        (20, 45, ("", "ovr", 2)), (21, 21, ("", "ovr", 3)), (22, 54, ("", "ballcontrol", 2)), (23, 38, ("", "positioning", 2)),
        (24, 52, ("", "dribbling", 2)), (25, 60, ("fw", "longshots", 3)), (26, 56, ("", "strength", 1)), (27, 27, ("", "agility", 2)),
        (28, 14, ("", "longpassing", 2)), (29, 7, ("", "shortpassing", 2)), (30, 95, ("mf", "stamina", 2)), (31, 34, ("", "ballcontrol", 2)),
        (32, 18, ("", "strength", 1)), (33, 10, ("fw", "acceleration", 2)), (34, 40, ("", "positioning", 2)), (35, 83, ("", "headingaccuracy", 2)),
        (36, 108, ("", "marking", 3)), (37, 117, ("", "reactions", 2)), (38, 167, ("", "reactions", 2)), (39, 163, ("", "shortpassing", 2)),
    ];

    private static readonly (int Nation, string Name)[] Nations2018 =
    [
        (45, "Spain"), (21, "Germany"), (54, "Brazil"), (38, "Portugal"), (52, "Argentina"), (60, "Uruguay"), (56, "Colombia"), (14, "England"),
        (7, "Belgium"), (18, "Perancis"), (10, "Kroasia"), (40, "Russia"), (83, "Mexico"), (167, "Korea Selatan"), (163, "Japan"), (13, "Denmark"),
        (37, "Poland"), (47, "Switzerland"), (46, "Sweden"), (129, "Morocco"), (24, "Iceland"), (136, "Senegal"), (51, "Serbia"), (111, "Egypt"),
        (72, "Costa Rica"), (133, "Nigeria"), (161, "Iran"), (59, "Peru"), (145, "Tunisia"), (195, "Australia"), (183, "Saudi Arabia"),
        (87, "Panama"),
    ];

    private static readonly (int Id, int Nation)[] Best50 =
        [(20007, 21), (20008, 45), (20009, 18), (20010, 27), (20011, 14), (20012, 54), (20013, 52), (20014, 7), (20015, 38), (20016, 56), (20017, 60)];
    private static readonly (int Id, int Nation)[] Euro2016 =
        [(20018, 21), (20019, 45), (20020, 18), (20021, 27), (20022, 14), (20023, 54), (20024, 52), (20025, 7), (20026, 38), (20027, 56)];
    private static readonly (int Id, int Club, (string, string, int) Boost)[] Season2010 =
        [(133, 241, ("fw", "positioning", 5)), (134, 47, ("fw", "sprintspeed", 5)), (135, 22, ("mf", "aggression", 5)), (136, 240, ("mf", "vision", 5))];

    private static readonly int[] Years = [6, 7, 8, 9, 10, 11, 14, 15, 16, 88];
    private static readonly int[] Legends = [93, 30, 27, 71, 51, 61, 89, 48, 55, 49]; // WL UL EL ML TL VL CL MUL MUA TCO92
    private static readonly (string, string, int) Ovr3 = ("", "ovr", 3);

    /// <summary>A named color of certain cards; Best: only that many of the Market's best of them.</summary>
    public sealed record Special(int Id, string Name, string Description, (string Line, string Stat, int Amount) Boost,
        Func<CardCatalog, CardInfo, bool> Counts, int? Best = null)
    {
        public Special(int id, string description, (string, string, int) boost, Func<CardCatalog, CardInfo, bool> counts, int? best = null)
            : this(id, $"TEAMCOLOR_ATTRIBUTES_TEAM{id}", description, boost, counts, best) { }
    }

    public static readonly Special[] Specials =
    [
        .. Nations2014.Select(n => new Special(n.Id, "Pemain 14 WC dari negara ini", n.Boost, (_, c) => c.Season == 77 && c.Nationality == n.Nation)),
        .. Nations2018.Select(n => new Special(WorldCup2018 + n.Nation, $"18 WC {n.Name}", "Pemain WC18 dari negara ini", Ovr3,
            (_, c) => c.Season == 78 && c.Nationality == n.Nation)),
        .. Best50.Select(n => new Special(n.Id, "50 kartu terbaik negara ini", Ovr3, (_, c) => c.Nationality == n.Nation, 50)),
        .. Euro2016.Select(n => new Special(n.Id, "Pemain EC / Copa dari negara ini", Ovr3, (_, c) => c.Season is 35 or 24 && c.Nationality == n.Nation)),
        .. Season2010.Select(n => new Special(n.Id, "Pemain season '10 klub ini", n.Boost, (all, c) => c.Season == 10 && all.PlaysOrPlayedAt(c, n.Club))),
        new(132, "Pemain season spesial (bukan tahunan, bukan legenda)", ("", "ovr", 2), (_, c) => IsSpecial(c)),
        new(139, "Juara liga 2016/17 (season '17)", Ovr3, (_, c) => c.Season == 88 && c.ClubId is 5 or 243 or 21 or 45 or 69),
        new(41, "30 kartu terbaik", ("", "shortpassing", 2), (_, _) => true, 30),
        new(2014, "Kartu OVR 85 ke atas", ("", "ovr", 4), (_, c) => c.Rating >= 85),
        new(886, "Pemain legenda dari China", Ovr3, (_, c) => c.Nationality == 155 && IsLegend(c)),
        new(20002, "Messi, Suarez, Neymar", Ovr3, Players(158023, 176580, 190871)),
        new(20003, "Bale, Benzema, Cristiano Ronaldo", Ovr3, Players(173731, 165153, 20801)),
        new(3059, "Messi dan Cristiano Ronaldo", Ovr3, Players(158023, 20801)),
        new(3060, "Ramos, Pepe, Marcelo, Carvajal, Varane, Navas", Ovr3, Players(155862, 120533, 176676, 204963, 201535, 193041)),
        new(3058, "Leicester City juara 2015/16", Ovr3,
            Players(208830, 204485, 215914, 186132, 136113, 137785, 163587, 183130, 194365, 169600, 139313)),
        new(3064, "Pemain AC Milan dan Inter", Ovr3, (all, c) => all.PlaysOrPlayedAt(c, 47) || all.PlaysOrPlayedAt(c, 44)),
        new(34024, "TEAMCOLOR_ATTRIBUTES_EVOLVE34024", "Pemain AC Milan (rossoneri)", Ovr3, (all, c) => all.PlaysOrPlayedAt(c, 47)),
        new(20030, "Arsenal 2003/04 tak terkalahkan", Ovr3, Players(805, 388, 119152, 34079, 6975, 1419, 1605, 4000, 1625, 140526, 111093)),
        new(20031, "Shevchenko dan Kaka", Ovr3, Players(13128, 138449)),
        new(20032, "Terry, Lampard, Drogba, Cech", Ovr3, Players(13732, 5471, 31432, 48940)),
        new(20033, "Figo, Ronaldo, Beckham, Raul, Roberto Carlos, Casillas", Ovr3, Players(5589, 37576, 250, 45661, 1040, 5479)),
        new(20028, "Pemain season '17", Ovr3, (_, c) => c.Season == 88),
        new(20029, "Pemain season apa saja", ("", "ovr", 1), (_, _) => true),
        new(20043, "Pemain season legenda", ("", "ovr", 4), (_, c) => IsLegend(c)),
        new(40001, "50 kartu terbaik", Ovr3, (_, _) => true, 50),
        new(40002, "100 kartu terbaik", Ovr3, (_, _) => true, 100),
        new(40003, "100 kartu terbaik season spesial", Ovr3, (_, c) => IsSpecial(c), 100),
        new(40004, "100 kartu terbaik season '17", Ovr3, (_, c) => c.Season == 88, 100),
        new(40005, "100 kartu terbaik season legenda", Ovr3, (_, c) => IsLegend(c), 100),
        new(20063, "Pemain Brasil skill 4 bintang ke atas", ("", "ballcontrol", 5), (_, c) => c.Nationality == 54 && c.SkillMoves >= 3),
        new(20064, "Short pass dan vision 85 ke atas", ("", "shortpassing", 5), (_, c) => c[ShortPassing] >= 85 && c[Vision] >= 85),
        new(20065, "Pemain Real Madrid dan Barcelona", ("", "dribbling", 5), (all, c) => all.PlaysOrPlayedAt(c, 243) || all.PlaysOrPlayedAt(c, 241)),
        new(20066, "Tackle 85 ke atas", ("", "aggression", 5), (_, c) => c[StandingTackle] >= 85),
        new(20067, "Work rate menyerang dan bertahan tinggi", ("", "positioning", 5), (_, c) => c.AttackingWorkRate == 2 && c.DefensiveWorkRate == 2),
        new(20068, "Bek tinggi 188 cm ke atas", ("", "strength", 5), (_, c) => c.Height >= 188 && c.Position is >= 1 and <= 8),
        new(20069, "Lahir 1995 ke atas", ("", "longshots", 5), (_, c) => c.BirthYear >= 1995),
        new(20070, "Heading 85 ke atas", ("", "strength", 5), (_, c) => c[HeadingAccuracy] >= 85),
        new(20071, "Reputasi internasional 4 bintang ke atas", ("", "ovr", 4), (_, c) => c.Reputation >= 4),
    ];

    private static Func<CardCatalog, CardInfo, bool> Players(params int[] ids) => (_, c) => ids.Contains(c.PlayerId);
    private static bool IsLegend(CardInfo c) => Legends.Contains(c.Season);
    private static bool IsSpecial(CardInfo c) => c.Season > 0 && !Years.Contains(c.Season) && !IsLegend(c);
    private static BoostGroup Tier(int from, int to, int amount) => new(from, to, [new Boost("ovr", amount)]);
}
