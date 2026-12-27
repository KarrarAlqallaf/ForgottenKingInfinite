using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>Logical player actions that can be inspected and rebound in Settings.</summary>
public enum GameAction
{
    MoveLeft = 0,
    MoveRight = 1,
    Jump = 2,
    Dash = 3,
    Crouch = 4,
    Attack = 5,
    TimeWarp = 6,
    Absorb = 7,
    ElementWheel = 8,
    Pause = 9,
    UseAbility = 10
}

/// <summary>Discrete enemy difficulty tiers selectable once from the Main Menu.</summary>
public enum EnemyDifficultyTier
{
    Normal = 0,
    Hard = 1,
    ExtraHard = 2
}

/// <summary>Preferred input prompt / device selection in Settings.</summary>
public enum InputDeviceMode
{
    Auto = 0,
    KeyboardMouse = 1,
    Controller = 2
}

/// <summary>Controller button glyph family inferred from the connected Gamepad.</summary>
public enum GamepadGlyphStyle
{
    Xbox = 0,
    PlayStation = 1,
    Nintendo = 2
}

/// <summary>Mouse buttons that can be assigned to a Keyboard &amp; Mouse action.</summary>
public enum MouseButtonBinding
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 3,
    Forward = 4,
    Back = 5
}

/// <summary>Controller inputs that can be assigned to a Gamepad action.</summary>
public enum GamepadControlBinding
{
    ButtonSouth = 0,     // A / Cross
    ButtonEast = 1,      // B / Circle
    ButtonWest = 2,      // X / Square
    ButtonNorth = 3,     // Y / Triangle
    LeftShoulder = 4,    // LB / L1
    RightShoulder = 5,   // RB / R1
    LeftTrigger = 6,     // LT / L2
    RightTrigger = 7,    // RT / R2
    LeftStickPress = 8,  // L3
    RightStickPress = 9, // R3
    DpadUp = 10,
    DpadDown = 11,
    DpadLeft = 12,
    DpadRight = 13,
    Start = 14,          // Start / Options
    Select = 15,         // Back / Share
    LeftStickLeft = 16,
    LeftStickRight = 17
}

/// <summary>Represents a single Keyboard key or Mouse button binding.</summary>
[Serializable]
public struct KeyboardMouseBinding : IEquatable<KeyboardMouseBinding>
{
    public bool isMouse;
    public Key key;
    public MouseButtonBinding mouseButton;

    public static KeyboardMouseBinding FromKey(Key k) => new KeyboardMouseBinding { isMouse = false, key = k, mouseButton = MouseButtonBinding.None };
    public static KeyboardMouseBinding FromMouse(MouseButtonBinding b) => new KeyboardMouseBinding { isMouse = true, key = Key.None, mouseButton = b };

    public bool IsPressed()
    {
        if (isMouse)
        {
            var ctrl = GetMouseControl(Mouse.current, mouseButton);
            return ctrl != null && ctrl.isPressed;
        }
        var kb = Keyboard.current;
        if (kb == null || key == Key.None) return false;
        var keyCtrl = kb[key];
        return keyCtrl != null && keyCtrl.isPressed;
    }

    public bool WasPressedThisFrame()
    {
        if (isMouse)
        {
            var ctrl = GetMouseControl(Mouse.current, mouseButton);
            return ctrl != null && ctrl.wasPressedThisFrame;
        }
        var kb = Keyboard.current;
        if (kb == null || key == Key.None) return false;
        var keyCtrl = kb[key];
        return keyCtrl != null && keyCtrl.wasPressedThisFrame;
    }

    static ButtonControl GetMouseControl(Mouse mouse, MouseButtonBinding btn)
    {
        if (mouse == null) return null;
        switch (btn)
        {
            case MouseButtonBinding.Left:    return mouse.leftButton;
            case MouseButtonBinding.Right:   return mouse.rightButton;
            case MouseButtonBinding.Middle:  return mouse.middleButton;
            case MouseButtonBinding.Forward: return mouse.forwardButton;
            case MouseButtonBinding.Back:    return mouse.backButton;
            default:                         return null;
        }
    }

    public string Serialize()
    {
        return isMouse ? "M:" + (int)mouseButton : "K:" + (int)key;
    }

    public static bool TryDeserialize(string raw, out KeyboardMouseBinding binding)
    {
        binding = default;
        if (string.IsNullOrEmpty(raw) || raw.Length < 3) return false;
        if (raw.StartsWith("M:") && int.TryParse(raw.Substring(2), out int m) && Enum.IsDefined(typeof(MouseButtonBinding), m) && m != 0)
        {
            binding = FromMouse((MouseButtonBinding)m);
            return true;
        }
        if (raw.StartsWith("K:") && int.TryParse(raw.Substring(2), out int k) && Enum.IsDefined(typeof(Key), k) && k != 0)
        {
            binding = FromKey((Key)k);
            return true;
        }
        return false;
    }

    public string GetDisplayName()
    {
        if (isMouse)
        {
            switch (mouseButton)
            {
                case MouseButtonBinding.Left:    return "LMB (Left Click)";
                case MouseButtonBinding.Right:   return "RMB (Right Click)";
                case MouseButtonBinding.Middle:  return "MMB (Middle Click)";
                case MouseButtonBinding.Forward: return "Mouse Forward";
                case MouseButtonBinding.Back:    return "Mouse Back";
                default:                         return "Unbound";
            }
        }

        switch (key)
        {
            case Key.None:           return "Unbound";
            case Key.Space:          return "SPACE";
            case Key.LeftShift:      return "L-SHIFT";
            case Key.RightShift:     return "R-SHIFT";
            case Key.LeftCtrl:       return "L-CTRL";
            case Key.RightCtrl:      return "R-CTRL";
            case Key.LeftAlt:        return "L-ALT";
            case Key.RightAlt:       return "R-ALT";
            case Key.Escape:         return "ESC";
            case Key.Tab:            return "TAB";
            case Key.Enter:          return "ENTER";
            case Key.Backspace:      return "BACKSPACE";
            case Key.LeftArrow:      return "LEFT ARROW";
            case Key.RightArrow:     return "RIGHT ARROW";
            case Key.UpArrow:        return "UP ARROW";
            case Key.DownArrow:      return "DOWN ARROW";
            case Key.Digit0:         return "0";
            case Key.Digit1:         return "1";
            case Key.Digit2:         return "2";
            case Key.Digit3:         return "3";
            case Key.Digit4:         return "4";
            case Key.Digit5:         return "5";
            case Key.Digit6:         return "6";
            case Key.Digit7:         return "7";
            case Key.Digit8:         return "8";
            case Key.Digit9:         return "9";
            default:                 return key.ToString().ToUpperInvariant();
        }
    }

