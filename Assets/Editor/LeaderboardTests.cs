using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode unit tests for the UGS Leaderboard system:
/// 1. Score encoding &amp; decoding (round priority + kill-count tiebreaker).
/// 2. Player display name sanitization &amp; UGS #discriminator formatting.
/// 3. Metadata JSON round-trip parsing and fallback behavior.
/// 4. Difficulty tier to UGS Leaderboard ID mapping.
/// </summary>
public class LeaderboardTests
{
    [Test]
    public void EncodeScore_HigherRoundAlwaysBeatsHigherKillsOnLowerRound()
    {
        double lowerRoundHugeKills = LeaderboardConfig.EncodeScore(5, 99999);
        double higherRoundZeroKills = LeaderboardConfig.EncodeScore(6, 0);

        Assert.Greater(higherRoundZeroKills, lowerRoundHugeKills);
        Assert.AreEqual(5, LeaderboardConfig.DecodeRound(lowerRoundHugeKills));
        Assert.AreEqual(6, LeaderboardConfig.DecodeRound(higherRoundZeroKills));
    }

    [Test]
    public void EncodeScore_MoreKillsBreaksTiesOnEqualRound()
    {
        double r12LowKills = LeaderboardConfig.EncodeScore(12, 40);
        double r12HighKills = LeaderboardConfig.EncodeScore(12, 95);

        Assert.Greater(r12HighKills, r12LowKills);
        Assert.AreEqual(12, LeaderboardConfig.DecodeRound(r12LowKills));
        Assert.AreEqual(12, LeaderboardConfig.DecodeRound(r12HighKills));
        Assert.AreEqual(40, LeaderboardConfig.DecodeTiebreakerKills(r12LowKills));
        Assert.AreEqual(95, LeaderboardConfig.DecodeTiebreakerKills(r12HighKills));
    }

    [Test]
    public void SanitizePlayerName_HandlesSpacesSymbolsLengthAndEmpty()
    {
        string clean = UgsLeaderboardService.SanitizePlayerName("  Shadow King!  ", out string err);
        Assert.IsNull(err);
        Assert.AreEqual("Shadow_King", clean);

        string longName = UgsLeaderboardService.SanitizePlayerName("ThisNameIsMuchLongerThanEighteenChars", out err);
        Assert.IsNull(err);
        Assert.AreEqual(18, longName.Length);

        string empty = UgsLeaderboardService.SanitizePlayerName("   ", out err);
        Assert.IsNull(empty);
        Assert.IsNotEmpty(err);

        string tooShort = UgsLeaderboardService.SanitizePlayerName("A", out err);
        Assert.IsNull(tooShort);
        Assert.IsNotEmpty(err);
    }

    [Test]
    public void FormatDisplayName_StripsUgsDiscriminatorHash()
    {
        Assert.AreEqual("ShadowKing", UgsLeaderboardService.FormatDisplayName("ShadowKing#4821"));
        Assert.AreEqual("Knight", UgsLeaderboardService.FormatDisplayName("Knight"));
        Assert.AreEqual(LeaderboardConfig.DefaultPlayerNameStem, UgsLeaderboardService.FormatDisplayName(""));
    }

    [Test]
    public void ParseMetadata_ReadsJsonAndFallsBackCleanly()
    {
        var meta = new LeaderboardScoreMetadata
        {
            kills = 123,
            difficulty = (int)EnemyDifficultyTier.ExtraHard,
            diffLabel = "EXTRA HARD"
        };
        string json = JsonUtility.ToJson(meta);
        double encoded = LeaderboardConfig.EncodeScore(9, 123);

        UgsLeaderboardService.ParseMetadata(json, encoded, EnemyDifficultyTier.Normal, out int kills, out EnemyDifficultyTier diff);
        Assert.AreEqual(123, kills);
        Assert.AreEqual(EnemyDifficultyTier.ExtraHard, diff);

        // Missing metadata should fall back to tiebreaker kills & board tier
        UgsLeaderboardService.ParseMetadata(null, LeaderboardConfig.EncodeScore(7, 55), EnemyDifficultyTier.Hard, out int fbKills, out EnemyDifficultyTier fbDiff);
        Assert.AreEqual(55, fbKills);
        Assert.AreEqual(EnemyDifficultyTier.Hard, fbDiff);
    }

    [Test]
    public void LeaderboardIds_TargetProductionCombinedBoard()
    {
        Assert.AreEqual("production", LeaderboardConfig.EnvironmentName);
        Assert.AreEqual("fk_endless_rounds", LeaderboardConfig.GetLeaderboardId(EnemyDifficultyTier.Normal));
        Assert.AreEqual("fk_endless_rounds", LeaderboardConfig.GetLeaderboardId(EnemyDifficultyTier.Hard));
        Assert.AreEqual("fk_endless_rounds", LeaderboardConfig.GetLeaderboardId(EnemyDifficultyTier.ExtraHard));
    }
}
