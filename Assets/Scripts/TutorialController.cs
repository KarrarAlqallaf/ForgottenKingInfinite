using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Interactive 6-lesson Tutorial Mode controller that auto-bootstraps in the training
/// arena when <see cref="TutorialMode.Active"/> is true.
///
/// Teaches:
/// 1. Movement, Jumping &amp; Dashing
/// 2. Melee Combat
/// 3. Time Warp Teleportation (Slow Time + Blink Execution Strike)
/// 4. Power Absorption (Siphoning a fallen enemy's signature ability)
/// 5. Stolen Abilities &amp; Ability Wheel
/// 6. Practice Skirmish (Combining all mechanics)
/// </summary>
[DefaultExecutionOrder(35)]
public class TutorialController : MonoBehaviour
{
    public static TutorialController Instance { get; private set; }
    public static bool IsCompleteOverlayOpen => Instance != null && Instance.completeOverlayOpen;

    enum Lesson
    {
        Movement = 0,
        Combat = 1,
        TimeWarp = 2,
        Absorption = 3,
        StolenAbility = 4,
        Skirmish = 5,
        Complete = 6
    }

    const int TotalLessons = 6;
    static readonly Vector3 PlayerStartPos = new Vector3(-14f, 4.5f, 0f);

    static bool bootstrapHooked;

    // Scene references
    SpawnController spawner;
    PlayerController playerController;
    PlayerCombat playerCombat;
    TimeWarp playerWarp;
    ElementAbsorber playerAbsorber;
    PlayerAbilities playerAbilities;

    readonly List<Enemy> trackedEnemies = new List<Enemy>();

    // State
    Lesson currentLesson = Lesson.Movement;
    bool initialized;
    bool completeOverlayOpen;
    float lessonAdvanceDelay = -1f;
    float respawnCheckTimer;

    // Lesson 1 tracking
    float movedDistance;
    float lastPlayerX;
    bool didMove;
    bool didJump;
    bool didDash;

    // Lesson 2 tracking
    bool didDefeatCombatEnemy;

    // Lesson 3 tracking
    bool didEnterSlow;
    bool didTeleportStrike;
    bool prevWarpExecuting;

    // Lesson 4 tracking
    bool didAbsorbPower;

    // Lesson 5 tracking
    bool didOpenWheel;
    bool didUseStolenAbility;

    // Lesson 6 tracking
    int skirmishInitialCount;
    bool didFinishSkirmish;

    // UI
    Canvas tutorialCanvas;
    CanvasGroup hudCardGroup;
    Text stepHeaderText;
    Text titleText;
    Text instructionText;
    Text tipText;
    readonly Image[] stepPips = new Image[TotalLessons];
    readonly Text[] goalTexts = new Text[3];
    Button skipStepBtn;

    GameObject completeRoot;
    CanvasGroup completeGroup;
    Button completeMainMenuBtn;
    Button completeReplayBtn;

    // Audio
    AudioSource sfxSource;
    AudioClip stepCompleteClip;
    AudioClip goalTickClip;

    // Palette matching GameMenuUI
    static readonly Color ColObsidianPanel = new Color(0.055f, 0.060f, 0.095f, 0.92f);
    static readonly Color ColBorderGold    = new Color(0.84f, 0.69f, 0.35f, 0.95f);
    static readonly Color ColBorderMuted   = new Color(0.45f, 0.42f, 0.36f, 0.55f);
    static readonly Color ColTextPrimary   = new Color(0.96f, 0.92f, 0.82f, 1.00f);
    static readonly Color ColTextGold      = new Color(0.90f, 0.76f, 0.42f, 1.00f);
    static readonly Color ColTextMuted     = new Color(0.70f, 0.72f, 0.80f, 0.94f);
    static readonly Color ColTextEmerald   = new Color(0.46f, 0.94f, 0.64f, 1.00f);
    static readonly Color ColTextCyan      = new Color(0.55f, 0.88f, 1.00f, 1.00f);
    static readonly Color ColButtonPrimary = new Color(0.180f, 0.145f, 0.085f, 0.95f);
    static readonly Color ColButtonIdle    = new Color(0.095f, 0.102f, 0.155f, 0.90f);

