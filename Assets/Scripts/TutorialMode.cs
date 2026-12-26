using UnityEngine;

/// <summary>
/// Shared runtime flag indicating whether the player is currently in the Main Menu
/// Tutorial Mode. When active, <see cref="DeadForestController"/>, <see cref="EndlessRunner"/>,
/// and <see cref="GameSaveData"/> auto-saves are suppressed so Tutorial Mode runs cleanly
/// in the forest training clearing without altering any story progress.
/// </summary>
public static class TutorialMode
{
    public const string TutorialSceneName = "DeadForest";
    public const string MainMenuSceneName = "KingdomTown";

    /// <summary>True while the active session is running Tutorial Mode.</summary>
    public static bool Active { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Active = false;
    }
}
