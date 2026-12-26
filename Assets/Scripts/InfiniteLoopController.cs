using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Orchestrates the infinite 3-arena loop across <c>Arena 1</c>, <c>Arena 2</c>, and <c>Arena 3</c>:
/// - Disables timer-based round auto-advance so waves end in a portal choice.
/// - Spawns two portals on the left and right sides of the arena floor whenever a round is cleared,
///   each leading to one of the two remaining arenas (never repeating the active arena).
/// - Renders the floating proximity prompt (<c>PRESS [E] — ENTER ARENA ...</c>), smart tap/hold
///   disambiguation with <see cref="ElementAbsorber"/>, a smooth scene fade transition, and the
///   top-center Giant Boss health bar on every 7th round.
/// </summary>
public class InfiniteLoopController : MonoBehaviour
{
    [Serializable]
    public struct ArenaDescriptor
    {
        public string sceneName;
        public string displayTitle;
        public Color outerColor;
        public Color innerColorA;
        public Color innerColorB;
        public Color accentColor;
    }

    public static readonly ArenaDescriptor[] CanonicalArenas =
    {
        new ArenaDescriptor
        {
            sceneName    = "Arena 1",
            displayTitle = "ARENA I",
            outerColor   = new Color(0.32f, 0.96f, 0.72f, 1f),
            innerColorA  = new Color(0.02f, 0.14f, 0.12f, 1f),
            innerColorB  = new Color(0.12f, 0.76f, 0.56f, 1f),
            accentColor  = new Color(0.38f, 0.96f, 0.74f, 1f)
        },
        new ArenaDescriptor
        {
            sceneName    = "Arena 2",
            displayTitle = "ARENA II",
            outerColor   = new Color(0.36f, 0.72f, 1.00f, 1f),
            innerColorA  = new Color(0.02f, 0.06f, 0.20f, 1f),
            innerColorB  = new Color(0.14f, 0.48f, 0.98f, 1f),
            accentColor  = new Color(0.45f, 0.80f, 1.00f, 1f)
        },
        new ArenaDescriptor
        {
            sceneName    = "Arena 3",
            displayTitle = "ARENA III",
            outerColor   = new Color(1.00f, 0.46f, 0.22f, 1f),
            innerColorA  = new Color(0.16f, 0.03f, 0.02f, 1f),
            innerColorB  = new Color(0.78f, 0.22f, 0.08f, 1f),
            accentColor  = new Color(1.00f, 0.54f, 0.28f, 1f)
        }
    };

