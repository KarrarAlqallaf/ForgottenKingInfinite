using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// EditMode unit &amp; scene-wiring tests for the Infinite 3-Arena Loop:
/// 1. EnemySpeedScaler compound per-round multiplier &amp; ceiling clamping.
/// 2. Idempotent speed scaling across EnemyAI, BatAI, RatAI, and BossCombatBrain.
/// 3. InfiniteLoopController 3-arena remaining-portal selection topology.
/// 4. SpawnController per-round enemy count escalation and every-7-rounds Giant Boss cadence.
/// 5. Build Settings &amp; GameSystems serialized component wiring across Arena 1, Arena 2, and Arena 3.
/// </summary>
public class InfiniteLoopAndSpeedScalerTests
{
    readonly List<GameObject> tempObjects = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = tempObjects.Count - 1; i >= 0; i--)
        {
            if (tempObjects[i] != null)
            {
                Object.DestroyImmediate(tempObjects[i]);
            }
        }
        tempObjects.Clear();
    }

    GameObject CreateTempObject(string name)
    {
        var go = new GameObject(name);
        tempObjects.Add(go);
        return go;
    }

    [Test]
    public void EnemySpeedScaler_EvaluateMultiplier_ClimbsEachRoundAndClampsAtCeiling()
    {
        var go = CreateTempObject("TestGameSystems");
        var scaler = go.AddComponent<EnemySpeedScaler>();
        scaler.baseSpeedMultiplier = 1.0f;
        scaler.speedMultiplierPerRound = 1.10f;
        scaler.enableSpeedCeiling = true;
        scaler.maxSpeedMultiplier = 1.50f;

        float r1 = scaler.EvaluateMultiplier(1);
        float r2 = scaler.EvaluateMultiplier(2);
        float r3 = scaler.EvaluateMultiplier(3);
        float r20 = scaler.EvaluateMultiplier(20);

        Assert.AreEqual(1.0f, r1, 0.0001f);
        Assert.Greater(r2, r1);
        Assert.Greater(r3, r2);
        Assert.AreEqual(1.10f, r2, 0.0001f);
        Assert.AreEqual(1.21f, r3, 0.0001f);
        Assert.AreEqual(1.50f, r20, 0.0001f);
        Assert.IsTrue(scaler.isAtCeiling);

        scaler.enableSpeedCeiling = false;
        float uncapped = scaler.EvaluateMultiplier(20);
        Assert.Greater(uncapped, 1.50f);
        Assert.IsFalse(scaler.isAtCeiling);
    }

    [Test]
    public void EnemySpeedScaler_ApplyToEnemy_ScalesAllAITypesWithoutDoubleScaling()
    {
        var sys = CreateTempObject("TestGameSystems");
        var scaler = sys.AddComponent<EnemySpeedScaler>();
        scaler.baseSpeedMultiplier = 1.0f;
        scaler.speedMultiplierPerRound = 1.25f;
        scaler.enableSpeedCeiling = true;
        scaler.maxSpeedMultiplier = 2.0f;

        // 1. BatAI enemy
        var batGO = CreateTempObject("TestBat");
        batGO.AddComponent<Rigidbody>();
        batGO.AddComponent<BoxCollider>();
        var batEnemy = batGO.AddComponent<Enemy>();
        var batAI = batGO.AddComponent<BatAI>();
        batAI.flySpeed = 8.0f;

        scaler.ApplyToEnemy(batEnemy, 2); // 1.25x
        Assert.AreEqual(10.0f, batAI.flySpeed, 0.001f);

        // Calling again at the same round must NOT double-scale
        scaler.ApplyToEnemy(batEnemy, 2);
        Assert.AreEqual(10.0f, batAI.flySpeed, 0.001f);

        // 2. RatAI enemy
        var ratGO = CreateTempObject("TestRat");
        ratGO.AddComponent<Rigidbody>();
        ratGO.AddComponent<BoxCollider>();
        var ratEnemy = ratGO.AddComponent<Enemy>();
        var ratAI = ratGO.AddComponent<RatAI>();
        ratAI.surfaceRunSpeed = 6.0f;
        ratAI.burrowSpeed = 8.0f;

        scaler.ApplyToEnemy(ratEnemy, 2); // 1.25x
        Assert.AreEqual(7.5f, ratAI.surfaceRunSpeed, 0.001f);
        Assert.AreEqual(10.0f, ratAI.burrowSpeed, 0.001f);

        // 3. BossCombatBrain enemy (clamped at 2.0x ceiling on high round)
        var bossGO = CreateTempObject("TestBoss");
        bossGO.AddComponent<Rigidbody>();
        bossGO.AddComponent<BoxCollider>();
        var bossEnemy = bossGO.AddComponent<Enemy>();
        var bossBrain = bossGO.AddComponent<BossCombatBrain>();
        bossBrain.walkSpeed = 6.0f;

        scaler.ApplyToEnemy(bossEnemy, 30); // Clamped to 2.0x ceiling
        Assert.AreEqual(12.0f, bossBrain.walkSpeed, 0.001f);
    }

    [Test]
    public void InfiniteLoopController_GetRemainingArenas_AlwaysReturnsOtherTwoArenas()
    {
        InfiniteLoopController.GetRemainingArenas("Arena 1", out var l1, out var r1);
        Assert.AreEqual("Arena 2", l1.sceneName);
        Assert.AreEqual("Arena 3", r1.sceneName);

        InfiniteLoopController.GetRemainingArenas("Arena 2", out var l2, out var r2);
        Assert.AreEqual("Arena 1", l2.sceneName);
        Assert.AreEqual("Arena 3", r2.sceneName);

        InfiniteLoopController.GetRemainingArenas("Arena 3", out var l3, out var r3);
        Assert.AreEqual("Arena 1", l3.sceneName);
        Assert.AreEqual("Arena 2", r3.sceneName);

        // Randomized assignment must always cover the exact two remaining arenas without repeats
        foreach (string current in new[] { "Arena 1", "Arena 2", "Arena 3" })
        {
            for (int trial = 0; trial < 10; trial++)
            {
                InfiniteLoopController.GetRandomizedRemainingArenas(current, out var rl, out var rr);
                Assert.AreNotEqual(current, rl.sceneName);
                Assert.AreNotEqual(current, rr.sceneName);
                Assert.AreNotEqual(rl.sceneName, rr.sceneName);
            }
        }
    }

    [Test]
    public void SpawnController_RoundCountsAndEverySevenRoundsBossCadence()
    {
        var go = CreateTempObject("TestSpawner");
        var spawner = go.AddComponent<SpawnController>();
        spawner.firstRoundCount = 3;
        spawner.enemiesAddedPerRound = 1;
        spawner.maxEnemiesPerRound = 30;
        spawner.bossRoundInterval = 7;

        for (int r = 1; r <= 15; r++)
        {
            if (r > 1)
            {
                Assert.Greater(spawner.GetEnemyCountForRound(r), spawner.GetEnemyCountForRound(r - 1));
            }
            bool expectedBoss = (r % 7 == 0);
            Assert.AreEqual(expectedBoss, spawner.IsBossRound(r), $"Round {r} boss state mismatch");
        }

        Assert.AreEqual(30, spawner.GetEnemyCountForRound(100));
    }

    [Test]
    public void BuildSettingsAndArenaScenes_HaveOnlyThreeArenasEnabledAndWiredGameSystems()
    {
        var enabledScenes = new List<string>();
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.enabled) enabledScenes.Add(s.path);
        }

        Assert.AreEqual(3, enabledScenes.Count, "Only the 3 Arena scenes should be enabled in Build Settings.");
        Assert.AreEqual("Assets/Scenes/Arena 1.unity", enabledScenes[0]);
        Assert.AreEqual("Assets/Scenes/Arena 2.unity", enabledScenes[1]);
        Assert.AreEqual("Assets/Scenes/Arena 3.unity", enabledScenes[2]);

        foreach (string scenePath in enabledScenes)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), $"Failed to open {scenePath}");

            var gameSystems = GameObject.Find("GameSystems");
            Assert.IsNotNull(gameSystems, $"Missing GameSystems in {scenePath}");

            var spawner = gameSystems.GetComponent<SpawnController>();
            var scaler = gameSystems.GetComponent<EnemySpeedScaler>();
            var loop = gameSystems.GetComponent<InfiniteLoopController>();

            Assert.IsNotNull(spawner, $"Missing SpawnController on GameSystems in {scenePath}");
            Assert.IsNotNull(scaler, $"Missing EnemySpeedScaler on GameSystems in {scenePath}");
            Assert.IsNotNull(loop, $"Missing InfiniteLoopController on GameSystems in {scenePath}");
            Assert.AreSame(scaler, spawner.speedScaler, $"SpawnController.speedScaler not wired in {scenePath}");
            Assert.IsFalse(spawner.autoAdvanceRounds, $"autoAdvanceRounds must be false in {scenePath}");
            Assert.AreEqual(7, spawner.bossRoundInterval, $"bossRoundInterval must be 7 in {scenePath}");
        }
    }
}
