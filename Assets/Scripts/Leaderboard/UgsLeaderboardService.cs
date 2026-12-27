using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

/// <summary>
/// Flat JSON-serializable metadata attached to each UGS leaderboard score entry.
/// Kept compact (well under UGS's 1 KB limit) and compatible with <see cref="JsonUtility"/> on WebGL IL2CPP.
/// </summary>
[Serializable]
public struct LeaderboardScoreMetadata
{
    public int kills;
    public int difficulty;
    public string diffLabel;
}

/// <summary>Normalized row model rendered by <see cref="LeaderboardPanelUI"/>.</summary>
public struct LeaderboardRowData
{
    public int Rank;                 // 1-based rank for display
    public string PlayerId;
    public string FullPlayerName;    // e.g. "ShadowKing#4821"
    public string DisplayName;       // e.g. "ShadowKing"
    public int Round;
    public int Kills;
    public EnemyDifficultyTier Difficulty;
    public bool IsLocalPlayer;
}

/// <summary>Cached result of fetching a difficulty leaderboard.</summary>
public sealed class LeaderboardSnapshot
{
    public EnemyDifficultyTier Tier;
    public string LeaderboardId;
    public readonly List<LeaderboardRowData> TopEntries = new List<LeaderboardRowData>();
    public LeaderboardRowData? LocalPlayerEntry;
    public int TotalPlayers;
    public float FetchedAtUnscaledTime;
    public string ErrorMessage;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
}

public struct ScoreSubmitResult
{
    public bool Success;
    public int Rank;
    public int Round;
    public int Kills;
    public EnemyDifficultyTier Tier;
    public string ErrorMessage;
}

public struct NameUpdateResult
{
    public bool Success;
    public string FullPlayerName;
    public string DisplayName;
    public string ErrorMessage;
}

/// <summary>
/// Self-bootstrapping <c>DontDestroyOnLoad</c> service wrapping Unity Gaming Services
/// Authentication (Anonymous + Player Name) and Leaderboards for WebGL and standalone builds.
/// </summary>
public class UgsLeaderboardService : MonoBehaviour
{
    public static UgsLeaderboardService Instance { get; private set; }

    public static event Action<EnemyDifficultyTier> OnLeaderboardUpdated;
    public static event Action<string> OnPlayerNameChanged;

    Task<bool> initTask;
    bool isReady;
    string lastInitError;
    string cachedFullPlayerName;

    readonly Dictionary<EnemyDifficultyTier, LeaderboardSnapshot> boardCache =
        new Dictionary<EnemyDifficultyTier, LeaderboardSnapshot>();

    readonly Dictionary<EnemyDifficultyTier, double> sessionBestSubmitted =
        new Dictionary<EnemyDifficultyTier, double>();

    public bool IsReady => isReady;
    public string LastInitError => lastInitError;
    public string LocalPlayerId =>
        isReady && AuthenticationService.Instance.IsSignedIn
            ? AuthenticationService.Instance.PlayerId
            : string.Empty;

    public string LocalFullPlayerName =>
        !string.IsNullOrEmpty(cachedFullPlayerName)
            ? cachedFullPlayerName
            : (isReady && AuthenticationService.Instance.IsSignedIn ? AuthenticationService.Instance.PlayerName : string.Empty);