    public string GetShortName()
    {
        if (isMouse)
        {
            switch (mouseButton)
            {
                case MouseButtonBinding.Left:    return "LMB";
                case MouseButtonBinding.Right:   return "RMB";
                case MouseButtonBinding.Middle:  return "MMB";
                case MouseButtonBinding.Forward: return "M4";
                case MouseButtonBinding.Back:    return "M5";
                default:                         return "-";
            }
        }
        return GetDisplayName();
    }

    public bool Equals(KeyboardMouseBinding other) =>
        isMouse == other.isMouse && key == other.key && mouseButton == other.mouseButton;

    public override bool Equals(object obj) => obj is KeyboardMouseBinding other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(isMouse, key, mouseButton);
}

/// <summary>
/// Central runtime settings store for volume levels and remappable Keyboard/Mouse &amp;
/// Controller bindings. Persists to <see cref="PlayerPrefs"/> automatically and initializes
/// before the first scene loads.
/// </summary>
public static class GameSettings
{
    const string KeyMasterVol = "FK_Vol_Master";
    const string KeySfxVol = "FK_Vol_Sfx";
    const string KeyUiVol = "FK_Vol_Ui";
    const string KeyEnemyDifficulty = "FK_EnemyDifficulty";
    const string KeyEnemyDifficultyTier = "FK_EnemyDifficultyTier";
    const string KeyEnemyDifficultyLocked = "FK_EnemyDifficultyLocked";
    const string KeyInputMode = "FK_InputMode";
    const string KeyControllerRumble = "FK_ControllerRumble";
    const string KeyKbPrefix = "FK_Bind_KB_";
    const string KeyGpPrefix = "FK_Bind_GP_";

    const float StickDeadzone = 0.22f;
    const float StickDigitalThreshold = 0.45f;
    const float TriggerPressThreshold = 0.35f;

    const float DefaultMasterVolume = 1.0f;
    const float DefaultSfxVolume = 0.85f;
    const float DefaultUiVolume = 0.80f;
    const EnemyDifficultyTier DefaultEnemyDifficultyTier = EnemyDifficultyTier.Normal;
    const float NormalDifficultyMultiplier = 1.0f;
    const float HardDifficultyMultiplier = 1.5f;
    const float ExtraHardDifficultyMultiplier = 2.2f;

    public static readonly GameAction[] AllActions =
    {
        GameAction.MoveLeft,
        GameAction.MoveRight,
        GameAction.Jump,
        GameAction.Dash,
        GameAction.Crouch,
        GameAction.Attack,
        GameAction.TimeWarp,
        GameAction.Absorb,
        GameAction.ElementWheel,
        GameAction.UseAbility,
        GameAction.Pause
    };

    static readonly GamepadControlBinding[] RebindableGamepadControls =
    {
        GamepadControlBinding.ButtonSouth,
        GamepadControlBinding.ButtonEast,
        GamepadControlBinding.ButtonWest,
        GamepadControlBinding.ButtonNorth,
        GamepadControlBinding.LeftShoulder,
        GamepadControlBinding.RightShoulder,
        GamepadControlBinding.LeftTrigger,
        GamepadControlBinding.RightTrigger,
        GamepadControlBinding.LeftStickPress,
        GamepadControlBinding.RightStickPress,
        GamepadControlBinding.DpadUp,
        GamepadControlBinding.DpadDown,
        GamepadControlBinding.DpadLeft,
        GamepadControlBinding.DpadRight,
        GamepadControlBinding.Start,
        GamepadControlBinding.Select,
        GamepadControlBinding.LeftStickLeft,
        GamepadControlBinding.LeftStickRight
    };

    static bool initialized;
    static float masterVolume = DefaultMasterVolume;
    static float sfxVolume = DefaultSfxVolume;
    static float uiVolume = DefaultUiVolume;
    static EnemyDifficultyTier enemyDifficultyTier = DefaultEnemyDifficultyTier;
    static float enemyDifficulty = NormalDifficultyMultiplier;
    static bool enemyDifficultyLocked;
    static InputDeviceMode deviceMode = InputDeviceMode.Auto;
    static bool controllerRumbleEnabled = true;
    static bool lastUsedGamepad;
    static int lastGamepadEdgeFrame = -1;
    static int prevGamepadMask;
    static int currGamepadMask;
    static int lastDevicePollFrame = -1;

    static readonly Dictionary<GameAction, KeyboardMouseBinding> kbBindings = new Dictionary<GameAction, KeyboardMouseBinding>();
    static readonly Dictionary<GameAction, GamepadControlBinding> gpBindings = new Dictionary<GameAction, GamepadControlBinding>();

