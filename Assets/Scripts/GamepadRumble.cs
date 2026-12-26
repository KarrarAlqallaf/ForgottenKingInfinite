using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lightweight, self-bootstrapping controller haptics manager. Also ticks
/// <see cref="GameSettings.PollActiveDevice"/> every frame so device auto-switching
/// works even in scenes without <see cref="GameMenuUI"/>.
/// Automatically stops motor output on pause, focus loss, disable, or application quit.
/// </summary>
public class GamepadRumble : MonoBehaviour
{
    static GamepadRumble instance;

    float lowMotor;
    float highMotor;
    float remaining;
    bool motorsActive;
    Gamepad activePad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        EnsureInstance();
    }

    static GamepadRumble EnsureInstance()
    {
        if (instance != null) return instance;
        var go = new GameObject("GamepadRumble");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GamepadRumble>();
        return instance;
    }

    /// <summary>
    /// Fires a short dual-motor rumble pulse when controller vibration is enabled and the
    /// player is actively playing on a gamepad. Overlapping pulses keep the stronger motor
    /// intensities and longer duration.
    /// </summary>
    public static void Pulse(float lowFrequency, float highFrequency, float duration)
    {
        if (!GameSettings.ControllerRumbleEnabled) return;
        if (!GameSettings.PreferControllerPrompts) return;

        var gp = Gamepad.current;
        if (gp == null) return;

        var mgr = EnsureInstance();
        mgr.activePad = gp;
        mgr.lowMotor = Mathf.Max(mgr.lowMotor, Mathf.Clamp01(lowFrequency));
        mgr.highMotor = Mathf.Max(mgr.highMotor, Mathf.Clamp01(highFrequency));
        mgr.remaining = Mathf.Max(mgr.remaining, Mathf.Max(0.02f, duration));
        mgr.ApplyMotors(gp, mgr.lowMotor, mgr.highMotor);
    }

    /// <summary>Immediately silences all controller motors.</summary>
    public static void Stop()
    {
        if (instance == null)
        {
            var gp = Gamepad.current;
            if (gp != null) gp.SetMotorSpeeds(0f, 0f);
            return;
        }
        instance.StopInternal();
    }

    void Update()
    {
        GameSettings.PollActiveDevice();

        if (!motorsActive) return;

        if (!GameSettings.ControllerRumbleEnabled || GameMenuUI.IsGameplayBlocked)
        {
            StopInternal();
            return;
        }

        remaining -= Time.unscaledDeltaTime;
        if (remaining <= 0f)
        {
            StopInternal();
        }
    }

    void ApplyMotors(Gamepad gp, float low, float high)
    {
        if (gp == null) return;
        gp.SetMotorSpeeds(low, high);
        motorsActive = low > 0f || high > 0f;
    }

    void StopInternal()
    {
        lowMotor = 0f;
        highMotor = 0f;
        remaining = 0f;
        motorsActive = false;

        if (activePad != null && activePad.added)
            activePad.SetMotorSpeeds(0f, 0f);
        var current = Gamepad.current;
        if (current != null && current != activePad && current.added)
            current.SetMotorSpeeds(0f, 0f);
        activePad = null;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) StopInternal();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) StopInternal();
    }

    void OnDisable()
    {
        StopInternal();
    }

    void OnApplicationQuit()
    {
        StopInternal();
    }
}
