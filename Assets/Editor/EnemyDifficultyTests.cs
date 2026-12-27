using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode unit tests for the 3-tier Enemy Difficulty system (Normal, Hard, Extra Hard):
/// 1. One-time initial selection lock (cannot be changed after selection or via Settings Reset Defaults).
/// 2. Speed multiplier escalation across Normal, Hard, and Extra Hard.
/// 3. Speed &amp; stat scaling applied across EnemyAI, BatAI, RatAI, and BossCombatBrain.
/// </summary>
public class EnemyDifficultyTests
{
    readonly List<GameObject> tempObjects = new List<GameObject>();
    EnemyDifficultyTier savedTier;
    bool savedLocked;

    [SetUp]
    public void SetUp()
    {
        savedTier = GameSettings.DifficultyTier;
        savedLocked = GameSettings.IsEnemyDifficultyLocked;
        GameSettings.ResetEnemyDifficultyForFreshSave();
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = tempObjects.Count - 1; i >= 0; i--)
        {
            if (tempObjects[i] != null)
                Object.DestroyImmediate(tempObjects[i]);
        }
        tempObjects.Clear();

        GameSettings.ResetEnemyDifficultyForFreshSave();
        if (savedLocked)
        {
            GameSettings.TrySelectInitialDifficulty(savedTier, lockImmediately: true);
        }
        else
        {
            GameSettings.TrySelectInitialDifficulty(savedTier, lockImmediately: false);
        }
    }

    GameObject CreateTempObject(string name)
    {
        var go = new GameObject(name);
        tempObjects.Add(go);
        return go;
    }

    [Test]
    public void DifficultyTiers_EveryTierIncreasesEnemySpeedAndScalesMonotonically()
    {
        float normalSpeed = GameSettings.GetDifficultySpeedMult(EnemyDifficultyTier.Normal);
        float hardSpeed = GameSettings.GetDifficultySpeedMult(EnemyDifficultyTier.Hard);
        float extraHardSpeed = GameSettings.GetDifficultySpeedMult(EnemyDifficultyTier.ExtraHard);

        Assert.Greater(normalSpeed, 1.0f, "Normal difficulty should increase enemy speed above 1.0x.");
        Assert.Greater(hardSpeed, normalSpeed, "Hard difficulty should be faster than Normal.");
        Assert.Greater(extraHardSpeed, hardSpeed, "Extra Hard difficulty should be faster than Hard.");

        Assert.AreEqual("NORMAL", GameSettings.GetDifficultyLabel(EnemyDifficultyTier.Normal));
        Assert.AreEqual("HARD", GameSettings.GetDifficultyLabel(EnemyDifficultyTier.Hard));
        Assert.AreEqual("EXTRA HARD", GameSettings.GetDifficultyLabel(EnemyDifficultyTier.ExtraHard));
    }

    [Test]
    public void DifficultySelection_LocksAfterInitialSelectionAndIgnoresSubsequentChanges()
    {
        Assert.IsFalse(GameSettings.IsEnemyDifficultyLocked);
        Assert.AreEqual(EnemyDifficultyTier.Normal, GameSettings.DifficultyTier);

        bool firstPick = GameSettings.TrySelectInitialDifficulty(EnemyDifficultyTier.Hard, lockImmediately: true);
        Assert.IsTrue(firstPick);
        Assert.IsTrue(GameSettings.IsEnemyDifficultyLocked);
        Assert.AreEqual(EnemyDifficultyTier.Hard, GameSettings.DifficultyTier);
        Assert.AreEqual(GameSettings.GetDifficultyMultiplier(EnemyDifficultyTier.Hard), GameSettings.EnemyDifficulty, 0.0001f);

        // Subsequent selection attempts must be rejected
        bool secondPick = GameSettings.TrySelectInitialDifficulty(EnemyDifficultyTier.ExtraHard, lockImmediately: true);
        Assert.IsFalse(secondPick);
        Assert.AreEqual(EnemyDifficultyTier.Hard, GameSettings.DifficultyTier);

        // Direct float setter must also be ignored once locked
        GameSettings.EnemyDifficulty = GameSettings.GetDifficultyMultiplier(EnemyDifficultyTier.Normal);
        Assert.AreEqual(EnemyDifficultyTier.Hard, GameSettings.DifficultyTier);

        // Settings ResetAllDefaults must NOT unlock or revert the locked difficulty
        GameSettings.ResetAllDefaults();
        Assert.IsTrue(GameSettings.IsEnemyDifficultyLocked);
        Assert.AreEqual(EnemyDifficultyTier.Hard, GameSettings.DifficultyTier);

        // Starting a new game via SelectDifficultyForNewGame allows choosing a new difficulty and locks it
        GameSettings.SelectDifficultyForNewGame(EnemyDifficultyTier.ExtraHard);
        Assert.IsTrue(GameSettings.IsEnemyDifficultyLocked);
        Assert.AreEqual(EnemyDifficultyTier.ExtraHard, GameSettings.DifficultyTier);
        Assert.AreEqual(GameSettings.GetDifficultyMultiplier(EnemyDifficultyTier.ExtraHard), GameSettings.EnemyDifficulty, 0.0001f);
    }

    [Test]
    public void ApplyDifficultyTuning_IncreasesSpeedAcrossAllEnemyAITypesAndBosses()
    {
        float hardMult = GameSettings.GetDifficultyMultiplier(EnemyDifficultyTier.Hard);
        float extraMult = GameSettings.GetDifficultyMultiplier(EnemyDifficultyTier.ExtraHard);
        float expectedHardSpeed = GameSettings.ComputeDifficultySpeedMult(hardMult);
        float expectedExtraSpeed = GameSettings.ComputeDifficultySpeedMult(extraMult);

        // EnemyAI
        var soldierGO = CreateTempObject("TestSoldier");
        soldierGO.AddComponent<Rigidbody>();
        soldierGO.AddComponent<BoxCollider>();
        var soldierEnemy = soldierGO.AddComponent<Enemy>();
        var soldierAI = soldierGO.AddComponent<EnemyAI>();
        soldierAI.walkSpeed = 4.0f;
        soldierAI.walkAccel = 20.0f;
        soldierAI.dashSpeed = 10.0f;
        soldierEnemy.ApplyDifficultyTuning(hardMult);
        Assert.AreEqual(4.0f * expectedHardSpeed, soldierAI.walkSpeed, 0.001f);
        Assert.AreEqual(20.0f * expectedHardSpeed, soldierAI.walkAccel, 0.001f);
        Assert.Greater(soldierAI.dashSpeed, 10.0f);

        // BatAI
        var batGO = CreateTempObject("TestBat");
        batGO.AddComponent<Rigidbody>();
        batGO.AddComponent<BoxCollider>();
        var batEnemy = batGO.AddComponent<Enemy>();
        var batAI = batGO.AddComponent<BatAI>();
        batAI.flySpeed = 7.0f;
        batAI.diveSpeed = 12.0f;
        batEnemy.ApplyDifficultyTuning(extraMult);
        Assert.AreEqual(7.0f * expectedExtraSpeed, batAI.flySpeed, 0.001f);
        Assert.Greater(batAI.diveSpeed, 12.0f);

        // RatAI
        var ratGO = CreateTempObject("TestRat");
        ratGO.AddComponent<Rigidbody>();
        ratGO.AddComponent<BoxCollider>();
        var ratEnemy = ratGO.AddComponent<Enemy>();
        var ratAI = ratGO.AddComponent<RatAI>();
        ratAI.surfaceRunSpeed = 5.0f;
        ratAI.burrowSpeed = 8.0f;
        ratEnemy.ApplyDifficultyTuning(extraMult);
        Assert.AreEqual(5.0f * expectedExtraSpeed, ratAI.surfaceRunSpeed, 0.001f);
        Assert.AreEqual(8.0f * expectedExtraSpeed, ratAI.burrowSpeed, 0.001f);

        // BossCombatBrain
        var bossGO = CreateTempObject("TestBoss");
        bossGO.AddComponent<Rigidbody>();
        bossGO.AddComponent<BoxCollider>();
        var bossEnemy = bossGO.AddComponent<Enemy>();
        var bossBrain = BossCombatBrain.AttachToBoss(
            bossEnemy,
            bossName: "Test Giant",
            scaleMultiplier: 1.5f,
            baseHpMultiplier: 6.0f,
            difficulty: extraMult,
            bossColor: Color.red,
            enrageSpeaker: "BOSS",
            enrageLine: "Roar!");
        Assert.IsNotNull(bossBrain);
        Assert.AreEqual(6.2f * expectedExtraSpeed, bossBrain.walkSpeed, 0.001f);
        Assert.Greater(bossBrain.dashSpeed, 19.5f);
    }
}
