using System;

/// <summary>
/// Central configuration for ForgottenKingInfinite's Unity Gaming Services (UGS) Leaderboards.
/// </summary>
public static class LeaderboardConfig
{
    /// <summary>UGS environment name targeted by runtime builds (default: production).</summary>
    public const string EnvironmentName = "production";

    /// <summary>
    /// When true, each of the 3 difficulty tiers submits to and queries its own UGS Leaderboard ID.
    /// Set to false to route all runs to the single <see cref="LeaderboardIdCombined"/> board
    /// (<c>fk_endless_rounds</c>) with per-row difficulty badges.
    /// </summary>
    public static readonly bool UsePerDifficultyBoards = false;

    public const string LeaderboardIdNormal    = "fk_endless_normal";
    public const string LeaderboardIdHard      = "fk_endless_hard";
    public const string LeaderboardIdExtraHard = "fk_endless_extrahard";
    public const string LeaderboardIdCombined  = "fk_endless_rounds";

    /// <summary>Number of top entries fetched per board page.</summary>
    public const int TopEntriesLimit = 15;

    /// <summary>Minimum seconds between automatic background refreshes of the same board.</summary>
    public const float FetchCooldownSeconds = 10f;

    /// <summary>Default player name stem assigned on first anonymous sign-in before customization.</summary>
    public const string DefaultPlayerNameStem = "Wanderer";

    /// <summary>
    /// Fractional scale used to encode kills as a tiebreaker below the integer round score:
    /// <c>score = round + min(kills, 99999) / 100000.0</c>.
    /// </summary>
    public const double KillTiebreakerScale = 100000.0;
    public const int MaxEncodedKills = 99999;

    public static string GetLeaderboardId(EnemyDifficultyTier tier)
    {
        if (!UsePerDifficultyBoards) return LeaderboardIdCombined;
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return LeaderboardIdHard;
            case EnemyDifficultyTier.ExtraHard: return LeaderboardIdExtraHard;
            default:                            return LeaderboardIdNormal;
        }
    }

    /// <summary>
    /// Encodes a run's highest round and total kills into a single UGS <c>double</c> score
    /// so higher rounds always rank first and higher kills break ties on equal rounds.
    /// </summary>
    public static double EncodeScore(int roundReached, int totalKills)
    {
        int safeRound = Math.Max(1, roundReached);
        int safeKills = Math.Max(0, Math.Min(totalKills, MaxEncodedKills));
        return safeRound + (safeKills / KillTiebreakerScale);
    }

    /// <summary>Extracts the integer round number from an encoded UGS score.</summary>
    public static int DecodeRound(double score)
    {
        if (double.IsNaN(score) || double.IsInfinity(score) || score < 1.0)
            return 1;
        return Math.Max(1, (int)Math.Floor(score + 1e-9));
    }

    /// <summary>Extracts the tiebreaker kill count from an encoded UGS score (fallback if metadata is absent).</summary>
    public static int DecodeTiebreakerKills(double score)
    {
        if (double.IsNaN(score) || double.IsInfinity(score) || score < 0.0)
            return 0;
        double whole = Math.Floor(score + 1e-9);
        double frac = Math.Max(0.0, score - whole);
        return Math.Max(0, (int)Math.Round(frac * KillTiebreakerScale));
    }
}