    public static event Action OnSettingsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        initialized = false;
        OnSettingsChanged = null;
        lastUsedGamepad = false;
        lastGamepadEdgeFrame = -1;
        prevGamepadMask = 0;
        currGamepadMask = 0;
        lastDevicePollFrame = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoInit()
    {
        EnsureInitialized();
    }

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        LoadAll();
    }

    // ==================== VOLUME ====================

    public static float MasterVolume
    {
        get { EnsureInitialized(); return masterVolume; }
        set
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(masterVolume, clamped)) return;
            masterVolume = clamped;
            AudioListener.volume = masterVolume;
            PlayerPrefs.SetFloat(KeyMasterVol, masterVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float SfxVolume
    {
        get { EnsureInitialized(); return sfxVolume; }
        set
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(sfxVolume, clamped)) return;
            sfxVolume = clamped;
            PlayerPrefs.SetFloat(KeySfxVol, sfxVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static float UiVolume
    {
        get { EnsureInitialized(); return uiVolume; }
        set
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Approximately(uiVolume, clamped)) return;
            uiVolume = clamped;
            PlayerPrefs.SetFloat(KeyUiVol, uiVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    // ==================== ENEMY DIFFICULTY ====================

    public static readonly EnemyDifficultyTier[] AllDifficultyTiers =
    {
        EnemyDifficultyTier.Normal,
        EnemyDifficultyTier.Hard,
        EnemyDifficultyTier.ExtraHard
    };

    /// <summary>
    /// True once the player has made their initial difficulty choice from the Main Menu
    /// (or started a run). Once locked, enemy difficulty can no longer be changed.
    /// </summary>
    public static bool IsEnemyDifficultyLocked
    {
        get { EnsureInitialized(); return enemyDifficultyLocked; }
    }

    /// <summary>Active enemy difficulty tier (Normal, Hard, or Extra Hard).</summary>
    public static EnemyDifficultyTier DifficultyTier
    {
        get { EnsureInitialized(); return enemyDifficultyTier; }
    }

    /// <summary>
    /// Global multiplier for how difficult enemies and bosses are
    /// (1.0 = Normal, 1.5 = Hard, 2.2 = Extra Hard).
    /// Scales enemy health, damage, attack aggression, and movement speed.
    /// Ignored on write once <see cref="IsEnemyDifficultyLocked"/> is true.
    /// </summary>
    public static float EnemyDifficulty
    {
        get { EnsureInitialized(); return enemyDifficulty; }
        set
        {
            EnsureInitialized();
            if (enemyDifficultyLocked) return;
            SetDifficultyTierInternal(MapFloatToDifficultyTier(value), lockAfter: false);
        }
    }

    /// <summary>
    /// Selects the initial enemy difficulty from the Main Menu.
    /// Succeeds only while <see cref="IsEnemyDifficultyLocked"/> is false; once locked,
    /// subsequent calls return false without changing the difficulty.
    /// </summary>
    public static bool TrySelectInitialDifficulty(EnemyDifficultyTier tier, bool lockImmediately = true)
    {
        EnsureInitialized();
        if (enemyDifficultyLocked) return false;
        SetDifficultyTierInternal(tier, lockAfter: lockImmediately);
        return true;
    }

    /// <summary>
    /// Applies and locks the player's chosen difficulty when starting a new game
    /// from the Main Menu's New Game difficulty selection screen.
    /// </summary>
    public static void SelectDifficultyForNewGame(EnemyDifficultyTier tier)
    {
        EnsureInitialized();
        SetDifficultyTierInternal(tier, lockAfter: true);
    }

    /// <summary>Permanently locks the currently selected enemy difficulty so it cannot be changed again.</summary>
    public static void LockEnemyDifficulty()
    {
        EnsureInitialized();
        if (enemyDifficultyLocked) return;
        enemyDifficultyLocked = true;
        PlayerPrefs.SetInt(KeyEnemyDifficultyTier, (int)enemyDifficultyTier);
        PlayerPrefs.SetFloat(KeyEnemyDifficulty, enemyDifficulty);
        PlayerPrefs.SetInt(KeyEnemyDifficultyLocked, 1);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    /// <summary>
    /// Clears the persisted difficulty lock when all save data is wiped for a fresh first-time test.
    /// Never invoked by the in-game Settings "Reset Defaults" action.
    /// </summary>
    public static void ResetEnemyDifficultyForFreshSave()
    {
        EnsureInitialized();
        enemyDifficultyTier = DefaultEnemyDifficultyTier;
        enemyDifficulty = GetDifficultyMultiplier(enemyDifficultyTier);
        enemyDifficultyLocked = false;
        PlayerPrefs.DeleteKey(KeyEnemyDifficultyTier);
        PlayerPrefs.DeleteKey(KeyEnemyDifficulty);
        PlayerPrefs.DeleteKey(KeyEnemyDifficultyLocked);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    static void SetDifficultyTierInternal(EnemyDifficultyTier tier, bool lockAfter)
    {
        float mult = GetDifficultyMultiplier(tier);
        bool changed = enemyDifficultyTier != tier || !Mathf.Approximately(enemyDifficulty, mult) || (lockAfter && !enemyDifficultyLocked);
        enemyDifficultyTier = tier;
        enemyDifficulty = mult;
        if (lockAfter) enemyDifficultyLocked = true;

        PlayerPrefs.SetInt(KeyEnemyDifficultyTier, (int)enemyDifficultyTier);
        PlayerPrefs.SetFloat(KeyEnemyDifficulty, enemyDifficulty);
        if (enemyDifficultyLocked)
            PlayerPrefs.SetInt(KeyEnemyDifficultyLocked, 1);
        PlayerPrefs.Save();

        if (changed) OnSettingsChanged?.Invoke();
    }

    public static float GetDifficultyMultiplier(EnemyDifficultyTier tier)
    {
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return HardDifficultyMultiplier;
            case EnemyDifficultyTier.ExtraHard: return ExtraHardDifficultyMultiplier;
            default:                            return NormalDifficultyMultiplier;
        }
    }

    public static EnemyDifficultyTier MapFloatToDifficultyTier(float difficulty)
    {
        if (difficulty >= 1.85f) return EnemyDifficultyTier.ExtraHard;
        if (difficulty >= 1.25f) return EnemyDifficultyTier.Hard;
        return EnemyDifficultyTier.Normal;
    }

    public static float ComputeDifficultyHealthMult(float difficulty) => Mathf.Clamp(difficulty, 0.25f, 4.0f);

    public static float ComputeDifficultyDamageMult(float difficulty)
    {
        float d = Mathf.Clamp(difficulty, 0.25f, 4.0f);
        if (d <= 1f) return Mathf.Lerp(0.55f, 1.0f, (d - 0.25f) / 0.75f);
        return Mathf.Clamp(1.0f + (d - 1.0f) * 0.5f, 1.0f, 2.5f);
    }

    public static float ComputeDifficultyAggressionMult(float difficulty)
    {
        float d = Mathf.Clamp(difficulty, 0.25f, 4.0f);
        if (d <= 1f) return Mathf.Lerp(0.75f, 1.0f, (d - 0.25f) / 0.75f);
        if (d <= 1.5f) return Mathf.Lerp(1.0f, 1.20f, (d - 1.0f) / 0.5f);
        return Mathf.Clamp(1.20f + (d - 1.5f) * (0.25f / 0.7f), 1.20f, 1.85f);
    }

    /// <summary>
    /// Movement speed multiplier applied to all enemies and bosses by difficulty.
    /// Every difficulty tier increases enemy speed: Normal = 1.10x (+10%),
    /// Hard = 1.30x (+30%), Extra Hard = 1.50x (+50%).
    /// </summary>
    public static float ComputeDifficultySpeedMult(float difficulty)
    {
        float d = Mathf.Clamp(difficulty, 0.25f, 4.0f);
        if (d < 1.0f) return Mathf.Lerp(0.95f, 1.10f, Mathf.InverseLerp(0.25f, 1.0f, d));
        if (d <= 1.5f) return Mathf.Lerp(1.10f, 1.30f, (d - 1.0f) / 0.5f);
        return Mathf.Clamp(1.30f + (d - 1.5f) * (0.20f / 0.7f), 1.30f, 1.85f);
    }

    public static float GetDifficultySpeedMult(EnemyDifficultyTier tier) =>
        ComputeDifficultySpeedMult(GetDifficultyMultiplier(tier));

    public static string GetDifficultyLabel(EnemyDifficultyTier tier)
    {
        switch (tier)
        {
            case EnemyDifficultyTier.Hard:      return "HARD";
            case EnemyDifficultyTier.ExtraHard: return "EXTRA HARD";
            default:                            return "NORMAL";
        }
    }

    public static string GetDifficultyLabel(float difficulty) =>
        GetDifficultyLabel(MapFloatToDifficultyTier(difficulty));

    public static string GetDifficultyShortStats(EnemyDifficultyTier tier)
    {
        float d = GetDifficultyMultiplier(tier);
        float hp = ComputeDifficultyHealthMult(d);
        int speedBonusPct = Mathf.RoundToInt((ComputeDifficultySpeedMult(d) - 1f) * 100f);
        return $"{hp:0.0}x HP  •  +{speedBonusPct}% SPD";
    }

    public static string GetDifficultySummary(EnemyDifficultyTier tier)
    {
        float d = GetDifficultyMultiplier(tier);
        float hp = ComputeDifficultyHealthMult(d);
        float dmg = ComputeDifficultyDamageMult(d);
        int speedBonusPct = Mathf.RoundToInt((ComputeDifficultySpeedMult(d) - 1f) * 100f);
        return $"{hp:0.0}x HP  •  {dmg:0.##}x DMG  •  +{speedBonusPct}% ENEMY SPEED";
    }

    // ==================== INPUT DEVICE MODE ====================

    public static InputDeviceMode DeviceMode
    {
        get { EnsureInitialized(); return deviceMode; }
        set
        {
            EnsureInitialized();
            if (deviceMode == value) return;
            deviceMode = value;
            PlayerPrefs.SetInt(KeyInputMode, (int)deviceMode);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    /// <summary>Whether gamepad vibration / haptics are enabled.</summary>
    public static bool ControllerRumbleEnabled
    {
        get { EnsureInitialized(); return controllerRumbleEnabled; }
        set
        {
            EnsureInitialized();
            if (controllerRumbleEnabled == value) return;
            controllerRumbleEnabled = value;
            PlayerPrefs.SetInt(KeyControllerRumble, controllerRumbleEnabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!controllerRumbleEnabled) GamepadRumble.Stop();
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool IsGamepadConnected => Gamepad.current != null;

    /// <summary>Infers Xbox / PlayStation / Nintendo prompt style from the active Gamepad.</summary>
    public static GamepadGlyphStyle GetActiveGlyphStyle()
    {
        var gp = Gamepad.current;
        if (gp == null) return GamepadGlyphStyle.Xbox;

        string probe = (gp.layout ?? string.Empty) + " " +
                       (gp.displayName ?? string.Empty) + " " +
                       (gp.description.manufacturer ?? string.Empty) + " " +
                       (gp.description.product ?? string.Empty);

        if (probe.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("PlayStation", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("Sony", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("PS5", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return GamepadGlyphStyle.PlayStation;
        }

        if (probe.IndexOf("Switch", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("Nintendo", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("Pro Controller", StringComparison.OrdinalIgnoreCase) >= 0 ||
            probe.IndexOf("Joy-Con", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return GamepadGlyphStyle.Nintendo;
        }

        return GamepadGlyphStyle.Xbox;
    }

    /// <summary>True when UI prompts should display Controller glyphs rather than Keyboard keys.</summary>
    public static bool PreferControllerPrompts
    {
        get
        {
            EnsureInitialized();
            if (deviceMode == InputDeviceMode.Controller) return true;
            if (deviceMode == InputDeviceMode.KeyboardMouse) return false;
            return lastUsedGamepad && Gamepad.current != null;
        }
    }

    /// <summary>Tracks which device was most recently touched so Auto prompts stay accurate.</summary>
    public static void PollActiveDevice()
    {
        int frame = Time.frameCount;
        if (lastDevicePollFrame == frame) return;
        lastDevicePollFrame = frame;

        EnsureInitialized();
        EnsureGamepadEdgeState();

        bool prevPrefer = PreferControllerPrompts;
        var gp = Gamepad.current;
        if (gp != null)
        {
            if (gp.leftStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone ||
                gp.rightStick.ReadValue().sqrMagnitude > StickDeadzone * StickDeadzone ||
                currGamepadMask != 0)
            {
                lastUsedGamepad = true;
                if (PreferControllerPrompts != prevPrefer) OnSettingsChanged?.Invoke();
                return;
            }
        }
        else if (lastUsedGamepad)
        {
            lastUsedGamepad = false;
            if (PreferControllerPrompts != prevPrefer) OnSettingsChanged?.Invoke();
        }

        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame)
        {
            lastUsedGamepad = false;
            if (PreferControllerPrompts != prevPrefer) OnSettingsChanged?.Invoke();
            return;
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            bool mouseClicked = mouse.leftButton.wasPressedThisFrame ||
                                mouse.rightButton.wasPressedThisFrame ||
                                mouse.middleButton.wasPressedThisFrame;
            bool mouseMovedInMenu = GameMenuUI.IsGameplayBlocked &&
                                    mouse.delta.ReadValue().sqrMagnitude > 36f;
            if (mouseClicked || mouseMovedInMenu)
            {
                lastUsedGamepad = false;
                if (PreferControllerPrompts != prevPrefer) OnSettingsChanged?.Invoke();
            }
        }
    }

    // ==================== BINDING ACCESS ====================

    public static KeyboardMouseBinding GetDefaultKeyboardBinding(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft:     return KeyboardMouseBinding.FromKey(Key.A);
            case GameAction.MoveRight:    return KeyboardMouseBinding.FromKey(Key.D);
            case GameAction.Jump:         return KeyboardMouseBinding.FromKey(Key.Space);
            case GameAction.Dash:         return KeyboardMouseBinding.FromKey(Key.LeftShift);
            case GameAction.Crouch:       return KeyboardMouseBinding.FromKey(Key.S);
            case GameAction.Attack:       return KeyboardMouseBinding.FromMouse(MouseButtonBinding.Left);
            case GameAction.TimeWarp:     return KeyboardMouseBinding.FromMouse(MouseButtonBinding.Right);
            case GameAction.Absorb:       return KeyboardMouseBinding.FromKey(Key.E);
            case GameAction.ElementWheel: return KeyboardMouseBinding.FromKey(Key.F);
            case GameAction.UseAbility:   return KeyboardMouseBinding.FromKey(Key.Q);
            case GameAction.Pause:        return KeyboardMouseBinding.FromKey(Key.Escape);
            default:                      return KeyboardMouseBinding.FromKey(Key.None);
        }
    }

    public static GamepadControlBinding GetDefaultGamepadBinding(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft:     return GamepadControlBinding.LeftStickLeft;
            case GameAction.MoveRight:    return GamepadControlBinding.LeftStickRight;
            case GameAction.Jump:         return GamepadControlBinding.ButtonSouth;
            case GameAction.Dash:         return GamepadControlBinding.RightShoulder;
            case GameAction.Crouch:       return GamepadControlBinding.ButtonEast;
            case GameAction.Attack:       return GamepadControlBinding.ButtonWest;
            case GameAction.TimeWarp:     return GamepadControlBinding.LeftTrigger;
            case GameAction.Absorb:       return GamepadControlBinding.ButtonNorth;
            case GameAction.ElementWheel: return GamepadControlBinding.LeftShoulder;
            case GameAction.UseAbility:   return GamepadControlBinding.RightTrigger;
            case GameAction.Pause:        return GamepadControlBinding.Start;
            default:                      return GamepadControlBinding.ButtonSouth;
        }
    }

    public static KeyboardMouseBinding GetKeyboardBinding(GameAction action)
    {
        EnsureInitialized();
        return kbBindings.TryGetValue(action, out var b) ? b : GetDefaultKeyboardBinding(action);
    }

    public static GamepadControlBinding GetGamepadBinding(GameAction action)
    {
        EnsureInitialized();
        return gpBindings.TryGetValue(action, out var b) ? b : GetDefaultGamepadBinding(action);
    }

    public static void SetKeyboardBinding(GameAction action, KeyboardMouseBinding binding)
    {
        EnsureInitialized();
        kbBindings[action] = binding;
        PlayerPrefs.SetString(KeyKbPrefix + (int)action, binding.Serialize());
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void SetGamepadBinding(GameAction action, GamepadControlBinding binding)
    {
        EnsureInitialized();
        gpBindings[action] = binding;
        PlayerPrefs.SetInt(KeyGpPrefix + (int)action, (int)binding);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static string GetActionLabel(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft:     return "Move Left";
            case GameAction.MoveRight:    return "Move Right";
            case GameAction.Jump:         return "Jump / Wall Jump";
            case GameAction.Dash:         return "Dash / Roll";
            case GameAction.Crouch:       return "Crouch / Slide";
            case GameAction.Attack:       return "Attack / Warp Strike";
            case GameAction.TimeWarp:     return "Time Warp (Hold)";
            case GameAction.Absorb:       return "Absorb Power (Hold)";
            case GameAction.ElementWheel: return "Ability Wheel (Hold)";
            case GameAction.UseAbility:   return "Use Stolen Ability";
            case GameAction.Pause:        return "Pause Menu";
            default:                      return action.ToString();
        }
    }

    public static string GetGamepadDisplayName(GamepadControlBinding control)
    {
        var style = GetActiveGlyphStyle();
        switch (control)
        {
            case GamepadControlBinding.ButtonSouth:
                return style == GamepadGlyphStyle.PlayStation ? "Cross"
                     : style == GamepadGlyphStyle.Nintendo    ? "B"
                     : "A";
            case GamepadControlBinding.ButtonEast:
                return style == GamepadGlyphStyle.PlayStation ? "Circle"
                     : style == GamepadGlyphStyle.Nintendo    ? "A"
                     : "B";
            case GamepadControlBinding.ButtonWest:
                return style == GamepadGlyphStyle.PlayStation ? "Square"
                     : style == GamepadGlyphStyle.Nintendo    ? "Y"
                     : "X";
            case GamepadControlBinding.ButtonNorth:
                return style == GamepadGlyphStyle.PlayStation ? "Triangle"
                     : style == GamepadGlyphStyle.Nintendo    ? "X"
                     : "Y";
            case GamepadControlBinding.LeftShoulder:
                return style == GamepadGlyphStyle.PlayStation ? "L1"
                     : style == GamepadGlyphStyle.Nintendo    ? "L"
                     : "LB";
            case GamepadControlBinding.RightShoulder:
                return style == GamepadGlyphStyle.PlayStation ? "R1"
                     : style == GamepadGlyphStyle.Nintendo    ? "R"
                     : "RB";
            case GamepadControlBinding.LeftTrigger:
                return style == GamepadGlyphStyle.PlayStation ? "L2"
                     : style == GamepadGlyphStyle.Nintendo    ? "ZL"
                     : "LT";
            case GamepadControlBinding.RightTrigger:
                return style == GamepadGlyphStyle.PlayStation ? "R2"
                     : style == GamepadGlyphStyle.Nintendo    ? "ZR"
                     : "RT";
            case GamepadControlBinding.LeftStickPress:  return "L3";
            case GamepadControlBinding.RightStickPress: return "R3";
            case GamepadControlBinding.DpadUp:          return "D-Pad Up";
            case GamepadControlBinding.DpadDown:        return "D-Pad Down";
            case GamepadControlBinding.DpadLeft:        return "D-Pad Left";
            case GamepadControlBinding.DpadRight:       return "D-Pad Right";
            case GamepadControlBinding.Start:
                return style == GamepadGlyphStyle.PlayStation ? "OPTIONS"
                     : style == GamepadGlyphStyle.Nintendo    ? "+"
                     : "START";
            case GamepadControlBinding.Select:
                return style == GamepadGlyphStyle.PlayStation ? "SHARE"
                     : style == GamepadGlyphStyle.Nintendo    ? "-"
                     : "VIEW";
            case GamepadControlBinding.LeftStickLeft:   return "L-Stick Left";
            case GamepadControlBinding.LeftStickRight:  return "L-Stick Right";
            default:                                    return control.ToString();
        }
    }

    /// <summary>Compact 1-4 character badge label so small HUD key boxes never clip.</summary>
    public static string GetGamepadShortName(GamepadControlBinding control)
    {
        var style = GetActiveGlyphStyle();
        switch (control)
        {
            case GamepadControlBinding.ButtonSouth:
                return style == GamepadGlyphStyle.PlayStation ? "X"
                     : style == GamepadGlyphStyle.Nintendo    ? "B"
                     : "A";
            case GamepadControlBinding.ButtonEast:
                return style == GamepadGlyphStyle.PlayStation ? "O"
                     : style == GamepadGlyphStyle.Nintendo    ? "A"
                     : "B";
            case GamepadControlBinding.ButtonWest:
                return style == GamepadGlyphStyle.PlayStation ? "SQ"
                     : style == GamepadGlyphStyle.Nintendo    ? "Y"
                     : "X";
            case GamepadControlBinding.ButtonNorth:
                return style == GamepadGlyphStyle.PlayStation ? "TR"
                     : style == GamepadGlyphStyle.Nintendo    ? "X"
                     : "Y";
            case GamepadControlBinding.DpadUp:          return "UP";
            case GamepadControlBinding.DpadDown:        return "DN";
            case GamepadControlBinding.DpadLeft:        return "LT";
            case GamepadControlBinding.DpadRight:       return "RT";
            case GamepadControlBinding.Start:
                return style == GamepadGlyphStyle.PlayStation ? "OPT"
                     : style == GamepadGlyphStyle.Nintendo    ? "+"
                     : "MENU";
            case GamepadControlBinding.Select:
                return style == GamepadGlyphStyle.PlayStation ? "SHR"
                     : style == GamepadGlyphStyle.Nintendo    ? "-"
                     : "VIEW";
            case GamepadControlBinding.LeftStickLeft:   return "LS<";
            case GamepadControlBinding.LeftStickRight:  return "LS>";
            default:                                    return GetGamepadDisplayName(control);
        }
    }

    public static string GetPromptLabel(GameAction action)
    {
        return PreferControllerPrompts
            ? GetGamepadDisplayName(GetGamepadBinding(action))
            : GetKeyboardBinding(action).GetShortName();
    }

    public static string GetPromptShortLabel(GameAction action)
    {
        return PreferControllerPrompts
            ? GetGamepadShortName(GetGamepadBinding(action))
            : GetKeyboardBinding(action).GetShortName();
    }

    public static string GetJournalPromptLabel()
    {
        return PreferControllerPrompts
            ? GetGamepadDisplayName(GamepadControlBinding.Select)
            : "J";
    }

    public static string GetConfirmPromptLabel()
    {
        return PreferControllerPrompts
            ? GetGamepadDisplayName(GamepadControlBinding.ButtonSouth)
            : "ENTER";
    }

    public static string GetCancelPromptLabel()
    {
        return PreferControllerPrompts
            ? GetGamepadDisplayName(GamepadControlBinding.ButtonEast)
            : "ESC";
    }

    // ==================== GAMEPLAY INPUT POLLING ====================

    public static bool IsPressed(GameAction action)
    {
        EnsureInitialized();
        if (IsKeyboardActionPressed(action)) return true;
        if (IsGamepadActionPressed(action)) return true;
        return false;
    }

    public static bool WasPressedThisFrame(GameAction action)
    {
        EnsureInitialized();
        if (WasKeyboardActionPressedThisFrame(action)) return true;
        if (WasGamepadActionPressedThisFrame(action)) return true;
        return false;
    }

    public static bool IsKeyboardActionPressed(GameAction action)
    {
        EnsureInitialized();
        var binding = GetKeyboardBinding(action);
        if (binding.IsPressed()) return true;

        // Preserve convenient secondary keys when still on default bindings.
        var kb = Keyboard.current;
        if (kb == null) return false;
        if (action == GameAction.MoveLeft && binding.Equals(GetDefaultKeyboardBinding(GameAction.MoveLeft)))
            return kb.leftArrowKey.isPressed;
        if (action == GameAction.MoveRight && binding.Equals(GetDefaultKeyboardBinding(GameAction.MoveRight)))
            return kb.rightArrowKey.isPressed;
        if (action == GameAction.Crouch && binding.Equals(GetDefaultKeyboardBinding(GameAction.Crouch)))
            return kb.downArrowKey.isPressed || kb.leftCtrlKey.isPressed;

        return false;
    }

    public static bool WasKeyboardActionPressedThisFrame(GameAction action)
    {
        EnsureInitialized();
        var binding = GetKeyboardBinding(action);
        if (binding.WasPressedThisFrame()) return true;

        var kb = Keyboard.current;
        if (kb == null) return false;
        if (action == GameAction.MoveLeft && binding.Equals(GetDefaultKeyboardBinding(GameAction.MoveLeft)))
            return kb.leftArrowKey.wasPressedThisFrame;
        if (action == GameAction.MoveRight && binding.Equals(GetDefaultKeyboardBinding(GameAction.MoveRight)))
            return kb.rightArrowKey.wasPressedThisFrame;
        if (action == GameAction.Crouch && binding.Equals(GetDefaultKeyboardBinding(GameAction.Crouch)))
            return kb.downArrowKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame;

        return false;
    }

    public static bool IsGamepadActionPressed(GameAction action)
    {
        EnsureInitialized();
        var gp = Gamepad.current;
        if (gp == null) return false;
        var binding = GetGamepadBinding(action);
        if (IsGamepadControlPressed(gp, binding)) return true;

        // Also allow D-Pad left/right when movement is bound to Left Stick.
        if (action == GameAction.MoveLeft && binding == GamepadControlBinding.LeftStickLeft)
            return gp.dpad.left.isPressed;
        if (action == GameAction.MoveRight && binding == GamepadControlBinding.LeftStickRight)
            return gp.dpad.right.isPressed;

        return false;
    }

    public static bool WasGamepadActionPressedThisFrame(GameAction action)
    {
        EnsureInitialized();
        var gp = Gamepad.current;
        if (gp == null) return false;
        var binding = GetGamepadBinding(action);
        if (WasGamepadControlPressedThisFrame(gp, binding)) return true;

        if (action == GameAction.MoveLeft && binding == GamepadControlBinding.LeftStickLeft)
            return gp.dpad.left.wasPressedThisFrame;
        if (action == GameAction.MoveRight && binding == GamepadControlBinding.LeftStickRight)
            return gp.dpad.right.wasPressedThisFrame;

        return false;
    }

    /// <summary>
    /// Reads combined analog + digital horizontal input from the bound MoveLeft / MoveRight controls.
    /// </summary>
    public static float ReadGamepadHorizontal()
    {
        EnsureInitialized();
        var gp = Gamepad.current;
        if (gp == null) return 0f;

        float x = 0f;
        var leftBind = GetGamepadBinding(GameAction.MoveLeft);
        var rightBind = GetGamepadBinding(GameAction.MoveRight);

        if (leftBind == GamepadControlBinding.LeftStickLeft || rightBind == GamepadControlBinding.LeftStickRight)
        {
            float sx = gp.leftStick.x.ReadValue();
            if (Mathf.Abs(sx) > StickDeadzone)
            {
                // Re-map beyond deadzone smoothly into [0..1]
                float sign = Mathf.Sign(sx);
                float mag = Mathf.InverseLerp(StickDeadzone, 1f, Mathf.Abs(sx));
                x += sign * mag;
            }
        }

        if (IsGamepadControlPressed(gp, leftBind) || (leftBind == GamepadControlBinding.LeftStickLeft && gp.dpad.left.isPressed))
        {
            if (leftBind != GamepadControlBinding.LeftStickLeft || gp.dpad.left.isPressed)
                x -= 1f;
        }
        if (IsGamepadControlPressed(gp, rightBind) || (rightBind == GamepadControlBinding.LeftStickRight && gp.dpad.right.isPressed))
        {
            if (rightBind != GamepadControlBinding.LeftStickRight || gp.dpad.right.isPressed)
                x += 1f;
        }

        return Mathf.Clamp(x, -1f, 1f);
    }

    static ButtonControl GetGamepadButton(Gamepad gp, GamepadControlBinding binding)
    {
        if (gp == null) return null;
        switch (binding)
        {
            case GamepadControlBinding.ButtonSouth:     return gp.buttonSouth;
            case GamepadControlBinding.ButtonEast:      return gp.buttonEast;
            case GamepadControlBinding.ButtonWest:      return gp.buttonWest;
            case GamepadControlBinding.ButtonNorth:     return gp.buttonNorth;
            case GamepadControlBinding.LeftShoulder:    return gp.leftShoulder;
            case GamepadControlBinding.RightShoulder:   return gp.rightShoulder;
            case GamepadControlBinding.LeftTrigger:     return gp.leftTrigger;
            case GamepadControlBinding.RightTrigger:    return gp.rightTrigger;
            case GamepadControlBinding.LeftStickPress:  return gp.leftStickButton;
            case GamepadControlBinding.RightStickPress: return gp.rightStickButton;
            case GamepadControlBinding.DpadUp:          return gp.dpad.up;
            case GamepadControlBinding.DpadDown:        return gp.dpad.down;
            case GamepadControlBinding.DpadLeft:        return gp.dpad.left;
            case GamepadControlBinding.DpadRight:       return gp.dpad.right;
            case GamepadControlBinding.Start:           return gp.startButton;
            case GamepadControlBinding.Select:          return gp.selectButton;
            case GamepadControlBinding.LeftStickLeft:   return gp.leftStick.left;
            case GamepadControlBinding.LeftStickRight:  return gp.leftStick.right;
            default:                                    return null;
        }
    }

    static void EnsureGamepadEdgeState()
    {
        int frame = Time.frameCount;
        if (lastGamepadEdgeFrame == frame) return;

        prevGamepadMask = (lastGamepadEdgeFrame == frame - 1) ? currGamepadMask : 0;
        currGamepadMask = 0;
        lastGamepadEdgeFrame = frame;

        var gp = Gamepad.current;
        if (gp == null) return;

        for (int i = 0; i < RebindableGamepadControls.Length; i++)
        {
            var c = RebindableGamepadControls[i];
            if (SampleGamepadControlRaw(gp, c))
                currGamepadMask |= 1 << (int)c;
        }
    }

    static bool SampleGamepadControlRaw(Gamepad gp, GamepadControlBinding binding)
    {
        if (gp == null) return false;
        switch (binding)
        {
            case GamepadControlBinding.LeftStickLeft:  return gp.leftStick.x.ReadValue() < -StickDigitalThreshold;
            case GamepadControlBinding.LeftStickRight: return gp.leftStick.x.ReadValue() > StickDigitalThreshold;
            case GamepadControlBinding.LeftTrigger:    return gp.leftTrigger.ReadValue() >= TriggerPressThreshold;
            case GamepadControlBinding.RightTrigger:   return gp.rightTrigger.ReadValue() >= TriggerPressThreshold;
            default:
                var ctrl = GetGamepadButton(gp, binding);
                return ctrl != null && ctrl.isPressed;
        }
    }

    public static bool IsGamepadControlPressed(Gamepad gp, GamepadControlBinding binding)
    {
        return SampleGamepadControlRaw(gp, binding);
    }

    public static bool WasGamepadControlPressedThisFrame(Gamepad gp, GamepadControlBinding binding)
    {
        if (gp == null) return false;
        EnsureGamepadEdgeState();
        int bit = 1 << (int)binding;
        if ((currGamepadMask & bit) != 0 && (prevGamepadMask & bit) == 0)
            return true;

        // Also honour Input System sub-frame button taps for digital buttons
        if (binding != GamepadControlBinding.LeftTrigger &&
            binding != GamepadControlBinding.RightTrigger &&
            binding != GamepadControlBinding.LeftStickLeft &&
            binding != GamepadControlBinding.LeftStickRight)
        {
            var ctrl = GetGamepadButton(gp, binding);
            if (ctrl != null && ctrl.wasPressedThisFrame) return true;
        }
        return false;
    }

    // ==================== REBINDING CAPTURE ====================

    /// <summary>
    /// Polls Keyboard and Mouse for a newly pressed input during interactive rebinding.
    /// Returns true if an input was captured or cancelled.
    /// </summary>
    public static bool TryCaptureKeyboardMouse(bool allowEscapeCapture, out KeyboardMouseBinding captured, out bool cancelled)
    {
        captured = default;
        cancelled = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (!allowEscapeCapture && kb.escapeKey.wasPressedThisFrame)
            {
                cancelled = true;
                return true;
            }

            var keys = kb.allKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                var kc = keys[i];
                if (kc == null || !kc.wasPressedThisFrame) continue;
                Key k = kc.keyCode;
                if (k == Key.None) continue;
                if (!allowEscapeCapture && k == Key.Escape)
                {
                    cancelled = true;
                    return true;
                }
                captured = KeyboardMouseBinding.FromKey(k);
                return true;
            }
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame)    { captured = KeyboardMouseBinding.FromMouse(MouseButtonBinding.Left); return true; }
            if (mouse.rightButton.wasPressedThisFrame)   { captured = KeyboardMouseBinding.FromMouse(MouseButtonBinding.Right); return true; }
            if (mouse.middleButton.wasPressedThisFrame)  { captured = KeyboardMouseBinding.FromMouse(MouseButtonBinding.Middle); return true; }
            if (mouse.forwardButton.wasPressedThisFrame) { captured = KeyboardMouseBinding.FromMouse(MouseButtonBinding.Forward); return true; }
            if (mouse.backButton.wasPressedThisFrame)    { captured = KeyboardMouseBinding.FromMouse(MouseButtonBinding.Back); return true; }
        }

        return false;
    }

    /// <summary>
    /// Polls Gamepad for a newly pressed controller button during interactive rebinding.
    /// Escape on keyboard cancels cleanly.
    /// </summary>
    /// <summary>
    /// Polls Gamepad for a newly pressed controller button during interactive rebinding.
    /// Escape on keyboard (or Start on controller, unless rebinding Pause) cancels cleanly.
    /// </summary>
    public static bool TryCaptureGamepad(out GamepadControlBinding captured, out bool cancelled, bool allowStartCancel = true)
    {
        captured = default;
        cancelled = false;

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            cancelled = true;
            return true;
        }

        var gp = Gamepad.current;
        if (gp == null) return false;

        if (allowStartCancel && WasGamepadControlPressedThisFrame(gp, GamepadControlBinding.Start))
        {
            cancelled = true;
            return true;
        }

        for (int i = 0; i < RebindableGamepadControls.Length; i++)
        {
            var candidate = RebindableGamepadControls[i];
            if (WasGamepadControlPressedThisFrame(gp, candidate))
            {
                captured = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>Steps to the next or previous controller button binding (handy without a gamepad connected).</summary>
    public static GamepadControlBinding CycleGamepadBinding(GamepadControlBinding current, int delta)
    {
        int idx = Array.IndexOf(RebindableGamepadControls, current);
        if (idx < 0) idx = 0;
        int next = (idx + delta) % RebindableGamepadControls.Length;
        if (next < 0) next += RebindableGamepadControls.Length;
        return RebindableGamepadControls[next];
    }

    // ==================== PERSISTENCE & RESETS ====================

    static void LoadAll()
    {
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, DefaultMasterVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, DefaultSfxVolume));
        uiVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyUiVol, DefaultUiVolume));

        if (PlayerPrefs.HasKey(KeyEnemyDifficultyTier))
        {
            int rawTier = PlayerPrefs.GetInt(KeyEnemyDifficultyTier, (int)DefaultEnemyDifficultyTier);
            enemyDifficultyTier = Enum.IsDefined(typeof(EnemyDifficultyTier), rawTier)
                ? (EnemyDifficultyTier)rawTier
                : DefaultEnemyDifficultyTier;
        }
        else if (PlayerPrefs.HasKey(KeyEnemyDifficulty))
        {
            enemyDifficultyTier = MapFloatToDifficultyTier(PlayerPrefs.GetFloat(KeyEnemyDifficulty, NormalDifficultyMultiplier));
        }
        else
        {
            enemyDifficultyTier = DefaultEnemyDifficultyTier;
        }
        enemyDifficulty = GetDifficultyMultiplier(enemyDifficultyTier);
        enemyDifficultyLocked = PlayerPrefs.GetInt(KeyEnemyDifficultyLocked, 0) != 0;

        AudioListener.volume = masterVolume;

        int modeVal = PlayerPrefs.GetInt(KeyInputMode, (int)InputDeviceMode.Auto);
        deviceMode = Enum.IsDefined(typeof(InputDeviceMode), modeVal)
            ? (InputDeviceMode)modeVal
            : InputDeviceMode.Auto;
        controllerRumbleEnabled = PlayerPrefs.GetInt(KeyControllerRumble, 1) != 0;

        kbBindings.Clear();
        gpBindings.Clear();

        for (int i = 0; i < AllActions.Length; i++)
        {
            var act = AllActions[i];

            string rawKb = PlayerPrefs.GetString(KeyKbPrefix + (int)act, string.Empty);
            if (KeyboardMouseBinding.TryDeserialize(rawKb, out var parsedKb))
                kbBindings[act] = parsedKb;
            else
                kbBindings[act] = GetDefaultKeyboardBinding(act);

            int defGp = (int)GetDefaultGamepadBinding(act);
            int rawGp = PlayerPrefs.GetInt(KeyGpPrefix + (int)act, defGp);
            gpBindings[act] = Enum.IsDefined(typeof(GamepadControlBinding), rawGp)
                ? (GamepadControlBinding)rawGp
                : (GamepadControlBinding)defGp;
        }
    }

    public static void ResetAudioDefaults()
    {
        EnsureInitialized();
        masterVolume = DefaultMasterVolume;
        sfxVolume = DefaultSfxVolume;
        uiVolume = DefaultUiVolume;
        AudioListener.volume = masterVolume;
        PlayerPrefs.SetFloat(KeyMasterVol, masterVolume);
        PlayerPrefs.SetFloat(KeySfxVol, sfxVolume);
        PlayerPrefs.SetFloat(KeyUiVol, uiVolume);
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void ResetKeyboardDefaults()
    {
        EnsureInitialized();
        for (int i = 0; i < AllActions.Length; i++)
        {
            var act = AllActions[i];
            var def = GetDefaultKeyboardBinding(act);
            kbBindings[act] = def;
            PlayerPrefs.SetString(KeyKbPrefix + (int)act, def.Serialize());
        }
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void ResetControllerDefaults()
    {
        EnsureInitialized();
        for (int i = 0; i < AllActions.Length; i++)
        {
            var act = AllActions[i];
            var def = GetDefaultGamepadBinding(act);
            gpBindings[act] = def;
            PlayerPrefs.SetInt(KeyGpPrefix + (int)act, (int)def);
        }
        PlayerPrefs.Save();
        OnSettingsChanged?.Invoke();
    }

    public static void ResetAllDefaults()
    {
        EnsureInitialized();
        deviceMode = InputDeviceMode.Auto;
        PlayerPrefs.SetInt(KeyInputMode, (int)deviceMode);
        controllerRumbleEnabled = true;
        PlayerPrefs.SetInt(KeyControllerRumble, 1);
        // Intentionally does NOT reset or unlock EnemyDifficulty; difficulty is chosen once from the Main Menu.
        ResetAudioDefaults();
        ResetKeyboardDefaults();
        ResetControllerDefaults();
    }
}
