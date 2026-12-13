using UnityEngine;
using UnityEngine.UI;

// Settings panel (S2-J7): music and effects volume (AudioManager) and mouse sensitivity
// (GameSettings). Each slider saves its value as soon as it moves.
public class SettingsMenu : MonoBehaviour
{
    [Header("Sliders")]
    public Slider musicSlider;
    public Slider sfxSlider;
    public Slider sensitivitySlider;

    void Awake()
    {
        sensitivitySlider.minValue = GameSettings.MinSensitivity;
        sensitivitySlider.maxValue = GameSettings.MaxSensitivity;

        musicSlider.onValueChanged.AddListener(SetMusic);
        sfxSlider.onValueChanged.AddListener(SetSfx);
        sensitivitySlider.onValueChanged.AddListener(SetSensitivity);
    }

    // Each time the panel opens, the sliders show the saved values
    void OnEnable()
    {
        if (AudioManager.Instance != null)
        {
            musicSlider.SetValueWithoutNotify(AudioManager.Instance.MusicVolume);
            sfxSlider.SetValueWithoutNotify(AudioManager.Instance.SfxVolume);
        }
        sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
    }

    void SetMusic(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(value);
    }

    void SetSfx(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetSfxVolume(value);
    }

    void SetSensitivity(float value)
    {
        GameSettings.MouseSensitivity = value;
    }
}
