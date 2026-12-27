using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces Arena 2's graybox boundary walls (<c>leftWall</c>, <c>rightWall</c>, <c>topWall</c>)
/// with multi-layered, billowing magical twilight clouds and drifting arcane stardust.
///
/// Safety guarantees:
/// - Never moves, renames, reparents, or modifies any wall <see cref="BoxCollider"/>, layer,
///   or child waypoint (<c>Entry_*</c>), keeping physics, wall-jump, BatAI, and A* 100% intact.
/// - Only toggles <see cref="MeshRenderer.enabled"/> off on the boundary wall cubes.
/// - Builds visual-only Layer-0 quads and particles with <see cref="HideFlags.DontSave"/> so
///   it works seamlessly in both Edit Mode and Play Mode without bloating scene files.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ArenaMagicalCloudWalls : MonoBehaviour
{
    public const string TargetSceneName = "Arena 2";

    public static ArenaMagicalCloudWalls Instance { get; private set; }
    static bool sceneHookRegistered;

    [Header("Scope")]
    [Tooltip("When false, only activates inside Arena 2 (safe if Arena 2 is cloned for story scenes).")]
    public bool forceInAnyScene = false;

    [Header("Magical Twilight Cloud Palette")]
    public Color shadowColor = new Color(0.06f, 0.09f, 0.24f, 1f);
    public Color midColor    = new Color(0.20f, 0.34f, 0.68f, 1f);
    public Color rimColor    = new Color(0.64f, 0.89f, 1.00f, 1f);
    public Color auroraColor = new Color(0.60f, 0.38f, 1.00f, 1f);
    public Color sparkColor  = new Color(0.86f, 0.96f, 1.00f, 1f);

    [Header("Cloud Motion & Glow")]
    [Range(0.08f, 0.6f)] public float cloudScale = 0.22f;
    [Range(0f, 1.5f)]    public float driftSpeed = 0.34f;
    [Range(0f, 1.5f)]    public float billowSpeed = 0.28f;
    [Range(0f, 3.5f)]    public float rimGlow = 1.55f;
    [Range(0f, 2.0f)]    public float auroraIntensity = 0.72f;
    [Range(0f, 4.0f)]    public float sparkIntensity = 2.15f;

    [Header("Drifting Stardust & Mist Particles")]
    public bool enableParticles = true;
    [Range(0f, 2f)] public float particleDensity = 1.0f;

    const string VisualRootName = "__MagicalCloudWallsVisuals";

    readonly List<MeshRenderer> hiddenWallRenderers = new List<MeshRenderer>();
    readonly List<Material> createdMaterials = new List<Material>();
    readonly List<Texture2D> createdTextures = new List<Texture2D>();
    GameObject visualRoot;
    bool rebuildQueued;

    static readonly int P_ShadowColor     = Shader.PropertyToID("_ShadowColor");
    static readonly int P_MidColor        = Shader.PropertyToID("_MidColor");
    static readonly int P_RimColor        = Shader.PropertyToID("_RimColor");
    static readonly int P_AuroraColor     = Shader.PropertyToID("_AuroraColor");
    static readonly int P_SparkColor      = Shader.PropertyToID("_SparkColor");
    static readonly int P_WallDimensions  = Shader.PropertyToID("_WallDimensions");
    static readonly int P_EndFade         = Shader.PropertyToID("_EndFade");
    static readonly int P_Seed            = Shader.PropertyToID("_Seed");
    static readonly int P_CloudScale      = Shader.PropertyToID("_CloudScale");
    static readonly int P_DriftSpeed      = Shader.PropertyToID("_DriftSpeed");
    static readonly int P_BillowSpeed     = Shader.PropertyToID("_BillowSpeed");
    static readonly int P_EdgeReach       = Shader.PropertyToID("_EdgeReach");
    static readonly int P_EdgeBillow      = Shader.PropertyToID("_EdgeBillow");
    static readonly int P_EdgeSoftness    = Shader.PropertyToID("_EdgeSoftness");
    static readonly int P_Opacity         = Shader.PropertyToID("_Opacity");
    static readonly int P_RimGlow         = Shader.PropertyToID("_RimGlow");
    static readonly int P_AuroraIntensity = Shader.PropertyToID("_AuroraIntensity");
    static readonly int P_SparkDensity    = Shader.PropertyToID("_SparkDensity");
    static readonly int P_SparkIntensity  = Shader.PropertyToID("_SparkIntensity");

    enum WallSide { Left, Right, Top }

    struct LayerSpec
    {
        public string name;
        public float z;
        public float thickness;
        public float inwardOverlap;
        public float scaleMult;
        public float driftMult;
        public float billowMult;
        public float edgeReach;
        public float edgeBillow;
        public float edgeSoftness;
        public float opacity;
        public float rimMult;
        public float auroraMult;
        public float sparkMult;
        public float shadowDim;
        public float seedOffset;
        public int sortingOrder;
    }

    static readonly LayerSpec[] DepthLayers =
    {
        // Deep outer twilight storm-cloud bank behind the arena plane (adds rich parallax & hides void)
        new LayerSpec
        {
            name = "BackBank",
            z = 2.25f,
            thickness = 15.0f,
            inwardOverlap = 1.6f,
            scaleMult = 0.78f,
            driftMult = 0.55f,
            billowMult = 0.75f,
            edgeReach = 0.72f,
            edgeBillow = 0.24f,
            edgeSoftness = 0.19f,
            opacity = 0.98f,
            rimMult = 0.55f,
            auroraMult = 0.55f,
            sparkMult = 0.50f,
            shadowDim = 0.76f,
            seedOffset = 1.7f,
            sortingOrder = -4
        },
        // Main billowing magical cloud barrier aligned right along the physical wall collider
        new LayerSpec
        {
            name = "MainCloud",
            z = 0.35f,
            thickness = 10.5f,
            inwardOverlap = 1.45f,
            scaleMult = 1.00f,
            driftMult = 1.00f,
            billowMult = 1.00f,
            edgeReach = 0.70f,
            edgeBillow = 0.26f,
            edgeSoftness = 0.16f,
            opacity = 0.94f,
            rimMult = 1.00f,
            auroraMult = 1.00f,
            sparkMult = 1.00f,
            shadowDim = 1.00f,
            seedOffset = 11.3f,
            sortingOrder = 2
        },
        // Soft ethereal mist veil slightly in front of z=0 for 2.5D atmospheric depth
        new LayerSpec
        {
            name = "FrontVeil",
            z = -0.95f,
            thickness = 7.2f,
            inwardOverlap = 1.85f,
            scaleMult = 1.28f,
            driftMult = -1.15f,
            billowMult = 1.25f,
            edgeReach = 0.56f,
            edgeBillow = 0.30f,
            edgeSoftness = 0.24f,
            opacity = 0.46f,
            rimMult = 0.85f,
            auroraMult = 0.80f,
            sparkMult = 1.15f,
            shadowDim = 1.12f,
            seedOffset = 23.9f,
            sortingOrder = 14
        }
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        sceneHookRegistered = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        if (!sceneHookRegistered)
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            sceneHookRegistered = true;
        }
        EnsureInActiveScene();
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInActiveScene();
    }

    static void EnsureInActiveScene()
    {
        var active = SceneManager.GetActiveScene();
        if (!active.IsValid() || !string.Equals(active.name, TargetSceneName, StringComparison.OrdinalIgnoreCase))
            return;

        var existing = UnityEngine.Object.FindAnyObjectByType<ArenaMagicalCloudWalls>();
        if (existing != null)
        {
            Instance = existing;
            existing.Rebuild();
            return;
        }

        var go = new GameObject("MagicalCloudWalls");
        Instance = go.AddComponent<ArenaMagicalCloudWalls>();
    }

    bool ShouldActivateInScene()
    {
        if (forceInAnyScene) return true;
        var s = gameObject.scene;
        return s.IsValid() && string.Equals(s.name, TargetSceneName, StringComparison.OrdinalIgnoreCase);
    }

    void OnEnable()
    {
        if (!ShouldActivateInScene()) return;
        if (Application.isPlaying) Instance = this;
        Rebuild();
    }

    void OnDisable()
    {
        CleanupVisuals(restoreWallMeshes: false);
        if (Instance == this) Instance = null;
    }

    void OnDestroy()
    {
        CleanupVisuals(restoreWallMeshes: false);
        if (Instance == this) Instance = null;
    }

    [ContextMenu("Restore Original Wall Meshes")]
    public void RestoreOriginalWallMeshes()
    {
        CleanupVisuals(restoreWallMeshes: true);
    }

    void OnValidate()
    {
        rebuildQueued = true;
    }

    void Update()
    {
        if (rebuildQueued)
        {
            rebuildQueued = false;
            if (isActiveAndEnabled && ShouldActivateInScene())
                Rebuild();
        }
    }

    [ContextMenu("Rebuild Magical Cloud Walls")]
    public void Rebuild()
    {
        if (!ShouldActivateInScene()) return;

        CleanupVisuals(restoreWallMeshes: false);

        Shader cloudShader = Resources.Load<Shader>("Shaders/MagicalCloudWall")
                             ?? Shader.Find("ForgottenKing/MagicalCloudWall");
        if (cloudShader == null)
        {
            Debug.LogWarning("[ArenaMagicalCloudWalls] Shader 'ForgottenKing/MagicalCloudWall' not found.");
            return;
        }

        visualRoot = new GameObject(VisualRootName);
        visualRoot.hideFlags = HideFlags.DontSave;
        visualRoot.layer = 0;
        visualRoot.transform.SetParent(transform, false);
        visualRoot.transform.position = Vector3.zero;
        visualRoot.transform.rotation = Quaternion.identity;
        visualRoot.transform.localScale = Vector3.one;

        // Locate Arena 2's boundary walls non-destructively
        BoxCollider leftWall  = FindWallCollider("leftWall");
        BoxCollider rightWall = FindWallCollider("rightWall");
        BoxCollider topWall   = FindWallCollider("topWall");

        if (leftWall != null)
        {
            HideWallMesh(leftWall);
            BuildCloudWall(WallSide.Left, leftWall.bounds, cloudShader, seedBase: 10f);
        }

        if (rightWall != null)
        {
            HideWallMesh(rightWall);
            BuildCloudWall(WallSide.Right, rightWall.bounds, cloudShader, seedBase: 47f);
        }

        if (topWall != null)
        {
            HideWallMesh(topWall);
            BuildCloudWall(WallSide.Top, topWall.bounds, cloudShader, seedBase: 83f);
        }
    }

    static BoxCollider FindWallCollider(string wallName)
    {
        var go = GameObject.Find(wallName);
        if (go != null)
        {
            var col = go.GetComponent<BoxCollider>();
            if (col != null) return col;
        }
        return null;
    }

    void HideWallMesh(BoxCollider col)
    {
        if (col == null) return;
        var mr = col.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.enabled = false;
            if (!hiddenWallRenderers.Contains(mr))
                hiddenWallRenderers.Add(mr);
        }
    }

    void BuildCloudWall(WallSide side, Bounds bounds, Shader cloudShader, float seedBase)
    {
        var wallGroup = new GameObject("CloudWall_" + side);
        wallGroup.hideFlags = HideFlags.DontSave;
        wallGroup.layer = 0;
        wallGroup.transform.SetParent(visualRoot.transform, false);

        // Extend slightly past corners so the side walls and ceiling merge into a seamless cloud canopy
        float spanLength;
        Vector2 edgeDir;
        if (side == WallSide.Top)
        {
            spanLength = bounds.size.x + 28f;
            edgeDir = new Vector2(0f, -1f);
        }
        else
        {
            spanLength = bounds.size.y + 15f;
            edgeDir = (side == WallSide.Left) ? new Vector2(1f, 0f) : new Vector2(-1f, 0f);
        }

        for (int i = 0; i < DepthLayers.Length; i++)
        {
            LayerSpec layer = DepthLayers[i];

            float quadW, quadH;
            Vector3 center;

            if (side == WallSide.Left)
            {
                float innerX = bounds.max.x + layer.inwardOverlap;
                quadW = layer.thickness;
                quadH = spanLength;
                // Center slightly higher to merge cleanly into the top cloud bank, while extending below the floor
                float centerY = bounds.center.y + 1.5f;
                center = new Vector3(innerX - quadW * 0.5f, centerY, layer.z);
            }
            else if (side == WallSide.Right)
            {
                float innerX = bounds.min.x - layer.inwardOverlap;
                quadW = layer.thickness;
                quadH = spanLength;
                float centerY = bounds.center.y + 1.5f;
                center = new Vector3(innerX + quadW * 0.5f, centerY, layer.z);
            }
            else // Top
            {
                float innerY = bounds.min.y - layer.inwardOverlap;
                quadW = spanLength;
                quadH = layer.thickness;
                center = new Vector3(bounds.center.x, innerY + quadH * 0.5f, layer.z);
            }

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = side + "_" + layer.name;
            quad.hideFlags = HideFlags.DontSave;
            quad.layer = 0;

            // Remove collider immediately so this is 100% visual-only
            var quadCol = quad.GetComponent<Collider>();
            if (quadCol != null)
            {
                if (Application.isPlaying) Destroy(quadCol);
                else DestroyImmediate(quadCol);
            }

            quad.transform.SetParent(wallGroup.transform, false);
            quad.transform.position = center;
            quad.transform.rotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(quadW, quadH, 1f);

            var mat = new Material(cloudShader)
            {
                name = "MagicalCloud_" + side + "_" + layer.name,
                hideFlags = HideFlags.DontSave
            };

            Color layerShadow = shadowColor * layer.shadowDim;
            layerShadow.a = 1f;
            Color layerMid = Color.Lerp(shadowColor, midColor, Mathf.Clamp01(layer.shadowDim));
            layerMid.a = 1f;
            Color layerRim = rimColor;
            Color layerAurora = auroraColor;
            if (i == 2)
            {
                // Front veil gets a slightly dreamier lavender-cyan tint
                layerMid = Color.Lerp(midColor, auroraColor, 0.32f);
                layerRim = Color.Lerp(rimColor, Color.white, 0.25f);
            }

            mat.SetColor(P_ShadowColor, layerShadow);
            mat.SetColor(P_MidColor, layerMid);
            mat.SetColor(P_RimColor, layerRim);
            mat.SetColor(P_AuroraColor, layerAurora);
            mat.SetColor(P_SparkColor, sparkColor);

            mat.SetVector(P_WallDimensions, new Vector4(spanLength, layer.thickness, edgeDir.x, edgeDir.y));
            mat.SetFloat(P_EndFade, side == WallSide.Top ? 3.5f : 2.0f);
            mat.SetFloat(P_Seed, seedBase + layer.seedOffset);

            mat.SetFloat(P_CloudScale, cloudScale * layer.scaleMult);
            mat.SetFloat(P_DriftSpeed, driftSpeed * layer.driftMult * (side == WallSide.Right ? -1f : 1f));
            mat.SetFloat(P_BillowSpeed, billowSpeed * layer.billowMult);
            mat.SetFloat(P_EdgeReach, layer.edgeReach);
            mat.SetFloat(P_EdgeBillow, layer.edgeBillow);
            mat.SetFloat(P_EdgeSoftness, layer.edgeSoftness);
            mat.SetFloat(P_Opacity, layer.opacity);

            mat.SetFloat(P_RimGlow, rimGlow * layer.rimMult);
            mat.SetFloat(P_AuroraIntensity, auroraIntensity * layer.auroraMult);
            mat.SetFloat(P_SparkDensity, 0.82f);
            mat.SetFloat(P_SparkIntensity, sparkIntensity * layer.sparkMult);

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = layer.sortingOrder;

            createdMaterials.Add(mat);
        }

        if (enableParticles && particleDensity > 0.01f)
        {
            BuildStardustParticles(wallGroup.transform, side, bounds);
            BuildMistPuffParticles(wallGroup.transform, side, bounds);
        }
    }

    void BuildStardustParticles(Transform parent, WallSide side, Bounds bounds)
    {
        var go = new GameObject("Stardust_" + side);
        go.hideFlags = HideFlags.DontSave;
        go.layer = 0;
        go.transform.SetParent(parent, false);

        Vector3 emitPos;
        Vector3 boxScale;
        Vector3 driftVel;
        float length;

        if (side == WallSide.Left)
        {
            emitPos = new Vector3(bounds.max.x + 0.15f, bounds.center.y, -0.35f);
            length = bounds.size.y;
            boxScale = new Vector3(1.4f, length, 1.8f);
            driftVel = new Vector3(0.55f, 0.25f, 0f);
        }
        else if (side == WallSide.Right)
        {
            emitPos = new Vector3(bounds.min.x - 0.15f, bounds.center.y, -0.35f);
            length = bounds.size.y;
            boxScale = new Vector3(1.4f, length, 1.8f);
            driftVel = new Vector3(-0.55f, 0.25f, 0f);
        }
        else
        {
            emitPos = new Vector3(bounds.center.x, bounds.min.y - 0.15f, -0.35f);
            length = bounds.size.x;
            boxScale = new Vector3(length, 1.4f, 1.8f);
            driftVel = new Vector3(0.25f, -0.45f, 0f);
        }

        go.transform.position = emitPos;

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.30f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);
        main.maxParticles = Mathf.RoundToInt(length * 4f * particleDensity) + 32;

        // HDR tint so Arena 2's Bloom catches the drifting stardust motes
        Color hdrCyan = new Color(sparkColor.r * 1.8f, sparkColor.g * 1.9f, sparkColor.b * 2.1f, 0.95f);
        Color hdrViolet = new Color(auroraColor.r * 1.7f, auroraColor.g * 1.5f, auroraColor.b * 2.1f, 0.95f);
        main.startColor = new ParticleSystem.MinMaxGradient(hdrCyan, hdrViolet);

        var emission = ps.emission;
        emission.rateOverTime = length * 0.42f * particleDensity;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxScale;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(driftVel.x * 0.5f, driftVel.x * 1.4f);
        vel.y = new ParticleSystem.MinMaxCurve(driftVel.y * 0.4f, driftVel.y * 1.4f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.85f, 0.72f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = grad;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f),
            new Keyframe(0.3f, 1.0f),
            new Keyframe(0.75f, 0.85f),
            new Keyframe(1f, 0f)
        ));

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortingOrder = 16;
        psr.sharedMaterial = CreateParticleMaterial(additive: true, softPuff: false);
    }

    void BuildMistPuffParticles(Transform parent, WallSide side, Bounds bounds)
    {
        var go = new GameObject("MistPuffs_" + side);
        go.hideFlags = HideFlags.DontSave;
        go.layer = 0;
        go.transform.SetParent(parent, false);

        Vector3 emitPos;
        Vector3 boxScale;
        Vector3 driftVel;
        float length;

        if (side == WallSide.Left)
        {
            emitPos = new Vector3(bounds.max.x - 0.5f, bounds.center.y, 0.65f);
            length = bounds.size.y;
            boxScale = new Vector3(2.2f, length, 1.5f);
            driftVel = new Vector3(0.22f, 0.35f, 0f);
        }
        else if (side == WallSide.Right)
        {
            emitPos = new Vector3(bounds.min.x + 0.5f, bounds.center.y, 0.65f);
            length = bounds.size.y;
            boxScale = new Vector3(2.2f, length, 1.5f);
            driftVel = new Vector3(-0.22f, 0.35f, 0f);
        }
        else
        {
            emitPos = new Vector3(bounds.center.x, bounds.min.y + 0.5f, 0.65f);
            length = bounds.size.x;
            boxScale = new Vector3(length, 2.2f, 1.5f);
            driftVel = new Vector3(0.35f, -0.18f, 0f);
        }

        go.transform.position = emitPos;

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        main.startSize = new ParticleSystem.MinMaxCurve(3.4f, 6.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = Mathf.RoundToInt(length * 1.4f * particleDensity) + 20;

        Color puffA = Color.Lerp(midColor, rimColor, 0.35f);
        puffA.a = 0.24f;
        Color puffB = Color.Lerp(midColor, auroraColor, 0.30f);
        puffB.a = 0.20f;
        main.startColor = new ParticleSystem.MinMaxGradient(puffA, puffB);

        var emission = ps.emission;
        emission.rateOverTime = length * 0.16f * particleDensity;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxScale;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(driftVel.x * 0.4f, driftVel.x * 1.2f);
        vel.y = new ParticleSystem.MinMaxCurve(driftVel.y * 0.4f, driftVel.y * 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.30f), new GradientAlphaKey(0.85f, 0.70f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = grad;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sortingOrder = 1;
        psr.sharedMaterial = CreateParticleMaterial(additive: false, softPuff: true);
    }

    Material CreateParticleMaterial(bool additive, bool softPuff)
    {
        Texture2D tex = BuildSoftRadialTexture(softPuff ? 64 : 32, softPuff ? 1.55f : 2.6f);
        createdTextures.Add(tex);

        Shader shader = null;
        if (additive)
        {
            shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Legacy Shaders/Particles/Additive")
                     ?? Shader.Find("Sprites/Default");
        }
        else
        {
            shader = Shader.Find("Sprites/Default")
                     ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        }

        var mat = new Material(shader)
        {
            name = additive ? "MagicalCloud_StardustMat" : "MagicalCloud_MistPuffMat",
            hideFlags = HideFlags.DontSave
        };

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        mat.mainTexture = tex;

        if (additive && shader != null && shader.name.Contains("Universal Render Pipeline"))
        {
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 2f);   // Additive
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        createdMaterials.Add(mat);
        return mat;
    }

    static Texture2D BuildSoftRadialTexture(int size, float falloffPower)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.DontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f - half) / half;
            float dy = (y + 0.5f - half) / half;
            float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
            float a = Mathf.Pow(1f - d, falloffPower);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }

        tex.Apply(false, false);
        return tex;
    }

    void CleanupVisuals(bool restoreWallMeshes)
    {
        if (visualRoot != null)
        {
            if (Application.isPlaying) Destroy(visualRoot);
            else DestroyImmediate(visualRoot);
            visualRoot = null;
        }

        for (int i = 0; i < createdMaterials.Count; i++)
        {
            if (createdMaterials[i] == null) continue;
            if (Application.isPlaying) Destroy(createdMaterials[i]);
            else DestroyImmediate(createdMaterials[i]);
        }
        createdMaterials.Clear();

        for (int i = 0; i < createdTextures.Count; i++)
        {
            if (createdTextures[i] == null) continue;
            if (Application.isPlaying) Destroy(createdTextures[i]);
            else DestroyImmediate(createdTextures[i]);
        }
        createdTextures.Clear();

        if (restoreWallMeshes)
        {
            for (int i = 0; i < hiddenWallRenderers.Count; i++)
            {
                if (hiddenWallRenderers[i] != null)
                    hiddenWallRenderers[i].enabled = true;
            }
        }
        hiddenWallRenderers.Clear();
    }
}