    static Sprite whiteSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Instance = null;
        bootstrapHooked = false;
        whiteSprite = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        if (!bootstrapHooked)
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            bootstrapHooked = true;
        }
        TryAttachIfActive();
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttachIfActive();
    }

    static void TryAttachIfActive()
    {
        if (!TutorialMode.Active) return;
        if (Instance != null) return;

        var activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() ||
            !string.Equals(activeScene.name, TutorialMode.TutorialSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var go = new GameObject("TutorialController");
        go.AddComponent<TutorialController>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        CacheReferences();
        ConfigureSpawnerForTutorial();
        BuildAudio();
        BuildTutorialUI();
    }

    void OnEnable()
    {
        SubscribeEvents();
        GameSettings.OnSettingsChanged += RefreshLessonText;
    }

    void OnDisable()
    {
        UnsubscribeEvents();
        GameSettings.OnSettingsChanged -= RefreshLessonText;
    }

    void OnDestroy()
    {
        UnsubscribeEvents();
        if (tutorialCanvas != null) Destroy(tutorialCanvas.gameObject);
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        CacheReferences();
        ConfigureSpawnerForTutorial();
        SubscribeEvents();
        PositionPlayerSafely(clearAbilities: true);
        initialized = true;
        BeginLesson(Lesson.Movement);
    }

    void CacheReferences()
    {
        if (spawner == null) spawner = SpawnController.Instance ?? FindAnyObjectByType<SpawnController>();
        if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
        if (playerCombat == null) playerCombat = FindAnyObjectByType<PlayerCombat>();
        if (playerWarp == null) playerWarp = FindAnyObjectByType<TimeWarp>();
        if (playerAbsorber == null) playerAbsorber = FindAnyObjectByType<ElementAbsorber>();
        if (playerAbilities == null) playerAbilities = FindAnyObjectByType<PlayerAbilities>();
    }

    void ConfigureSpawnerForTutorial()
    {
        if (spawner == null) return;
        spawner.spawnOnStart = false;
        spawner.autoAdvanceRounds = false;
        spawner.showRoundUI = false;
        spawner.ClearAllSpawnedEnemies();
    }

    bool absorberEventsBound;

    void SubscribeEvents()
    {
        if (!absorberEventsBound && playerAbsorber != null)
        {
            playerAbsorber.onAbilityChargeGained += HandleAbilityChargeGained;
            playerAbsorber.onAbilityChargeSpent += HandleAbilityChargeSpent;
            absorberEventsBound = true;
        }
    }

    void UnsubscribeEvents()
    {
        if (absorberEventsBound && playerAbsorber != null)
        {
            playerAbsorber.onAbilityChargeGained -= HandleAbilityChargeGained;
            playerAbsorber.onAbilityChargeSpent -= HandleAbilityChargeSpent;
            absorberEventsBound = false;
        }
    }

    void PositionPlayerSafely(bool clearAbilities)
    {
        if (playerController != null)
        {
            var rb = playerController.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = PlayerStartPos;
                rb.linearVelocity = Vector3.zero;
            }
            playerController.transform.position = PlayerStartPos;
            playerController.SetFacing(1);
            lastPlayerX = PlayerStartPos.x;
        }

        if (playerCombat != null)
            playerCombat.SetHealth(playerCombat.maxHealth);

        if (playerWarp != null)
            playerWarp.charge = playerWarp.maxCharges;

        if (clearAbilities && playerAbsorber != null)
            playerAbsorber.ClearState();
    }

    // ==================== LESSON FLOW ====================

    void BeginLesson(Lesson lesson)
    {
        currentLesson = lesson;
        lessonAdvanceDelay = -1f;
        respawnCheckTimer = 0f;

        if (lesson == Lesson.Complete)
        {
            ShowCompleteOverlay();
            return;
        }

        switch (lesson)
        {
            case Lesson.Movement:
                ClearTrackedEnemies();
                didMove = didJump = didDash = false;
                movedDistance = 0f;
                if (playerController != null) lastPlayerX = playerController.transform.position.x;
                break;

            case Lesson.Combat:
                ClearTrackedEnemies();
                didDefeatCombatEnemy = false;
                SpawnTutorialEnemy("soldier", hpScale: 0.65f, dmgScale: 0.25f, pos: GetAheadSpawnPos(8f, 3.8f), absorbWindow: 12f);
                break;

            case Lesson.TimeWarp:
                ClearTrackedEnemies();
                didEnterSlow = false;
                didTeleportStrike = false;
                prevWarpExecuting = playerWarp != null && playerWarp.IsExecuting;
                if (playerWarp != null) playerWarp.charge = playerWarp.maxCharges;
                SpawnTutorialEnemy("soldier", hpScale: 0.45f, dmgScale: 0.20f, pos: GetAheadSpawnPos(9.5f, 3.8f), absorbWindow: 999f);
                break;

            case Lesson.Absorption:
                didAbsorbPower = false;
                EnsureAbsorbableCorpseOrEnemy();
                break;

            case Lesson.StolenAbility:
                ClearTrackedEnemies();
                didOpenWheel = false;
                didUseStolenAbility = false;
                if (playerAbsorber != null &&
                    (playerAbsorber.SelectedAbility == EnemyAbilityType.None || !playerAbsorber.HasCharges(playerAbsorber.SelectedAbility)))
                {
                    playerAbsorber.GrantAbilityCharge(EnemyAbilityType.SoldierDashSlash, 2);
                }
                else if (playerAbsorber != null && playerAbsorber.ChargesOf(playerAbsorber.SelectedAbility) < 2)
                {
                    playerAbsorber.GrantAbilityCharge(playerAbsorber.SelectedAbility, 1);
                }
                SpawnTutorialEnemy("slime", hpScale: 0.75f, dmgScale: 0.25f, pos: GetAheadSpawnPos(9f, 3.8f), absorbWindow: 999f);
                break;

            case Lesson.Skirmish:
                ClearTrackedEnemies();
                didFinishSkirmish = false;
                if (playerCombat != null) playerCombat.SetHealth(playerCombat.maxHealth);
                if (playerWarp != null) playerWarp.charge = playerWarp.maxCharges;
                SpawnTutorialEnemy("soldier", hpScale: 0.80f, dmgScale: 0.35f, pos: GetAheadSpawnPos(8f, 3.8f), absorbWindow: 18f);
                SpawnTutorialEnemy("slime", hpScale: 0.80f, dmgScale: 0.35f, pos: GetAheadSpawnPos(15f, 9.5f), absorbWindow: 18f);
                skirmishInitialCount = Mathf.Max(1, CountAliveEnemies());
                break;
        }

        RefreshLessonText();
    }

    void QueueAdvanceLesson()
    {
        if (lessonAdvanceDelay >= 0f) return;
        PlaySfx(stepCompleteClip, 0.85f, 1.05f);
        lessonAdvanceDelay = 1.15f;
    }

    void SkipCurrentLesson()
    {
        if (currentLesson >= Lesson.Complete) return;
        PlaySfx(goalTickClip, 0.75f, 1.0f);
        BeginLesson(currentLesson + 1);
    }

    // ==================== UPDATE ====================

    void Update()
    {
        if (!initialized) return;

        bool menuBlocking = GameMenuUI.Instance != null && GameMenuUI.Instance.CurrentView != GameMenuUI.MenuView.None;
        bool showCard = !menuBlocking && !completeOverlayOpen;
        if (hudCardGroup != null)
        {
            if (hudCardGroup.gameObject.activeSelf != showCard)
                hudCardGroup.gameObject.SetActive(showCard);
        }

        if (completeOverlayOpen || GameMenuUI.IsGameplayBlocked) return;

        MaintainPlayerSafety();

        if (lessonAdvanceDelay >= 0f)
        {
            lessonAdvanceDelay -= Time.unscaledDeltaTime;
            if (lessonAdvanceDelay <= 0f)
            {
                lessonAdvanceDelay = -1f;
                BeginLesson(currentLesson + 1);
            }
            return;
        }

        switch (currentLesson)
        {
            case Lesson.Movement:      TickMovementLesson();      break;
            case Lesson.Combat:        TickCombatLesson();        break;
            case Lesson.TimeWarp:      TickTimeWarpLesson();      break;
            case Lesson.Absorption:    TickAbsorptionLesson();    break;
            case Lesson.StolenAbility: TickStolenAbilityLesson(); break;
            case Lesson.Skirmish:      TickSkirmishLesson();      break;
        }
    }

    void MaintainPlayerSafety()
    {
        if (playerCombat == null || playerController == null) return;

        // Prevent falling out of bounds in the tutorial
        if (playerController.transform.position.y < playerCombat.resolvedFallDeathY + 2.5f)
        {
            PositionPlayerSafely(clearAbilities: false);
            StoryDialogueUI.Instance?.ShowWhisper("TRAINING GROUNDS", "Returned to the clearing — try again!", 2.5f, ColTextGold);
        }

        // Auto-heal if health dips low so the player can practice stress-free
        if (!playerCombat.IsDead && playerCombat.health < playerCombat.maxHealth * 0.25f)
        {
            playerCombat.SetHealth(playerCombat.maxHealth);
            StoryDialogueUI.Instance?.ShowWhisper("TRAINING GROUNDS", "Health restored — keep practicing!", 2.4f, ColTextEmerald);
        }
    }

    void TickMovementLesson()
    {
        bool changed = false;

        if (!didMove && playerController != null)
        {
            float x = playerController.transform.position.x;
            movedDistance += Mathf.Abs(x - lastPlayerX);
            lastPlayerX = x;
            if (movedDistance >= 4.0f)
            {
                didMove = true;
                changed = true;
                PlaySfx(goalTickClip, 0.7f, 1.0f);
            }
        }
        else if (playerController != null)
        {
            lastPlayerX = playerController.transform.position.x;
        }

        if (!didJump && (GameSettings.WasPressedThisFrame(GameAction.Jump) ||
                         (playerController != null && playerController.state == PlayerController.MoveState.Jump)))
        {
            didJump = true;
            changed = true;
            PlaySfx(goalTickClip, 0.7f, 1.06f);
        }

        if (!didDash && playerController != null && playerController.IsDashing)
        {
            didDash = true;
            changed = true;
            PlaySfx(goalTickClip, 0.7f, 1.12f);
        }

        if (changed) RefreshLessonText();

        if (didMove && didJump && didDash)
            QueueAdvanceLesson();
    }

    void TickCombatLesson()
    {
        if (!didDefeatCombatEnemy && CountAliveEnemies() == 0)
        {
            didDefeatCombatEnemy = true;
            RefreshLessonText();
            QueueAdvanceLesson();
        }
    }

    void TickTimeWarpLesson()
    {
        bool changed = false;

        // Keep Time Warp charge topped up when not actively draining so the player isn't stuck waiting
        if (playerWarp != null && !playerWarp.IsSlowing && !playerWarp.IsExecuting && playerWarp.charge < 1.2f)
        {
            playerWarp.charge = playerWarp.maxCharges;
        }

        if (!didEnterSlow && playerWarp != null && playerWarp.IsSlowing)
        {
            didEnterSlow = true;
            changed = true;
            PlaySfx(goalTickClip, 0.7f, 1.04f);
        }

        bool executingNow = playerWarp != null && playerWarp.IsExecuting;
        if (!didTeleportStrike && executingNow && !prevWarpExecuting)
        {
            didEnterSlow = true;
            didTeleportStrike = true;
            changed = true;
            PlaySfx(goalTickClip, 0.8f, 1.15f);
        }
        prevWarpExecuting = executingNow;

        // If the player killed the enemy without using Time Warp, spawn another so they can practice the blink
        if (!didTeleportStrike && CountAliveEnemies() == 0)
        {
            respawnCheckTimer += Time.deltaTime;
            if (respawnCheckTimer >= 0.75f)
            {
                respawnCheckTimer = 0f;
                SpawnTutorialEnemy("soldier", hpScale: 0.45f, dmgScale: 0.20f, pos: GetAheadSpawnPos(9.5f, 3.8f), absorbWindow: 999f);
                string targetPhrase = GameSettings.PreferControllerPrompts ? "aim at the enemy with the stick" : "hover the enemy";
                StoryDialogueUI.Instance?.ShowWhisper("TIME WARP",
                    $"Hold [{GameSettings.GetPromptLabel(GameAction.TimeWarp)}] to slow time, {targetPhrase}, then press [{GameSettings.GetPromptLabel(GameAction.Attack)}] to blink-strike!",
                    4.0f, ColTextCyan);
            }
        }

        if (changed) RefreshLessonText();

        if (didEnterSlow && didTeleportStrike && !executingNow)
            QueueAdvanceLesson();
    }

    void TickAbsorptionLesson()
    {
        if (didAbsorbPower) return;

        // If neither an absorbable corpse nor a live enemy exists, spawn a fresh low-HP soldier
        if (!HasAnyAbsorbableCorpse() && CountAliveEnemies() == 0)
        {
            respawnCheckTimer += Time.deltaTime;
            if (respawnCheckTimer >= 0.6f)
            {
                respawnCheckTimer = 0f;
                SpawnTutorialEnemy("soldier", hpScale: 0.40f, dmgScale: 0.20f, pos: GetAheadSpawnPos(7f, 3.8f), absorbWindow: 999f);
                RefreshLessonText();
            }
        }
    }

    void TickStolenAbilityLesson()
    {
        bool changed = false;

        if (!didOpenWheel && ElementWheel.AnyWheelOpen)
        {
            didOpenWheel = true;
            changed = true;
            PlaySfx(goalTickClip, 0.7f, 1.08f);
        }

        // Ensure the player always has at least 1 charge until they fire their ability
        if (!didUseStolenAbility && playerAbsorber != null)
        {
            var sel = playerAbsorber.SelectedAbility;
            if (sel == EnemyAbilityType.None || !playerAbsorber.HasCharges(sel))
                playerAbsorber.GrantAbilityCharge(EnemyAbilityType.SoldierDashSlash, 1);
        }

        if (changed) RefreshLessonText();

        if (didOpenWheel && didUseStolenAbility)
            QueueAdvanceLesson();
    }

    void TickSkirmishLesson()
    {
        if (didFinishSkirmish) return;

        int alive = CountAliveEnemies();
        RefreshLessonText();

        if (alive == 0)
        {
            didFinishSkirmish = true;
            RefreshLessonText();
            QueueAdvanceLesson();
        }
    }

    // ==================== ABILITY EVENTS ====================

    void HandleAbilityChargeGained(EnemyAbilityType ability, int newCharges)
    {
        if (currentLesson == Lesson.Absorption && !didAbsorbPower)
        {
            didAbsorbPower = true;
            RefreshLessonText();
            QueueAdvanceLesson();
        }
    }

    void HandleAbilityChargeSpent(EnemyAbilityType ability, int remaining)
    {
        if (currentLesson == Lesson.StolenAbility && !didUseStolenAbility)
        {
            didUseStolenAbility = true;
            RefreshLessonText();
            if (didOpenWheel)
                QueueAdvanceLesson();
            else
                PlaySfx(goalTickClip, 0.75f, 1.12f);
        }
    }

    // ==================== ENEMY HELPERS ====================

    void EnsureAbsorbableCorpseOrEnemy()
    {
        // Keep any existing corpses with long absorb windows so Lesson 3 -> Lesson 4 flows seamlessly
        bool foundCorpse = false;
        foreach (var e in FindObjectsByType<Enemy>())
        {
            if (e != null && e.IsDead && e.gameObject.activeInHierarchy)
            {
                e.absorbWindow = 999f;
                foundCorpse = true;
            }
        }

        if (!foundCorpse && CountAliveEnemies() == 0)
        {
            SpawnTutorialEnemy("soldier", hpScale: 0.40f, dmgScale: 0.20f, pos: GetAheadSpawnPos(7f, 3.8f), absorbWindow: 999f);
        }
    }

    bool HasAnyAbsorbableCorpse()
    {
        foreach (var e in FindObjectsByType<Enemy>())
        {
            if (e != null && e.IsDead && e.gameObject.activeInHierarchy && e.CanAbsorb)
                return true;
        }
        return false;
    }

    Vector3 GetAheadSpawnPos(float offset, float y)
    {
        float px = playerController != null ? playerController.transform.position.x : PlayerStartPos.x;
        float dir = (px > 10f) ? -1f : 1f;
        float targetX = Mathf.Clamp(px + dir * offset, -22f, 22f);
        return new Vector3(targetX, y, 0f);
    }

    Enemy SpawnTutorialEnemy(string typeKey, float hpScale, float dmgScale, Vector3 pos, float absorbWindow)
    {
        if (spawner == null || spawner.enemyPrefabs == null || spawner.enemyPrefabs.Length == 0)
            return null;

        GameObject prefab = typeKey == "slime"
            ? FindEnemyPrefab("enemy2", "slime", 1)
            : FindEnemyPrefab("enemy", "soldier", 0);

        if (prefab == null) prefab = spawner.enemyPrefabs[0];

        Enemy enemy = spawner.SpawnSpecificEnemy(prefab, hpScale, dmgScale, pos, 0.65f);
        if (enemy != null)
        {
            enemy.absorbWindow = absorbWindow;
            trackedEnemies.Add(enemy);
        }
        return enemy;
    }

    GameObject FindEnemyPrefab(string nameHintA, string nameHintB, int fallbackIndex)
    {
        if (spawner == null || spawner.enemyPrefabs == null || spawner.enemyPrefabs.Length == 0)
            return null;

        for (int i = 0; i < spawner.enemyPrefabs.Length; i++)
        {
            var p = spawner.enemyPrefabs[i];
            if (p == null) continue;
            string n = p.name.ToLowerInvariant();
            if (n.Contains(nameHintA) || n.Contains(nameHintB))
                return p;
        }

        int idx = Mathf.Clamp(fallbackIndex, 0, spawner.enemyPrefabs.Length - 1);
        return spawner.enemyPrefabs[idx];
    }

    void ClearTrackedEnemies()
    {
        if (spawner != null) spawner.ClearAllSpawnedEnemies();
        for (int i = trackedEnemies.Count - 1; i >= 0; i--)
        {
            if (trackedEnemies[i] != null)
                Destroy(trackedEnemies[i].gameObject);
        }
        trackedEnemies.Clear();
    }

    int CountAliveEnemies()
    {
        int alive = 0;
        for (int i = trackedEnemies.Count - 1; i >= 0; i--)
        {
            var e = trackedEnemies[i];
            if (e == null)
            {
                trackedEnemies.RemoveAt(i);
                continue;
            }
            if (!e.IsDead) alive++;
        }
        return alive;
    }

    // ==================== COMPLETE OVERLAY ====================

    void ShowCompleteOverlay()
    {
        completeOverlayOpen = true;
        if (hudCardGroup != null) hudCardGroup.gameObject.SetActive(false);
        if (completeRoot != null) completeRoot.SetActive(true);

        if (TimeController.Instance != null)
            TimeController.Instance.SetPaused(true);
        else
            Time.timeScale = 0f;

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);

        PlaySfx(stepCompleteClip, 0.95f, 1.0f);
    }

    void OnClickReturnToMainMenu()
    {
        completeOverlayOpen = false;
        TutorialMode.Active = false;
        if (GameMenuUI.Instance != null)
        {
            GameMenuUI.Instance.ReturnToMainMenuFromTutorial();
            return;
        }

        if (TimeController.Instance != null)
            TimeController.Instance.ResetForSceneTransition();
        else
            Time.timeScale = 1f;
        SceneManager.LoadScene(TutorialMode.MainMenuSceneName);
    }

    void OnClickReplayTutorial()
    {
        completeOverlayOpen = false;
        if (completeRoot != null) completeRoot.SetActive(false);

        if (TimeController.Instance != null)
            TimeController.Instance.SetPaused(false);
        else
            Time.timeScale = 1f;

        PositionPlayerSafely(clearAbilities: true);
        BeginLesson(Lesson.Movement);
    }

    // ==================== UI TEXT REFRESH ====================

    void RefreshLessonText()
    {
        if (stepHeaderText == null || currentLesson >= Lesson.Complete) return;

        int stepNum = (int)currentLesson + 1;
        stepHeaderText.text = $"TUTORIAL  •  LESSON {stepNum} / {TotalLessons}";

        for (int i = 0; i < stepPips.Length; i++)
        {
            if (stepPips[i] == null) continue;
            if (i < (int)currentLesson) stepPips[i].color = ColTextEmerald;
            else if (i == (int)currentLesson) stepPips[i].color = ColBorderGold;
            else stepPips[i].color = new Color(0.32f, 0.34f, 0.42f, 0.55f);
        }

        string kLeft   = GameSettings.GetPromptLabel(GameAction.MoveLeft);
        string kRight  = GameSettings.GetPromptLabel(GameAction.MoveRight);
        string kJump   = GameSettings.GetPromptLabel(GameAction.Jump);
        string kDash   = GameSettings.GetPromptLabel(GameAction.Dash);
        string kAttack = GameSettings.GetPromptLabel(GameAction.Attack);
        string kWarp   = GameSettings.GetPromptLabel(GameAction.TimeWarp);
        string kAbsorb = GameSettings.GetPromptLabel(GameAction.Absorb);
        string kWheel  = GameSettings.GetPromptLabel(GameAction.ElementWheel);
        string kUse    = GameSettings.GetPromptLabel(GameAction.UseAbility);

        switch (currentLesson)
        {
            case Lesson.Movement:
                titleText.text = "MOVEMENT & AGILITY";
                instructionText.text = $"Move with [{kLeft}] / [{kRight}], leap with [{kJump}], and dash through danger with [{kDash}].";
                tipText.text = "TIP: You can also wall-jump off vertical walls and crouch-slide while running.";
                SetGoals(
                    (didMove, $"Move around the clearing ([{kLeft}] / [{kRight}])"),
                    (didJump, $"Jump ([{kJump}])"),
                    (didDash, $"Dash / Roll ([{kDash}])"));
                break;

            case Lesson.Combat:
                titleText.text = "MELEE COMBAT";
                instructionText.text = $"Press [{kAttack}] to swing your blade. Tap [{kAttack}] twice to chain a two-hit combo.";
                tipText.text = "TIP: Watch for an enemy's red attack pulse — dash away before their strike lands.";
                SetGoals(
                    (didDefeatCombatEnemy, $"Defeat the Forest Shade with [{kAttack}]"),
                    (false, null),
                    (false, null));
                break;

            case Lesson.TimeWarp:
                bool ctrl = GameSettings.PreferControllerPrompts;
                titleText.text = "TIME WARP TELEPORTATION";
                instructionText.text = ctrl
                    ? $"Hold [{kWarp}] to slow time & open your blue range ring. Aim at an enemy with the stick and press [{kAttack}] to blink behind them!"
                    : $"Hold [{kWarp}] to slow time & open your blue range ring. Hover an enemy and press [{kAttack}] to blink behind them!";
                tipText.text = "TIP: Blink strikes deal 3x critical damage and kills refill Time Warp charge. Never blink into a red attack pulse!";
                SetGoals(
                    (didEnterSlow, $"Hold [{kWarp}] to slow time"),
                    (didTeleportStrike, ctrl
                        ? $"Aim at the enemy & press [{kAttack}] to teleport-strike"
                        : $"Hover the enemy & press [{kAttack}] to teleport-strike"),
                    (false, null));
                break;

            case Lesson.Absorption:
                titleText.text = "POWER ABSORPTION";
                instructionText.text = $"Defeated enemies leave a glowing corpse. Stand close and HOLD [{kAbsorb}] to siphon their signature ability.";
                tipText.text = "TIP: Each enemy type grants a unique power — Soldiers grant Dash Slash, Slimes grant Leap Slam, Rats Burrow, Bats Fly.";
                bool hasCorpse = HasAnyAbsorbableCorpse();
                SetGoals(
                    (didAbsorbPower, hasCorpse
                        ? $"Stand near the glowing body & hold [{kAbsorb}] to absorb"
                        : $"Defeat the Shade, then hold [{kAbsorb}] on its glowing body"),
                    (false, null),
                    (false, null));
                break;

            case Lesson.StolenAbility:
                titleText.text = "STOLEN ABILITIES & WHEEL";
                instructionText.text = $"Hold [{kWheel}] to open the Ability Wheel and inspect/equip stolen powers. Press [{kUse}] to unleash your equipped power!";
                tipText.text = "TIP: You can store up to 4 charges per enemy ability (shown in the bottom-left HUD).";
                SetGoals(
                    (didOpenWheel, $"Hold [{kWheel}] to open the Ability Wheel"),
                    (didUseStolenAbility, $"Press [{kUse}] to unleash your stolen ability"),
                    (false, null));
                break;

            case Lesson.Skirmish:
                int alive = CountAliveEnemies();
                int defeated = Mathf.Max(0, skirmishInitialCount - alive);
                titleText.text = "FINAL PRACTICE SKIRMISH";
                instructionText.text = $"Put it all together! Combine [{kAttack}] combos, [{kWarp}] teleport strikes, and [{kAbsorb}] / [{kUse}] stolen powers.";
                tipText.text = "TIP: Defeat the Slime and absorb its body to try Leap Slam too!";
                SetGoals(
                    (didFinishSkirmish, $"Defeat all practice enemies ({defeated}/{skirmishInitialCount})"),
                    (false, null),
                    (false, null));
                break;
        }
    }

    void SetGoals((bool done, string label) g0, (bool done, string label) g1, (bool done, string label) g2)
    {
        ApplyGoalRow(0, g0.done, g0.label);
        ApplyGoalRow(1, g1.done, g1.label);
        ApplyGoalRow(2, g2.done, g2.label);
    }

    void ApplyGoalRow(int idx, bool done, string label)
    {
        if (idx < 0 || idx >= goalTexts.Length || goalTexts[idx] == null) return;
        bool active = !string.IsNullOrEmpty(label);
        goalTexts[idx].gameObject.SetActive(active);
        if (!active) return;

        goalTexts[idx].text = (done ? "✓  " : "○  ") + label;
        goalTexts[idx].color = done ? ColTextEmerald : ColTextPrimary;
    }

    // ==================== AUDIO ====================

    void BuildAudio()
    {
        var go = new GameObject("TutorialController_SFX");
        go.transform.SetParent(transform, false);
        sfxSource = go.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.ignoreListenerPause = true;

        stepCompleteClip = Resources.Load<AudioClip>("Audio/Abilities/Equip");
        goalTickClip = Resources.Load<AudioClip>("Audio/Abilities/AbilityOn") ?? stepCompleteClip;
    }

    void PlaySfx(AudioClip clip, float vol = 0.8f, float pitch = 1f)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, vol * GameSettings.UiVolume);
    }

    // ==================== UI CONSTRUCTION ====================

    void BuildTutorialUI()
    {
        whiteSprite = CreateWhiteSprite();
        Font headingFont = GameFonts.Heading ?? GameFonts.Fallback;
        Font displayFont = GameFonts.Display ?? headingFont;
        Font proseFont = GameFonts.Prose ?? headingFont;

        var canvasGO = new GameObject("TutorialUI Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        tutorialCanvas = canvasGO.GetComponent<Canvas>();
        tutorialCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        tutorialCanvas.sortingOrder = 220; // Above HUD (100) & ElementWheel (200), under Pause/Menu (300)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildTopObjectiveCard(canvasGO.transform, headingFont, proseFont);
        BuildCompleteOverlay(canvasGO.transform, displayFont, headingFont, proseFont);
    }

    void BuildTopObjectiveCard(Transform parent, Font headingFont, Font proseFont)
    {
        var cardGO = new GameObject("TutorialObjectiveCard", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        cardGO.transform.SetParent(parent, false);
        var rt = cardGO.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -20f);
        rt.sizeDelta = new Vector2(780f, 224f);

        hudCardGroup = cardGO.GetComponent<CanvasGroup>();
        var borderImg = cardGO.GetComponent<Image>();
        borderImg.sprite = whiteSprite;
        borderImg.color = ColBorderGold;
        borderImg.raycastTarget = false;

        var innerGO = new GameObject("Inner", typeof(RectTransform), typeof(Image));
        innerGO.transform.SetParent(rt, false);
        var innerRT = innerGO.GetComponent<RectTransform>();
        innerRT.anchorMin = Vector2.zero;
        innerRT.anchorMax = Vector2.one;
        innerRT.offsetMin = new Vector2(2f, 2f);
        innerRT.offsetMax = new Vector2(-2f, -2f);
        var innerImg = innerGO.GetComponent<Image>();
        innerImg.sprite = whiteSprite;
        innerImg.color = ColObsidianPanel;
        innerImg.raycastTarget = false;

        // Header row: Lesson indicator + pips + Skip button
        stepHeaderText = CreateText("StepHeader", innerRT, "TUTORIAL  •  LESSON 1 / 6", 15, headingFont, TextAnchor.MiddleLeft, ColTextGold, FontStyle.Bold);
        var shRT = stepHeaderText.rectTransform;
        shRT.anchorMin = shRT.anchorMax = new Vector2(0f, 1f);
        shRT.pivot = new Vector2(0f, 1f);
        shRT.anchoredPosition = new Vector2(22f, -12f);
        shRT.sizeDelta = new Vector2(300f, 24f);

        // Progress pips
        float pipStartX = 330f;
        for (int i = 0; i < TotalLessons; i++)
        {
            var pipGO = new GameObject("Pip_" + i, typeof(RectTransform), typeof(Image));
            pipGO.transform.SetParent(innerRT, false);
            var prt = pipGO.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(pipStartX + i * 36f, -19f);
            prt.sizeDelta = new Vector2(28f, 8f);
            var img = pipGO.GetComponent<Image>();
            img.sprite = whiteSprite;
            img.color = ColBorderMuted;
            img.raycastTarget = false;
            stepPips[i] = img;
        }

        // Skip Step button (top-right inside card)
        skipStepBtn = CreateSimpleButton("SkipStepBtn", innerRT, "SKIP STEP ›", 120f, 28f, ColButtonIdle, ColBorderMuted, headingFont, 13, SkipCurrentLesson);
        var skRT = skipStepBtn.GetComponent<RectTransform>();
        skRT.anchorMin = skRT.anchorMax = new Vector2(1f, 1f);
        skRT.pivot = new Vector2(1f, 1f);
        skRT.anchoredPosition = new Vector2(-16f, -10f);

        // Title
        titleText = CreateText("Title", innerRT, "MOVEMENT & AGILITY", 24, headingFont, TextAnchor.MiddleLeft, ColTextPrimary, FontStyle.Bold);
        var tRT = titleText.rectTransform;
        tRT.anchorMin = tRT.anchorMax = new Vector2(0f, 1f);
        tRT.pivot = new Vector2(0f, 1f);
        tRT.anchoredPosition = new Vector2(22f, -38f);
        tRT.sizeDelta = new Vector2(730f, 30f);

        // Instruction
        instructionText = CreateText("Instruction", innerRT, "", 17, proseFont, TextAnchor.UpperLeft, ColTextPrimary, FontStyle.Normal);
        instructionText.horizontalOverflow = HorizontalWrapMode.Wrap;
        instructionText.verticalOverflow = VerticalWrapMode.Overflow;
        var iRT = instructionText.rectTransform;
        iRT.anchorMin = iRT.anchorMax = new Vector2(0f, 1f);
        iRT.pivot = new Vector2(0f, 1f);
        iRT.anchoredPosition = new Vector2(22f, -72f);
        iRT.sizeDelta = new Vector2(732f, 44f);

        // Goals checklist (up to 3 lines)
        for (int i = 0; i < goalTexts.Length; i++)
        {
            goalTexts[i] = CreateText("Goal_" + i, innerRT, "", 16, headingFont, TextAnchor.MiddleLeft, ColTextPrimary, FontStyle.Bold);
            var grt = goalTexts[i].rectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(0f, 1f);
            grt.pivot = new Vector2(0f, 1f);
            grt.anchoredPosition = new Vector2(26f, -118f - i * 24f);
            grt.sizeDelta = new Vector2(724f, 24f);
        }

        // Tip line at bottom of card
        tipText = CreateText("Tip", innerRT, "", 13, proseFont, TextAnchor.MiddleLeft, ColTextMuted, FontStyle.Italic);
        var tipRT = tipText.rectTransform;
        tipRT.anchorMin = tipRT.anchorMax = new Vector2(0f, 0f);
        tipRT.pivot = new Vector2(0f, 0f);
        tipRT.anchoredPosition = new Vector2(22f, 8f);
        tipRT.sizeDelta = new Vector2(732f, 22f);
    }

    void BuildCompleteOverlay(Transform parent, Font displayFont, Font headingFont, Font proseFont)
    {
        completeRoot = new GameObject("TutorialCompleteOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        completeRoot.transform.SetParent(parent, false);
        var rootRT = completeRoot.GetComponent<RectTransform>();
        rootRT.anchorMin = Vector2.zero;
        rootRT.anchorMax = Vector2.one;
        rootRT.offsetMin = Vector2.zero;
        rootRT.offsetMax = Vector2.zero;

        completeGroup = completeRoot.GetComponent<CanvasGroup>();
        var bg = completeRoot.GetComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = new Color(0.02f, 0.02f, 0.04f, 0.80f);
        bg.raycastTarget = true;

        var cardBorder = new GameObject("CompleteCardBorder", typeof(RectTransform), typeof(Image));
        cardBorder.transform.SetParent(rootRT, false);
        var cbRT = cardBorder.GetComponent<RectTransform>();
        cbRT.anchorMin = cbRT.anchorMax = new Vector2(0.5f, 0.5f);
        cbRT.pivot = new Vector2(0.5f, 0.5f);
        cbRT.sizeDelta = new Vector2(680f, 440f);
        var cbImg = cardBorder.GetComponent<Image>();
        cbImg.sprite = whiteSprite;
        cbImg.color = ColBorderGold;

        var cardInner = new GameObject("CompleteCardInner", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        cardInner.transform.SetParent(cbRT, false);
        var ciRT = cardInner.GetComponent<RectTransform>();
        ciRT.anchorMin = Vector2.zero;
        ciRT.anchorMax = Vector2.one;
        ciRT.offsetMin = new Vector2(3f, 3f);
        ciRT.offsetMax = new Vector2(-3f, -3f);
        var ciImg = cardInner.GetComponent<Image>();
        ciImg.sprite = whiteSprite;
        ciImg.color = ColObsidianPanel;

        var vlg = cardInner.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(44, 44, 42, 42);
        vlg.spacing = 16f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        var eyebrow = CreateText("Eyebrow", ciRT, "—  SHADOW TRAINING  —", 18, headingFont, TextAnchor.MiddleCenter, ColTextGold, FontStyle.Bold);
        eyebrow.rectTransform.sizeDelta = new Vector2(560f, 26f);

        var title = CreateText("Title", ciRT, "TRAINING COMPLETE", 52, displayFont, TextAnchor.MiddleCenter, ColTextEmerald, FontStyle.Bold);
        title.rectTransform.sizeDelta = new Vector2(600f, 66f);

        var summary = CreateText("Summary", ciRT,
            "You have mastered Movement, Melee Combat,\nTime Warp Teleportation, and Power Absorption.\nYou are ready to face the Shatter.",
            20, proseFont, TextAnchor.MiddleCenter, ColTextPrimary, FontStyle.Normal);
        summary.rectTransform.sizeDelta = new Vector2(560f, 96f);

        completeMainMenuBtn = CreateSimpleButton("MainMenuBtn", ciRT, "RETURN TO MAIN MENU", 380f, 60f, ColButtonPrimary, ColBorderGold, headingFont, 20, OnClickReturnToMainMenu);
        completeReplayBtn = CreateSimpleButton("ReplayBtn", ciRT, "REPLAY TUTORIAL", 380f, 52f, ColButtonIdle, ColBorderMuted, headingFont, 18, OnClickReplayTutorial);

        completeRoot.SetActive(false);
    }

    static Text CreateText(string name, RectTransform parent, string content, int fontSize, Font font, TextAnchor align, Color col, FontStyle style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var txt = go.GetComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.alignment = align;
        txt.color = col;
        txt.fontStyle = style;
        txt.text = content;
        txt.raycastTarget = false;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1f, -1f);
        return txt;
    }

    static Button CreateSimpleButton(string name, RectTransform parent, string label, float width, float height, Color bgCol, Color borderCol, Font font, int fontSize, Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(width, height);

        var border = go.GetComponent<Image>();
        border.sprite = whiteSprite;
        border.color = borderCol;

        var inner = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        inner.transform.SetParent(rt, false);
        var irt = inner.GetComponent<RectTransform>();
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(2f, 2f);
        irt.offsetMax = new Vector2(-2f, -2f);
        var fill = inner.GetComponent<Image>();
        fill.sprite = whiteSprite;
        fill.color = bgCol;
        fill.raycastTarget = false;

        var txt = CreateText("Label", irt, label, fontSize, font, TextAnchor.MiddleCenter, ColTextPrimary, FontStyle.Bold);
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero;
        txt.rectTransform.offsetMax = Vector2.zero;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = fill;
        btn.onClick.AddListener(() => onClick?.Invoke());
        return btn;
    }

    static Sprite CreateWhiteSprite()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
    }
}