    public string LocalDisplayName => FormatDisplayName(LocalFullPlayerName);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Instance = null;
        OnLeaderboardUpdated = null;
        OnPlayerNameChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        EnsureInstance();
    }

    public static UgsLeaderboardService EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = UnityEngine.Object.FindAnyObjectByType<UgsLeaderboardService>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        var go = new GameObject("UgsLeaderboardService");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<UgsLeaderboardService>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ==================== INITIALIZATION & AUTH ====================

    /// <summary>
    /// Initializes UGS and signs in anonymously. Safe to call repeatedly; concurrent calls
    /// share a single in-flight task, and failed attempts can be retried later.
    /// </summary>
    public Task<bool> EnsureInitializedAsync()
    {
        if (isReady && AuthenticationService.Instance.IsSignedIn)
            return Task.FromResult(true);

        if (initTask != null && !initTask.IsCompleted)
            return initTask;

        initTask = InitializeInternalAsync();
        return initTask;
    }

    async Task<bool> InitializeInternalAsync()
    {
        lastInitError = null;
        try
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions()
                    .SetEnvironmentName(LeaderboardConfig.EnvironmentName);
                await UnityServices.InitializeAsync(options);
            }
            else
            {
                while (UnityServices.State == ServicesInitializationState.Initializing)
                    await Task.Yield();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            // Retrieve or establish the player's UGS display name.
            try
            {
                string existingName = await AuthenticationService.Instance.GetPlayerNameAsync();
                if (string.IsNullOrWhiteSpace(existingName))
                {
                    existingName = await AuthenticationService.Instance.UpdatePlayerNameAsync(
                        LeaderboardConfig.DefaultPlayerNameStem);
                }
                cachedFullPlayerName = existingName;
            }
            catch (Exception nameEx)
            {
                Debug.LogWarning($"[UGS Leaderboard] Could not fetch/init player name: {nameEx.Message}");
                cachedFullPlayerName = AuthenticationService.Instance.PlayerName;
            }

            isReady = true;
            OnPlayerNameChanged?.Invoke(LocalFullPlayerName);
            Debug.Log($"[UGS Leaderboard] Ready. PlayerId={AuthenticationService.Instance.PlayerId}, Name={LocalFullPlayerName}");
            return true;
        }
        catch (Exception ex)
        {
            isReady = false;
            lastInitError = FriendlyNetworkError(ex);
            Debug.LogWarning($"[UGS Leaderboard] Init/Auth failed: {ex.Message}");
            return false;
        }
    }

    // ==================== FETCHING ====================

    public bool TryGetCachedSnapshot(EnemyDifficultyTier tier, out LeaderboardSnapshot snapshot)
    {
        return boardCache.TryGetValue(tier, out snapshot) && snapshot != null && !snapshot.HasError;
    }

    /// <summary>Fetches top entries and the local player's rank for <paramref name="tier"/>.</summary>
    public async Task<LeaderboardSnapshot> FetchBoardAsync(EnemyDifficultyTier tier, bool forceRefresh = false)
    {
        string boardId = LeaderboardConfig.GetLeaderboardId(tier);

        if (!forceRefresh &&
            boardCache.TryGetValue(tier, out var cached) &&
            cached != null &&
            !cached.HasError &&
            (Time.unscaledTime - cached.FetchedAtUnscaledTime) < LeaderboardConfig.FetchCooldownSeconds)
        {
            return cached;
        }

        var snapshot = new LeaderboardSnapshot
        {
            Tier = tier,
            LeaderboardId = boardId,
            FetchedAtUnscaledTime = Time.unscaledTime
        };

        bool ready = await EnsureInitializedAsync();
        if (!ready)
        {
            snapshot.ErrorMessage = string.IsNullOrEmpty(lastInitError)
                ? "UNABLE TO CONNECT TO LEADERBOARD"
                : lastInitError;
            return snapshot;
        }

        try
        {
            var scoresOptions = new GetScoresOptions
            {
                Offset = 0,
                Limit = LeaderboardConfig.TopEntriesLimit,
                IncludeMetadata = true
            };

            LeaderboardScoresPage page = await LeaderboardsService.Instance.GetScoresAsync(boardId, scoresOptions);
            snapshot.TotalPlayers = page != null ? page.Total : 0;

            string localId = LocalPlayerId;
            if (page != null && page.Results != null)
            {
                for (int i = 0; i < page.Results.Count; i++)
                {
                    var row = ConvertEntry(page.Results[i], tier, localId);
                    snapshot.TopEntries.Add(row);
                    if (row.IsLocalPlayer)
                        snapshot.LocalPlayerEntry = row;
                }
            }

            // If local player wasn't in the top page, fetch their personal rank separately.
            if (!snapshot.LocalPlayerEntry.HasValue)
            {
                try
                {
                    var playerOptions = new GetPlayerScoreOptions { IncludeMetadata = true };
                    LeaderboardEntry selfEntry = await LeaderboardsService.Instance.GetPlayerScoreAsync(boardId, playerOptions);
                    if (selfEntry != null)
                        snapshot.LocalPlayerEntry = ConvertEntry(selfEntry, tier, localId);
                }
                catch (LeaderboardsException lbEx)
                {
                    // Expected when the player has not submitted a score to this board yet.
                    if (lbEx.Reason != LeaderboardsExceptionReason.EntryNotFound)
                        Debug.LogWarning($"[UGS Leaderboard] GetPlayerScoreAsync ({boardId}) warning: {lbEx.Reason} - {lbEx.Message}");
                }
            }

            snapshot.FetchedAtUnscaledTime = Time.unscaledTime;
            boardCache[tier] = snapshot;
            return snapshot;
        }
        catch (LeaderboardsException lbEx)
        {
            snapshot.ErrorMessage = FriendlyLeaderboardError(lbEx, boardId);
            Debug.LogWarning($"[UGS Leaderboard] FetchBoardAsync ({boardId}) failed: {lbEx.Reason} - {lbEx.Message}");
            return snapshot;
        }
        catch (Exception ex)
        {
            snapshot.ErrorMessage = FriendlyNetworkError(ex);
            Debug.LogWarning($"[UGS Leaderboard] FetchBoardAsync ({boardId}) failed: {ex.Message}");
            return snapshot;
        }
    }

    // ==================== SCORE SUBMISSION ====================

    /// <summary>
    /// Submits a run's round and kill count to UGS. Automatically skips Tutorial runs and
    /// avoids redundant network calls when <paramref name="forceSubmit"/> is false and the
    /// score does not beat what was already submitted this session.
    /// </summary>
    public async Task<ScoreSubmitResult> SubmitRunAsync(
        int roundReached,
        int totalKills,
        EnemyDifficultyTier tier,
        bool forceSubmit = false)
    {
        var result = new ScoreSubmitResult
        {
            Success = false,
            Round = Math.Max(1, roundReached),
            Kills = Math.Max(0, totalKills),
            Tier = tier
        };

        if (TutorialMode.Active || roundReached < 1)
            return result;

        double encodedScore = LeaderboardConfig.EncodeScore(result.Round, result.Kills);
        if (!forceSubmit &&
            sessionBestSubmitted.TryGetValue(tier, out double prevBest) &&
            encodedScore <= prevBest)
        {
            result.Success = true;
            return result;
        }

        bool ready = await EnsureInitializedAsync();
        if (!ready)
        {
            result.ErrorMessage = lastInitError ?? "OFFLINE";
            return result;
        }

        string boardId = LeaderboardConfig.GetLeaderboardId(tier);
        try
        {
            var meta = new LeaderboardScoreMetadata
            {
                kills = result.Kills,
                difficulty = (int)tier,
                diffLabel = LeaderboardDifficultyAdapter.GetShortLabel(tier)
            };

            var options = new AddPlayerScoreOptions
            {
                Metadata = meta
            };

            LeaderboardEntry entry = await LeaderboardsService.Instance.AddPlayerScoreAsync(boardId, encodedScore, options);
            if (!sessionBestSubmitted.TryGetValue(tier, out double curBest) || encodedScore > curBest)
                sessionBestSubmitted[tier] = encodedScore;

            boardCache.Clear();

            result.Success = true;
            result.Rank = entry != null ? entry.Rank + 1 : 0;
            OnLeaderboardUpdated?.Invoke(tier);
            return result;
        }
        catch (LeaderboardsException lbEx)
        {
            result.ErrorMessage = FriendlyLeaderboardError(lbEx, boardId);
            Debug.LogWarning($"[UGS Leaderboard] SubmitRunAsync ({boardId}) failed: {lbEx.Reason} - {lbEx.Message}");
            return result;
        }
        catch (Exception ex)
        {
            result.ErrorMessage = FriendlyNetworkError(ex);
            Debug.LogWarning($"[UGS Leaderboard] SubmitRunAsync ({boardId}) failed: {ex.Message}");
            return result;
        }
    }

    /// <summary>Fire-and-forget progress submission used on round clears so mid-run WebGL tab closes still record progress.</summary>
    public static async void SubmitRunProgressFireAndForget(int roundReached, int totalKills, EnemyDifficultyTier tier)
    {
        if (TutorialMode.Active || roundReached < 1) return;
        try
        {
            var svc = EnsureInstance();
            await svc.SubmitRunAsync(roundReached, totalKills, tier, forceSubmit: false);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[UGS Leaderboard] Background progress submit failed: {ex.Message}");
        }
    }

    // ==================== PLAYER DISPLAY NAME ====================

    public async Task<NameUpdateResult> UpdateDisplayNameAsync(string rawInput)
    {
        var res = new NameUpdateResult { Success = false };

        string sanitized = SanitizePlayerName(rawInput, out string validationError);
        if (string.IsNullOrEmpty(sanitized))
        {
            res.ErrorMessage = validationError;
            return res;
        }

        bool ready = await EnsureInitializedAsync();
        if (!ready)
        {
            res.ErrorMessage = lastInitError ?? "OFFLINE — TRY AGAIN";
            return res;
        }

        try
        {
            string updatedFull = await AuthenticationService.Instance.UpdatePlayerNameAsync(sanitized);
            cachedFullPlayerName = updatedFull;
            boardCache.Clear();

            res.Success = true;
            res.FullPlayerName = updatedFull;
            res.DisplayName = FormatDisplayName(updatedFull);

            OnPlayerNameChanged?.Invoke(updatedFull);
            return res;
        }
        catch (Exception ex)
        {
            res.ErrorMessage = FriendlyNetworkError(ex);
            Debug.LogWarning($"[UGS Leaderboard] UpdateDisplayNameAsync failed: {ex.Message}");
            return res;
        }
    }

    // ==================== PURE HELPERS (UNIT-TESTABLE) ====================

    /// <summary>
    /// Sanitizes user-entered player names to comply with UGS Authentication rules
    /// (no whitespace, 2–18 safe ASCII characters). Returns null with <paramref name="error"/> on failure.
    /// </summary>
    public static string SanitizePlayerName(string raw, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "NAME CANNOT BE EMPTY";
            return null;
        }

        string trimmed = raw.Trim();
        var sb = new StringBuilder(trimmed.Length);
        bool prevUnderscore = false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
            {
                sb.Append(c);
                prevUnderscore = c == '_';
            }
            else if (char.IsWhiteSpace(c))
            {
                if (sb.Length > 0 && !prevUnderscore)
                {
                    sb.Append('_');
                    prevUnderscore = true;
                }
            }
        }

        string cleaned = sb.ToString().Trim('_');
        if (cleaned.Length < 2)
        {
            error = "USE AT LEAST 2 LETTERS OR NUMBERS";
            return null;
        }

        if (cleaned.Length > 18)
            cleaned = cleaned.Substring(0, 18);

        return cleaned;
    }

    /// <summary>Strips the UGS <c>#1234</c> discriminator suffix for clean table presentation.</summary>
    public static string FormatDisplayName(string fullUgsName)
    {
        if (string.IsNullOrWhiteSpace(fullUgsName))
            return LeaderboardConfig.DefaultPlayerNameStem;

        int hashIdx = fullUgsName.LastIndexOf('#');
        if (hashIdx > 0)
            return fullUgsName.Substring(0, hashIdx);

        return fullUgsName;
    }

    /// <summary>Extracts kills and difficulty tier from UGS score metadata JSON with graceful fallbacks.</summary>
    public static void ParseMetadata(
        string rawMetadataJson,
        double rawScore,
        EnemyDifficultyTier boardTier,
        out int kills,
        out EnemyDifficultyTier difficulty)
    {
        kills = LeaderboardConfig.DecodeTiebreakerKills(rawScore);
        difficulty = boardTier;

        if (string.IsNullOrWhiteSpace(rawMetadataJson))
            return;

        try
        {
            var parsed = JsonUtility.FromJson<LeaderboardScoreMetadata>(rawMetadataJson);
            if (parsed.kills >= 0) kills = parsed.kills;
            difficulty = LeaderboardDifficultyAdapter.FromInt(parsed.difficulty);
        }
        catch
        {
            // Keep decoded fallbacks if metadata payload was absent or non-standard.
        }
    }

    static LeaderboardRowData ConvertEntry(LeaderboardEntry entry, EnemyDifficultyTier boardTier, string localPlayerId)
    {
        ParseMetadata(entry.Metadata, entry.Score, boardTier, out int kills, out EnemyDifficultyTier diff);
        string fullName = string.IsNullOrWhiteSpace(entry.PlayerName)
            ? LeaderboardConfig.DefaultPlayerNameStem
            : entry.PlayerName;

        return new LeaderboardRowData
        {
            Rank = entry.Rank + 1,
            PlayerId = entry.PlayerId ?? string.Empty,
            FullPlayerName = fullName,
            DisplayName = FormatDisplayName(fullName),
            Round = LeaderboardConfig.DecodeRound(entry.Score),
            Kills = kills,
            Difficulty = diff,
            IsLocalPlayer = !string.IsNullOrEmpty(localPlayerId) &&
                            string.Equals(entry.PlayerId, localPlayerId, StringComparison.Ordinal)
        };
    }

    static string FriendlyLeaderboardError(LeaderboardsException ex, string boardId)
    {
        if (ex.Reason == LeaderboardsExceptionReason.LeaderboardNotFound)
        {
            return $"BOARD '{boardId}' NOT CREATED IN UGS";
        }
        return "LEADERBOARD UNAVAILABLE — RETRY";
    }

    static string FriendlyNetworkError(Exception ex)
    {
        if (ex == null) return "UNABLE TO CONNECT";
        string msg = ex.Message ?? string.Empty;
        if (msg.IndexOf("network", StringComparison.OrdinalIgnoreCase) >= 0 ||
            msg.IndexOf("resolve", StringComparison.OrdinalIgnoreCase) >= 0 ||
            msg.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "OFFLINE — CHECK CONNECTION";
        }
        return "UNABLE TO REACH LEADERBOARD";
    }
}