    public static InfiniteLoopController Instance { get; private set; }
    static bool sceneHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Instance = null;
        sceneHookRegistered = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        if (!sceneHookRegistered)
        {
            SceneManager.sceneLoaded += (_, __) => EnsureInCurrentArena();
            sceneHookRegistered = true;
        }
        EnsureInCurrentArena();
    }

    static void EnsureInCurrentArena()
    {
        if (TutorialMode.Active) return;
        if (Instance != null) return;
        var existing = UnityEngine.Object.FindAnyObjectByType<InfiniteLoopController>();
        if (existing != null)
        {
            Instance = existing;
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        if (!active.IsValid() || !IsLoopArena(active.name)) return;

        var spawner = SpawnController.Instance ?? UnityEngine.Object.FindAnyObjectByType<SpawnController>();
        if (spawner != null)
        {
            Instance = spawner.gameObject.AddComponent<InfiniteLoopController>();
        }
        else
        {
            var go = new GameObject("InfiniteLoopController");
            Instance = go.AddComponent<InfiniteLoopController>();
        }
    }

    /// <summary>Returns true if <paramref name="sceneName"/> is one of the 3 loop arenas.</summary>
    public static bool IsLoopArena(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        for (int i = 0; i < CanonicalArenas.Length; i++)
        {
            if (string.Equals(CanonicalArenas[i].sceneName, sceneName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Resolves the exact two remaining arenas (excluding <paramref name="currentSceneName"/>)
    /// for the Left and Right end-of-round portals.
    /// </summary>
    public static void GetRemainingArenas(
        string currentSceneName,
        out ArenaDescriptor leftArena,
        out ArenaDescriptor rightArena)
    {
        int found = 0;
        leftArena = CanonicalArenas[1];
        rightArena = CanonicalArenas[2];

        for (int i = 0; i < CanonicalArenas.Length; i++)
        {
            if (string.Equals(CanonicalArenas[i].sceneName, currentSceneName, StringComparison.OrdinalIgnoreCase))
                continue;

            if (found == 0) leftArena = CanonicalArenas[i];
            else if (found == 1) rightArena = CanonicalArenas[i];
            found++;
        }

        // Fallback if invoked from an unrecognised test scene name: pick Arena 2 and Arena 3.
        if (found < 2)
        {
            leftArena = CanonicalArenas[1];
            rightArena = CanonicalArenas[2];
        }
    }

    /// <summary>
    /// Resolves the two remaining arenas (excluding <paramref name="currentSceneName"/>)
    /// and randomly assigns them between the Left and Right portals.
    /// </summary>
    public static void GetRandomizedRemainingArenas(
        string currentSceneName,
        out ArenaDescriptor leftArena,
        out ArenaDescriptor rightArena)
    {
        GetRemainingArenas(currentSceneName, out leftArena, out rightArena);
        if (UnityEngine.Random.value < 0.5f)
        {
            (leftArena, rightArena) = (rightArena, leftArena);
        }
    }

    // Unified mysterious portal palettes so neither text nor color reveals which arena a portal leads to.
    static readonly Color MysteryPortalOuter   = new Color(0.56f, 0.44f, 1.00f, 1f);
    static readonly Color MysteryPortalInnerA  = new Color(0.05f, 0.03f, 0.16f, 1f);
    static readonly Color MysteryPortalInnerB  = new Color(0.28f, 0.22f, 0.78f, 1f);
    static readonly Color MysteryPortalAccent  = new Color(0.72f, 0.64f, 1.00f, 1f);

    static readonly Color BossPortalOuter      = new Color(1.00f, 0.36f, 0.24f, 1f);
    static readonly Color BossPortalInnerA     = new Color(0.16f, 0.02f, 0.02f, 1f);
    static readonly Color BossPortalInnerB     = new Color(0.78f, 0.14f, 0.10f, 1f);
    static readonly Color BossPortalAccent     = new Color(1.00f, 0.46f, 0.34f, 1f);

    [Header("Portal Placement")]
    [Tooltip("World position of the Left portal on the main arena floor.")]
    public Vector3 leftPortalPosition = new Vector3(-18f, 3.1f, 0.35f);
    [Tooltip("World position of the Right portal on the main arena floor.")]
    public Vector3 rightPortalPosition = new Vector3(18f, 3.1f, 0.35f);
    [Tooltip("Visual scale of the procedural portal quad.")]
    public Vector3 portalScale = new Vector3(3.2f, 4.4f, 1f);
    [Tooltip("Proximity radius within which the player can enter an active portal.")]
    [Min(1f)] public float portalInteractRadius = 3.2f;

    [Header("References")]
    public SpawnController spawner;

    struct PortalSlot
    {
        public GameObject root;
        public PortalVisualController visual;
        public WorldInteractable interactable;
        public ArenaDescriptor destination;
    }

    PortalSlot leftPortal;
    PortalSlot rightPortal;
    bool portalsOpen;
    bool transitioning;
    bool subscribed;
    int pendingNextRound = 2;

    // Player & camera references
    Transform playerTransform;
    Collider playerCollider;
    PlayerCombat playerCombat;
    ElementAbsorber playerAbsorber;
    Camera mainCam;

    // Tap vs hold disambiguation when an absorbable corpse sits next to a portal
    bool interactWasHeld;
    float interactHoldDuration;

    // Overlay UI: Portal prompt + Giant Boss health bar + Scene transition fade
    Canvas overlayCanvas;
    Canvas fadeCanvas;
    RectTransform promptRoot;
    Image promptBorder;
    Text promptKeyBadge;
    Text promptTitleText;
    Text promptSubtitleText;

    GameObject bossBarRoot;
    Image bossBarFill;
    Text bossNameText;
    Text bossHpText;
    float bossAuraTimer;

    CanvasGroup fadeGroup;
    Text fadeTitleText;
    Text fadeSubText;

    AudioSource sfxSource;
    AudioClip portalOpenClip;
    Sprite whiteSprite;

    public bool ArePortalsOpen => portalsOpen;
    public string LeftPortalTargetScene => leftPortal.destination.sceneName;
    public string RightPortalTargetScene => rightPortal.destination.sceneName;

    void Awake()
    {
        if (TutorialMode.Active)
        {
            enabled = false;
            return;
        }
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        if (spawner == null)
        {
            spawner = GetComponent<SpawnController>()
                      ?? SpawnController.Instance
                      ?? UnityEngine.Object.FindAnyObjectByType<SpawnController>();
        }

        ConfigureSpawnerForPortalLoop();
        whiteSprite = CreateWhiteSprite();
        BuildAudio();
        BuildPortals();
        BuildOverlayUI();
    }

    void Start()
    {
        CacheSceneRefs();
        ConfigureSpawnerForPortalLoop();
        SubscribeSpawner();

        string activeScene = SceneManager.GetActiveScene().name;
        if (IsLoopArena(activeScene))
        {
            GameSaveData.SavedSceneName = activeScene;
        }

        if (fadeGroup != null)
        {
            StartCoroutine(FadeInFromBlackRoutine());
        }
    }

    void OnEnable()
    {
        SubscribeSpawner();
    }

    void OnDisable()
    {
        UnsubscribeSpawner();
    }

    void OnDestroy()
    {
        UnsubscribeSpawner();
        if (Instance == this) Instance = null;
        if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
        if (fadeCanvas != null) Destroy(fadeCanvas.gameObject);
        if (leftPortal.root != null) Destroy(leftPortal.root);
        if (rightPortal.root != null) Destroy(rightPortal.root);
    }

    void ConfigureSpawnerForPortalLoop()
    {
        if (spawner == null) return;
        spawner.autoAdvanceRounds = false;
        spawner.maxRounds = 0;
    }

    void SubscribeSpawner()
    {
        if (subscribed || spawner == null) return;
        spawner.OnRoundStarted += HandleRoundStarted;
        spawner.OnRoundCleared += HandleRoundCleared;
        subscribed = true;
    }

    void UnsubscribeSpawner()
    {
        if (!subscribed || spawner == null) return;
        spawner.OnRoundStarted -= HandleRoundStarted;
        spawner.OnRoundCleared -= HandleRoundCleared;
        subscribed = false;
    }

    void CacheSceneRefs()
    {
        if (playerTransform == null)
        {
            var pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
                playerCollider = pc.GetComponent<Collider>();
                playerCombat = pc.GetComponent<PlayerCombat>();
                playerAbsorber = pc.GetComponent<ElementAbsorber>();
            }
        }
        if (mainCam == null) mainCam = Camera.main;
    }

    void BuildAudio()
    {
        var go = new GameObject("InfiniteLoop_SFX");
        go.transform.SetParent(transform, false);
        sfxSource = go.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.ignoreListenerPause = true;
        portalOpenClip = Resources.Load<AudioClip>("Audio/Abilities/Equip");
    }

    void PlayPortalSound(float pitch = 1.0f)
    {
        if (sfxSource == null || portalOpenClip == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(portalOpenClip, 0.78f * GameSettings.UiVolume);
    }

    // ==================== PORTAL CONSTRUCTION & LIFECYCLE ====================

    void BuildPortals()
    {
        string currentScene = SceneManager.GetActiveScene().name;
        GetRandomizedRemainingArenas(currentScene, out ArenaDescriptor leftDest, out ArenaDescriptor rightDest);

        leftPortal = CreatePortalObject("Portal_Left", leftPortalPosition, leftDest, isLeft: true);
        rightPortal = CreatePortalObject("Portal_Right", rightPortalPosition, rightDest, isLeft: false);
        SetPortalsActive(false);
    }

    PortalSlot CreatePortalObject(string objName, Vector3 worldPos, ArenaDescriptor dest, bool isLeft)
    {
        var root = new GameObject(objName);
        root.transform.position = worldPos;

        // Visual Quad using the URPProceduralPortal shader (no physics collider so combat is unobstructed)
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "PortalQuad";
        quad.transform.SetParent(root.transform, false);
        quad.transform.localPosition = Vector3.zero;
        quad.transform.localScale = portalScale;
        var meshCol = quad.GetComponent<Collider>();
        if (meshCol != null) Destroy(meshCol);

        Shader portalShader = Resources.Load<Shader>("Shaders/URPProceduralPortal")
                              ?? Shader.Find("ForgottenKing/URPProceduralPortal")
                              ?? Shader.Find("Sprites/Default");
        var mr = quad.GetComponent<MeshRenderer>();
        if (mr != null && portalShader != null)
        {
            var mat = new Material(portalShader) { hideFlags = HideFlags.DontSave };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Point light halo
        var lightGO = new GameObject("PortalLight");
        lightGO.transform.SetParent(root.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 0.2f, -1.1f);
        var lt = lightGO.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.range = 11f;
        lt.color = MysteryPortalOuter;
        lt.intensity = 3.0f;

        var visual = root.AddComponent<PortalVisualController>();
        visual.portalLight = lt;
        visual.Configure(MysteryPortalOuter, MysteryPortalInnerA, MysteryPortalInnerB, Color.white, true);

        // Interactable metadata (no arena label shown above portals so destinations stay random/hidden)
        var interact = root.AddComponent<WorldInteractable>();
        interact.interactRadius = portalInteractRadius;
        interact.promptOffset = new Vector3(0f, 3.05f, 0f);
        interact.priority = 3;
        interact.accentColor = MysteryPortalAccent;
        interact.promptLabel = "ENTER PORTAL";
        interact.secondarySubtitle = "PROCEED TO NEXT ROUND";

        PortalSlot slot = new PortalSlot
        {
            root = root,
            visual = visual,
            interactable = interact,
            destination = dest
        };

        interact.Interacted += _ => ChoosePortal(isLeft ? leftPortal.destination : rightPortal.destination);
        return slot;
    }

    void SetPortalsActive(bool active)
    {
        portalsOpen = active;
        if (leftPortal.root != null) leftPortal.root.SetActive(active);
        if (rightPortal.root != null) rightPortal.root.SetActive(active);
        if (!active && promptRoot != null) promptRoot.gameObject.SetActive(false);
    }

    void HandleRoundStarted(int round)
    {
        SetPortalsActive(false);
    }

    void HandleRoundCleared(int clearedRound)
    {
        if (transitioning) return;

        pendingNextRound = Mathf.Max(1, clearedRound) + 1;
        bool bossNext = spawner != null && spawner.IsBossRound(pendingNextRound);

        string currentScene = SceneManager.GetActiveScene().name;
        GetRandomizedRemainingArenas(currentScene, out ArenaDescriptor leftDest, out ArenaDescriptor rightDest);

        ConfigurePortalForRound(ref leftPortal, leftDest, pendingNextRound, bossNext);
        ConfigurePortalForRound(ref rightPortal, rightDest, pendingNextRound, bossNext);

        SetPortalsActive(true);
        PlayPortalSound(0.96f);
        GameFeel.Shake(0.18f);

        Color sparkleCol = bossNext ? BossPortalOuter : MysteryPortalOuter;
        if (leftPortal.root != null)
            FXKit.Sparkle(leftPortal.root.transform.position + Vector3.up * 0.4f, 2.3f, sparkleCol, 16f);
        if (rightPortal.root != null)
            FXKit.Sparkle(rightPortal.root.transform.position + Vector3.up * 0.4f, 2.3f, sparkleCol, 16f);
    }

    static void ConfigurePortalForRound(ref PortalSlot slot, ArenaDescriptor dest, int nextRound, bool bossNext)
    {
        slot.destination = dest;

        if (slot.visual != null)
        {
            slot.visual.Configure(
                bossNext ? BossPortalOuter : MysteryPortalOuter,
                bossNext ? BossPortalInnerA : MysteryPortalInnerA,
                bossNext ? BossPortalInnerB : MysteryPortalInnerB,
                Color.white,
                true);
        }

        if (slot.interactable != null)
        {
            slot.interactable.promptLabel = "ENTER PORTAL";
            slot.interactable.secondarySubtitle = bossNext
                ? $"ROUND {nextRound}  •  GIANT BOSS AHEAD"
                : $"PROCEED TO ROUND {nextRound}";
            slot.interactable.accentColor = bossNext ? BossPortalAccent : MysteryPortalAccent;
        }
    }

    // ==================== UPDATE: PORTAL INTERACTION & BOSS BAR ====================

    void Update()
    {
        CacheSceneRefs();

        bool menuOpen = GameMenuUI.Instance != null && GameMenuUI.Instance.CurrentView != GameMenuUI.MenuView.None;
        bool playerDead = playerCombat != null && playerCombat.IsDead;

        if (overlayCanvas != null)
        {
            bool showOverlay = !menuOpen && !playerDead;
            if (overlayCanvas.gameObject.activeSelf != showOverlay)
                overlayCanvas.gameObject.SetActive(showOverlay);
        }

        if (menuOpen || playerDead || transitioning)
        {
            if (promptRoot != null && promptRoot.gameObject.activeSelf)
                promptRoot.gameObject.SetActive(false);
            interactWasHeld = false;
            interactHoldDuration = 0f;
            return;
        }

        UpdateBossHealthBar();
        UpdatePortalInteraction();
    }

    void UpdateBossHealthBar()
    {
        Enemy boss = spawner != null ? spawner.ActiveBoss : null;
        bool showBoss = boss != null && !boss.IsDead && spawner.State == RoundState.InProgress;

        if (bossBarRoot != null && bossBarRoot.activeSelf != showBoss)
        {
            bossBarRoot.SetActive(showBoss);
        }

        if (!showBoss) return;

        if (bossNameText != null)
        {
            string expected = string.IsNullOrEmpty(boss.enemyName) ? "FORGOTTEN GIANT" : boss.enemyName.ToUpperInvariant();
            if (bossNameText.text != expected) bossNameText.text = expected;
        }

        float frac = Mathf.Clamp01(boss.health / Mathf.Max(1f, boss.maxHealth));
        if (bossBarFill != null) bossBarFill.fillAmount = frac;
        if (bossHpText != null)
            bossHpText.text = $"{Mathf.CeilToInt(boss.health)} / {Mathf.CeilToInt(boss.maxHealth)}";

        bossAuraTimer -= Time.deltaTime;
        if (bossAuraTimer <= 0f)
        {
            bossAuraTimer = 0.14f;
            FXKit.SoulMote(
                boss.transform.position + new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), UnityEngine.Random.Range(-0.4f, 1.8f), 0f),
                new Color(1.0f, 0.42f, 0.26f),
                0.95f);
        }
    }

    void UpdatePortalInteraction()
    {
        if (!portalsOpen || playerTransform == null || mainCam == null || ElementWheel.AnyWheelOpen)
        {
            if (promptRoot != null && promptRoot.gameObject.activeSelf)
                promptRoot.gameObject.SetActive(false);
            interactWasHeld = false;
            interactHoldDuration = 0f;
            return;
        }

        WorldInteractable nearest = FindNearestActivePortal();
        if (nearest == null)
        {
            if (promptRoot != null && promptRoot.gameObject.activeSelf)
                promptRoot.gameObject.SetActive(false);
            interactWasHeld = false;
            interactHoldDuration = 0f;
            return;
        }

        // Position floating prompt card above the closest portal
        Vector3 screenPos = mainCam.WorldToScreenPoint(nearest.PromptWorldPosition);
        if (screenPos.z <= 0f)
        {
            if (promptRoot != null && promptRoot.gameObject.activeSelf)
                promptRoot.gameObject.SetActive(false);
            return;
        }

        if (promptRoot != null)
        {
            if (!promptRoot.gameObject.activeSelf) promptRoot.gameObject.SetActive(true);

            var canvasRT = overlayCanvas.transform as RectTransform;
            if (canvasRT != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, screenPos, null, out Vector2 localPt))
            {
                Vector2 half = canvasRT.rect.size * 0.5f;
                promptRoot.anchorMin = promptRoot.anchorMax = new Vector2(0.5f, 0.5f);
                promptRoot.anchoredPosition = new Vector2(
                    Mathf.Clamp(localPt.x, -half.x + 210f, half.x - 210f),
                    Mathf.Clamp(localPt.y, -half.y + 90f, half.y - 120f));
            }

            string keyLabel = GameSettings.GetPromptLabel(GameAction.Absorb);
            promptBorder.color = nearest.accentColor;
            promptKeyBadge.text = keyLabel;
            promptTitleText.text = $"PRESS [{keyLabel}] — {nearest.promptLabel}";
            promptSubtitleText.text = nearest.secondarySubtitle;
        }

        // Poll Interact / Absorb binding with corpse-absorb disambiguation:
        // - No corpse at feet: trigger immediately on press.
        // - Corpse at feet: holding E (>= 0.25s) drains the corpse; a quick tap (< 0.25s) enters the portal.
        var kb = Keyboard.current;
        bool pressedThisFrame = GameSettings.WasPressedThisFrame(GameAction.Absorb)
                                || (kb != null && kb.eKey.wasPressedThisFrame);
        bool heldNow = GameSettings.IsPressed(GameAction.Absorb)
                       || (kb != null && kb.eKey.isPressed);

        bool corpseAtFeet = playerAbsorber != null
                            && !string.IsNullOrEmpty(playerAbsorber.nearestBody)
                            && playerAbsorber.nearestBody != "none";

        if (!corpseAtFeet)
        {
            interactWasHeld = false;
            interactHoldDuration = 0f;
            if (pressedThisFrame)
            {
                nearest.TriggerInteract();
            }
        }
        else
        {
            if (pressedThisFrame)
            {
                interactWasHeld = true;
                interactHoldDuration = 0f;
            }
            else if (interactWasHeld && heldNow)
            {
                interactHoldDuration += Time.unscaledDeltaTime;
            }
            else if (interactWasHeld && !heldNow)
            {
                bool wasQuickTap = interactHoldDuration < 0.25f;
                interactWasHeld = false;
                interactHoldDuration = 0f;
                if (wasQuickTap)
                {
                    nearest.TriggerInteract();
                }
            }
        }
    }

    WorldInteractable FindNearestActivePortal()
    {
        WorldInteractable best = null;
        float bestDistSq = float.MaxValue;
        bool hasBounds = playerCollider != null;
        Bounds pb = hasBounds ? playerCollider.bounds : default;
        Vector3 pPos = playerTransform.position;

        CheckSlot(leftPortal.interactable, hasBounds, pb, pPos, ref best, ref bestDistSq);
        CheckSlot(rightPortal.interactable, hasBounds, pb, pPos, ref best, ref bestDistSq);
        return best;
    }

    static void CheckSlot(
        WorldInteractable item,
        bool hasBounds,
        Bounds pb,
        Vector3 pPos,
        ref WorldInteractable best,
        ref float bestDistSq)
    {
        if (item == null || !item.interactableEnabled || !item.gameObject.activeInHierarchy) return;

        Vector3 itemPos = item.transform.position;
        Vector3 refPt = hasBounds
            ? new Vector3(
                Mathf.Clamp(itemPos.x, pb.min.x, pb.max.x),
                Mathf.Clamp(itemPos.y, pb.min.y, pb.max.y),
                0f)
            : new Vector3(pPos.x, pPos.y, 0f);

        float dx = itemPos.x - refPt.x;
        float dy = itemPos.y - refPt.y;
        float sq = dx * dx + dy * dy;
        float rSq = item.interactRadius * item.interactRadius;
        if (sq <= rSq && sq < bestDistSq)
        {
            best = item;
            bestDistSq = sq;
        }
    }

    void ChoosePortal(ArenaDescriptor targetArena)
    {
        if (transitioning || !portalsOpen) return;
        transitioning = true;
        portalsOpen = false;
        if (promptRoot != null) promptRoot.gameObject.SetActive(false);

        PlayPortalSound(1.06f);

        int nextRound = spawner != null ? Mathf.Max(1, spawner.CurrentRound) + 1 : pendingNextRound;
        int totalKills = spawner != null ? spawner.TotalKills : GameSaveData.SavedTotalKills;
        float hp = (playerCombat != null && !playerCombat.IsDead) ? playerCombat.health : -1f;

        GameSaveData.SaveProgress(nextRound, totalKills, hp, playerAbsorber);
        GameSaveData.SavedSceneName = targetArena.sceneName;

        StartCoroutine(FadeAndTransitionRoutine(targetArena, nextRound));
    }

    IEnumerator FadeAndTransitionRoutine(ArenaDescriptor targetArena, int nextRound)
    {
        bool bossNext = spawner != null && spawner.IsBossRound(nextRound);
        if (fadeCanvas != null) fadeCanvas.gameObject.SetActive(true);
        if (fadeTitleText != null)
        {
            fadeTitleText.text = $"{targetArena.displayTitle}  —  ROUND {nextRound}";
            fadeTitleText.color = bossNext ? new Color(1f, 0.44f, 0.32f, 1f) : targetArena.accentColor;
        }
        if (fadeSubText != null)
        {
            fadeSubText.text = bossNext ? "GIANT BOSS ENCOUNTER" : "PREPARE FOR BATTLE";
        }

        float t = 0f;
        const float fadeOutDur = 0.32f;
        while (t < fadeOutDur)
        {
            t += Time.unscaledDeltaTime;
            if (fadeGroup != null) fadeGroup.alpha = Mathf.Clamp01(t / fadeOutDur);
            yield return null;
        }
        if (fadeGroup != null) fadeGroup.alpha = 1f;

        yield return new WaitForSecondsRealtime(0.08f);
        GameMenuUI.TransitionToScene(targetArena.sceneName, preservePlayerState: false);
    }

    IEnumerator FadeInFromBlackRoutine()
    {
        // Only play fade-in when entering via gameplay transition (skip if Main Menu is covering the screen)
        if (GameMenuUI.ShouldHoldInitialSpawn)
        {
            if (fadeGroup != null) fadeGroup.alpha = 0f;
            if (fadeCanvas != null) fadeCanvas.gameObject.SetActive(false);
            yield break;
        }

        if (fadeCanvas != null) fadeCanvas.gameObject.SetActive(true);
        if (fadeTitleText != null) fadeTitleText.text = "";
        if (fadeSubText != null) fadeSubText.text = "";
        if (fadeGroup != null) fadeGroup.alpha = 1f;

        float t = 0f;
        const float fadeInDur = 0.28f;
        while (t < fadeInDur)
        {
            t += Time.unscaledDeltaTime;
            if (fadeGroup != null) fadeGroup.alpha = 1f - Mathf.Clamp01(t / fadeInDur);
            yield return null;
        }

        if (fadeGroup != null) fadeGroup.alpha = 0f;
        if (fadeCanvas != null) fadeCanvas.gameObject.SetActive(false);
    }

    // ==================== OVERLAY UI CONSTRUCTION ====================

    void BuildOverlayUI()
    {
        Font headingFont = GameFonts.Heading != null ? GameFonts.Heading : GameFonts.Fallback;

        var canvasGO = new GameObject("InfiniteLoopOverlay Canvas", typeof(Canvas), typeof(CanvasScaler));
        overlayCanvas = canvasGO.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 115; // above RoundUI (110), below ElementWheel (200) and GameMenuUI (300)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 1. Proximity Portal Prompt Card
        var cardGO = new GameObject("PortalPromptCard", typeof(RectTransform), typeof(Image));
        cardGO.transform.SetParent(canvasGO.transform, false);
        promptRoot = cardGO.GetComponent<RectTransform>();
        promptRoot.sizeDelta = new Vector2(410f, 74f);
        var cardBg = cardGO.GetComponent<Image>();
        cardBg.sprite = whiteSprite;
        cardBg.color = new Color(0.04f, 0.045f, 0.075f, 0.92f);
        cardBg.raycastTarget = false;

        var borderGO = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
        borderGO.transform.SetParent(promptRoot, false);
        var borderRT = borderGO.GetComponent<RectTransform>();
        borderRT.anchorMin = new Vector2(0f, 0f);
        borderRT.anchorMax = new Vector2(0f, 1f);
        borderRT.pivot = new Vector2(0f, 0.5f);
        borderRT.sizeDelta = new Vector2(5f, 0f);
        promptBorder = borderGO.GetComponent<Image>();
        promptBorder.sprite = whiteSprite;
        promptBorder.color = new Color(0.38f, 0.96f, 0.74f, 1f);
        promptBorder.raycastTarget = false;

        var badgeGO = new GameObject("KeyBadge", typeof(RectTransform), typeof(Image));
        badgeGO.transform.SetParent(promptRoot, false);
        var badgeRT = badgeGO.GetComponent<RectTransform>();
        badgeRT.anchorMin = badgeRT.anchorMax = new Vector2(0f, 0.5f);
        badgeRT.pivot = new Vector2(0.5f, 0.5f);
        badgeRT.anchoredPosition = new Vector2(36f, 0f);
        badgeRT.sizeDelta = new Vector2(42f, 42f);
        var badgeBg = badgeGO.GetComponent<Image>();
        badgeBg.sprite = whiteSprite;
        badgeBg.color = new Color(0.14f, 0.16f, 0.24f, 0.98f);
        badgeBg.raycastTarget = false;

        promptKeyBadge = CreateLabel("KeyText", badgeRT, 19, FontStyle.Bold, new Color(0.96f, 0.86f, 0.52f, 1f), TextAnchor.MiddleCenter, headingFont);
        StretchFull(promptKeyBadge.rectTransform);

        promptTitleText = CreateLabel("PromptTitle", promptRoot, 18, FontStyle.Bold, new Color(0.96f, 0.93f, 0.84f, 1f), TextAnchor.LowerLeft, headingFont);
        promptTitleText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
        promptTitleText.rectTransform.anchorMax = new Vector2(1f, 0.94f);
        promptTitleText.rectTransform.offsetMin = new Vector2(70f, 0f);
        promptTitleText.rectTransform.offsetMax = new Vector2(-14f, 0f);

        promptSubtitleText = CreateLabel("PromptSub", promptRoot, 14, FontStyle.Normal, new Color(0.72f, 0.78f, 0.88f, 0.95f), TextAnchor.UpperLeft, headingFont);
        promptSubtitleText.rectTransform.anchorMin = new Vector2(0f, 0.08f);
        promptSubtitleText.rectTransform.anchorMax = new Vector2(1f, 0.48f);
        promptSubtitleText.rectTransform.offsetMin = new Vector2(70f, 0f);
        promptSubtitleText.rectTransform.offsetMax = new Vector2(-14f, 0f);

        promptRoot.gameObject.SetActive(false);

        // 2. Top-Center Giant Boss Health Bar
        bossBarRoot = new GameObject("GiantBossHealthBar", typeof(RectTransform), typeof(Image));
        bossBarRoot.transform.SetParent(canvasGO.transform, false);
        var brt = bossBarRoot.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -64f);
        brt.sizeDelta = new Vector2(620f, 26f);

        var bossBg = bossBarRoot.GetComponent<Image>();
        bossBg.sprite = whiteSprite;
        bossBg.color = new Color(0.06f, 0.06f, 0.09f, 0.92f);
        bossBg.raycastTarget = false;

        var fillGO = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGO.transform.SetParent(brt, false);
        var frt = fillGO.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(3f, 3f);
        frt.offsetMax = new Vector2(-3f, -3f);
        bossBarFill = fillGO.GetComponent<Image>();
        bossBarFill.sprite = whiteSprite;
        bossBarFill.type = Image.Type.Filled;
        bossBarFill.fillMethod = Image.FillMethod.Horizontal;
        bossBarFill.color = new Color(0.90f, 0.24f, 0.24f, 1f);
        bossBarFill.raycastTarget = false;

        bossNameText = CreateLabel("BossName", brt, 16, FontStyle.Bold, new Color(1f, 0.78f, 0.66f, 1f), TextAnchor.MiddleCenter, headingFont);
        bossNameText.rectTransform.anchorMin = bossNameText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        bossNameText.rectTransform.pivot = new Vector2(0.5f, 0f);
        bossNameText.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        bossNameText.rectTransform.sizeDelta = new Vector2(620f, 24f);
        bossNameText.text = "FORGOTTEN GIANT";

        bossHpText = CreateLabel("BossHp", brt, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, headingFont);
        StretchFull(bossHpText.rectTransform);
        bossBarRoot.SetActive(false);

        // 3. Dedicated Transition Fade Canvas (above HUD/RoundUI)
        var fadeCanvasGO = new GameObject("InfiniteLoopFade Canvas", typeof(Canvas), typeof(CanvasScaler));
        fadeCanvas = fadeCanvasGO.GetComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 290;

        var fadeScaler = fadeCanvasGO.GetComponent<CanvasScaler>();
        fadeScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        fadeScaler.referenceResolution = new Vector2(1920f, 1080f);
        fadeScaler.matchWidthOrHeight = 0.5f;

        var fadeGO = new GameObject("FadeBackdrop", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        fadeGO.transform.SetParent(fadeCanvasGO.transform, false);
        var fadeRT = fadeGO.GetComponent<RectTransform>();
        StretchFull(fadeRT);
        fadeGroup = fadeGO.GetComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;

        var fadeImg = fadeGO.GetComponent<Image>();
        fadeImg.sprite = whiteSprite;
        fadeImg.color = new Color(0.02f, 0.02f, 0.035f, 1f);
        fadeImg.raycastTarget = false;

        Font displayFont = GameFonts.Display != null ? GameFonts.Display : headingFont;
        fadeTitleText = CreateLabel("FadeTitle", fadeRT, 52, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, displayFont);
        fadeTitleText.rectTransform.anchorMin = fadeTitleText.rectTransform.anchorMax = new Vector2(0.5f, 0.54f);
        fadeTitleText.rectTransform.sizeDelta = new Vector2(960f, 70f);

        fadeSubText = CreateLabel("FadeSub", fadeRT, 22, FontStyle.Bold, new Color(0.84f, 0.86f, 0.92f, 0.92f), TextAnchor.MiddleCenter, headingFont);
        fadeSubText.rectTransform.anchorMin = fadeSubText.rectTransform.anchorMax = new Vector2(0.5f, 0.46f);
        fadeSubText.rectTransform.sizeDelta = new Vector2(820f, 36f);

        fadeCanvasGO.SetActive(false);
    }

    static Text CreateLabel(string name, RectTransform parent, int size, FontStyle style, Color col, TextAnchor align, Font font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        var txt = go.GetComponent<Text>();
        txt.font = font;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.color = col;
        txt.alignment = align;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        var sh = go.GetComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return txt;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static Sprite CreateWhiteSprite()
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        sp.hideFlags = HideFlags.DontSave;
        return sp;
    }
}
