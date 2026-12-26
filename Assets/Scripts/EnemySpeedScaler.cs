using UnityEngine;

/// <summary>
/// Per-round enemy movement speed multiplier with an upper ceiling, designed to live on
/// the scene's <c>GameSystems</c> GameObject alongside <see cref="SpawnController"/>.
///
/// Scales locomotion speeds across all active enemy AI types (<see cref="EnemyAI"/>,
/// <see cref="BatAI"/>, <see cref="RatAI"/>, and <see cref="BossCombatBrain"/>) idempotently
/// so enemies grow faster every round without ever exceeding <see cref="maxSpeedMultiplier"/>.
/// </summary>
public class EnemySpeedScaler : MonoBehaviour
{
    public static EnemySpeedScaler Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Round Speed Multiplier")]
    [Tooltip("Baseline movement speed multiplier on Round 1 (1.0 = prefab baseline speed).")]
    [Min(0.1f)] public float baseSpeedMultiplier = 1.0f;

    [Tooltip("Compound speed multiplier applied each round after Round 1 (e.g. 1.06 = +6% faster per round).")]
    [Min(1.0f)] public float speedMultiplierPerRound = 1.06f;

    [Header("Speed Ceiling")]
    [Tooltip("When enabled, clamps the total speed multiplier so enemies never exceed maxSpeedMultiplier.")]
    public bool enableSpeedCeiling = true;

    [Tooltip("Maximum total speed multiplier ceiling (e.g. 2.0 = 2x baseline enemy speed).")]
    [Min(0.1f)] public float maxSpeedMultiplier = 2.0f;

    [Header("Debug (Read-Only)")]
    public int lastEvaluatedRound = 1;
    public float currentEffectiveMultiplier = 1.0f;
    public bool isAtCeiling;

    void Awake()
    {
        if (Instance == null) Instance = this;
        EvaluateMultiplier(1);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// Evaluates the effective enemy speed multiplier for a 1-based round, applying
    /// per-round compound scaling and clamping to <see cref="maxSpeedMultiplier"/> when enabled.
    /// </summary>
    public float EvaluateMultiplier(int round)
    {
        int clampedRound = Mathf.Max(1, round);
        int roundsPastFirst = clampedRound - 1;
        float baseMult = Mathf.Max(0.1f, baseSpeedMultiplier);
        float step = Mathf.Max(1.0f, speedMultiplierPerRound);

        float raw = baseMult * Mathf.Pow(step, roundsPastFirst);
        if (enableSpeedCeiling)
        {
            float ceiling = Mathf.Max(baseMult, maxSpeedMultiplier);
            isAtCeiling = raw >= ceiling - 0.0001f;
            currentEffectiveMultiplier = Mathf.Min(raw, ceiling);
        }
        else
        {
            isAtCeiling = false;
            currentEffectiveMultiplier = raw;
        }

        lastEvaluatedRound = clampedRound;
        return currentEffectiveMultiplier;
    }

    /// <summary>
    /// Applies the speed multiplier for <paramref name="round"/> to all locomotion AI components
    /// present on <paramref name="enemy"/>. Safe to call multiple times on the same enemy (idempotent).
    /// </summary>
    public float ApplyToEnemy(Enemy enemy, int round)
    {
        float mult = EvaluateMultiplier(round);
        if (enemy == null) return mult;

        var state = enemy.GetComponent<EnemySpeedScaleState>();
        if (state == null)
        {
            state = enemy.gameObject.AddComponent<EnemySpeedScaleState>();
            state.hideFlags = HideFlags.HideInInspector;
        }

        state.ApplyMultiplier(enemy.gameObject, mult);
        return mult;
    }
}

/// <summary>
/// Caches unscaled baseline movement speeds per AI component on an enemy instance so
/// <see cref="EnemySpeedScaler.ApplyToEnemy"/> never double-scales an enemy, even when
/// <see cref="BossCombatBrain"/> is attached after spawn.
/// </summary>
public class EnemySpeedScaleState : MonoBehaviour
{
    public float LastAppliedMultiplier { get; private set; } = 1.0f;

    bool hasEnemyAIBase;
    float baseWalkSpeed;
    float baseWalkAccel;
    float baseDashSpeed;

    bool hasBatBase;
    float baseFlySpeed;
    float baseFlyAccel;
    float baseDiveSpeed;

    bool hasRatBase;
    float baseSurfaceRunSpeed;
    float baseSurfaceAccel;
    float baseBurrowSpeed;

    bool hasBossBase;
    float baseBossWalkSpeed;
    float baseBossWalkAccel;
    float baseBossDashSpeed;

    public void ApplyMultiplier(GameObject target, float mult)
    {
        if (target == null) return;
        float m = Mathf.Max(0.1f, mult);
        LastAppliedMultiplier = m;

        var ai = target.GetComponent<EnemyAI>();
        if (ai != null)
        {
            if (!hasEnemyAIBase)
            {
                baseWalkSpeed = ai.walkSpeed;
                baseWalkAccel = ai.walkAccel;
                baseDashSpeed = ai.dashSpeed;
                hasEnemyAIBase = true;
            }
            ai.walkSpeed = baseWalkSpeed * m;
            ai.walkAccel = baseWalkAccel * m;
            ai.dashSpeed = baseDashSpeed * Mathf.Lerp(1f, m, 0.75f);
        }

        var bat = target.GetComponent<BatAI>();
        if (bat != null)
        {
            if (!hasBatBase)
            {
                baseFlySpeed = bat.flySpeed;
                baseFlyAccel = bat.flyAccel;
                baseDiveSpeed = bat.diveSpeed;
                hasBatBase = true;
            }
            bat.flySpeed = baseFlySpeed * m;
            bat.flyAccel = baseFlyAccel * m;
            bat.diveSpeed = baseDiveSpeed * Mathf.Lerp(1f, m, 0.75f);
        }

        var rat = target.GetComponent<RatAI>();
        if (rat != null)
        {
            if (!hasRatBase)
            {
                baseSurfaceRunSpeed = rat.surfaceRunSpeed;
                baseSurfaceAccel = rat.surfaceAccel;
                baseBurrowSpeed = rat.burrowSpeed;
                hasRatBase = true;
            }
            rat.surfaceRunSpeed = baseSurfaceRunSpeed * m;
            rat.surfaceAccel = baseSurfaceAccel * m;
            rat.burrowSpeed = baseBurrowSpeed * m;
        }

        var boss = target.GetComponent<BossCombatBrain>();
        if (boss != null)
        {
            if (!hasBossBase)
            {
                baseBossWalkSpeed = boss.walkSpeed;
                baseBossWalkAccel = boss.walkAccel;
                baseBossDashSpeed = boss.dashSpeed;
                hasBossBase = true;
            }
            boss.walkSpeed = baseBossWalkSpeed * m;
            boss.walkAccel = baseBossWalkAccel * m;
            boss.dashSpeed = baseBossDashSpeed * Mathf.Lerp(1f, m, 0.70f);
        }
    }
}
