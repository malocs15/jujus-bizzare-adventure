using UnityEngine;

// The light of DIO's throne room answers the fight: at half health (his second phase),
// the golden candles and the rose window turn blood red.
public class ArenaMood : MonoBehaviour
{
    [Header("Boss")]
    public Health boss;
    [Range(0f, 1f)] public float triggerHealth = 0.5f;

    [Header("Lights")]
    public FlameLight[] flames;
    public Light[] otherLights;
    public Color calmColor = new Color(1f, 0.6f, 0.25f);
    public Color rageColor = new Color(1f, 0.08f, 0.12f);
    public float transitionTime = 2f;

    Color[] otherCalm;
    float rage;
    bool triggered;

    void Start()
    {
        otherCalm = new Color[otherLights.Length];
        for (int i = 0; i < otherLights.Length; i++) otherCalm[i] = otherLights[i].color;
        if (boss != null) boss.Changed += OnBossHealth;
    }

    void OnDestroy()
    {
        if (boss != null) boss.Changed -= OnBossHealth;
    }

    void OnBossHealth(float current, float max)
    {
        if (current <= max * triggerHealth) triggered = true;
    }

    void Update()
    {
        if (!triggered || rage >= 1f) return;
        rage = Mathf.MoveTowards(rage, 1f, WorldTime.DeltaTime / transitionTime);
        foreach (FlameLight f in flames) f.SetColor(Color.Lerp(calmColor, rageColor, rage));
        for (int i = 0; i < otherLights.Length; i++) otherLights[i].color = Color.Lerp(otherCalm[i], rageColor, rage);
    }
}
