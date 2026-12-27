using UnityEngine;

/// <summary>
/// Thin adapter between the UGS Leaderboard system and <see cref="GameSettings.DifficultyTier"/>.
/// Maps the game's 3 discrete difficulty tiers (Normal, Hard, Extra Hard) to tab labels,
/// metadata keys, and UI badge colors.
/// </summary>
public static class LeaderboardDifficultyAdapter
{
    public static readonly EnemyDifficultyTier[] AllTiers =
    {
        EnemyDifficultyTier.Normal,
        EnemyDifficultyTier.Hard,
        EnemyDifficultyTier.ExtraHard
    };

    /// <summary>Returns the currently active difficulty tier from <see cref="GameSettings"/>.</summary>
    public static EnemyDifficultyTier GetCurrentTier() => GameSettings.DifficultyTier;

    /// <summary>Stable lowercase key stored in UGS score metadata.</summary>
    public static string GetDifficultyKey(EnemyDifficultyTier tier)
    {
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return "hard";
            case EnemyDifficultyTier.ExtraHard: return "extrahard";
            default:                            return "normal";
        }
    }

    /// <summary>Compact uppercase label for leaderboard tabs and row badges.</summary>
    public static string GetShortLabel(EnemyDifficultyTier tier)
    {
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return "HARD";
            case EnemyDifficultyTier.ExtraHard: return "EXTRA HARD";
            default:                            return "NORMAL";
        }
    }

    /// <summary>Accent color matching GameMenuUI's difficulty palette.</summary>
    public static Color GetBadgeColor(EnemyDifficultyTier tier)
    {
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return new Color(1.00f, 0.72f, 0.36f, 1f); // Amber
            case EnemyDifficultyTier.ExtraHard: return new Color(1.00f, 0.44f, 0.42f, 1f); // Crimson
            default:                            return new Color(0.90f, 0.76f, 0.42f, 1f); // Gold
        }
    }

    /// <summary>Parses a metadata integer back into a valid <see cref="EnemyDifficultyTier"/>.</summary>
    public static EnemyDifficultyTier FromInt(int raw)
    {
        switch (raw)
        {
            case (int)EnemyDifficultyTier.Hard:      return EnemyDifficultyTier.Hard;
            case (int)EnemyDifficultyTier.ExtraHard: return EnemyDifficultyTier.ExtraHard;
            default:                                 return EnemyDifficultyTier.Normal;
        }
    }
}
