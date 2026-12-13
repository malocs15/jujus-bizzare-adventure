using UnityEngine;

// Player settings that are not sound (the volumes live in AudioManager).
// Kept in PlayerPrefs: they survive quitting the game, and a New Game does not reset them.
public static class GameSettings
{
    const string SensitivityKey = "mouse.sensitivity";

    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;

    static float? sensitivity;   // read from PlayerPrefs once, then kept in memory

    // Domain reload is off when entering Play: forget the cached value so each Play
    // session reads PlayerPrefs again, like a real launch of the game
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        sensitivity = null;
    }

    // Multiplies the camera's own mouseSensitivity: 1 = as tuned in the inspector
    public static float MouseSensitivity
    {
        get
        {
            if (sensitivity == null) sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 1f);
            return sensitivity.Value;
        }
        set
        {
            sensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(SensitivityKey, sensitivity.Value);
        }
    }
}
