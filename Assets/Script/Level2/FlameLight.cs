using UnityEngine;

// A candle or torch flame: its light flickers with Perlin noise. It belongs to the world, so it
// freezes when time stops. Vanilla Ice's void swallows light: the flames near him go out,
// which betrays where he is hiding.
public class FlameLight : MonoBehaviour
{
    [Header("Parts")]
    public Light flameLight;
    public Renderer[] flames;      // one for a torch, several for a chandelier

    [Header("Flicker")]
    [Range(0f, 1f)] public float flicker = 0.35f;
    public float flickerSpeed = 5f;

    [Header("Swallowed by the void")]
    public float snuffRadius = 9f;
    public float snuffSpeed = 2.5f;

    float baseIntensity;
    Vector3[] baseScales;
    float time;
    float lit = 1f;      // 1 = burning, 0 = swallowed
    VanillaIce voidBoss;

    void Awake()
    {
        baseIntensity = flameLight.intensity;
        baseScales = new Vector3[flames.Length];
        for (int i = 0; i < flames.Length; i++) baseScales[i] = flames[i].transform.localScale;
        time = Random.Range(0f, 100f);   // so the flames do not flicker together
    }

    void Start()
    {
        voidBoss = FindFirstObjectByType<VanillaIce>();
    }

    void Update()
    {
        float dt = WorldTime.DeltaTime;
        if (dt <= 0f) return;

        time += dt * flickerSpeed;
        bool swallowed = voidBoss != null && Vector3.Distance(voidBoss.transform.position, transform.position) < snuffRadius;
        lit = Mathf.MoveTowards(lit, swallowed ? 0f : 1f, snuffSpeed * dt);

        float strength = lit * (1f - flicker * Mathf.PerlinNoise(time, 0.5f));
        flameLight.intensity = baseIntensity * strength;
        for (int i = 0; i < flames.Length; i++)
        {
            flames[i].enabled = lit > 0.02f;
            Vector3 size = baseScales[i] * Mathf.Max(lit, 0.01f);
            size.y *= 0.6f + 0.6f * strength;
            flames[i].transform.localScale = size;
        }
    }

    public void SetColor(Color color)
    {
        flameLight.color = color;
        foreach (Renderer f in flames) f.material.color = color * 4f;   // above 1: the bloom makes it glow
    }
}
