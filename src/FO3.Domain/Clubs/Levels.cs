namespace FO3.Domain.Clubs;

/// <summary>Levels of players (each one adds 1 to every attribute, in the client) and of managers.</summary>
/// <param name="Top">The last level.</param>
/// <param name="Need">The EXP that finishes a level: /static/db/EXPPLAYER and EXPCOACH.</param>
public sealed record Levels(int Top, Func<int, int> Need)
{
    public static Levels Player { get; } = new(23, level => 100 * level);
    public static Levels Manager { get; } = new(100, level => 500 + 100 * (level - 1));

    /// <summary>A level that exists.</summary>
    public int Shown(int level) => Math.Clamp(level, 1, Top);

    /// <summary>Level and EXP after gaining some; the last level keeps none.</summary>
    public (int Level, int Exp) Gain(int level, int exp, int gained)
    {
        exp += gained;
        while (level < Top && exp >= Need(level))
            exp -= Need(level++);
        return (level, level >= Top ? 0 : exp);
    }
}

/// <summary>EXP somebody got, with his level before and after.</summary>
public sealed record LevelGain(int Exp, (int Level, int Exp) Before, (int Level, int Exp) After);
