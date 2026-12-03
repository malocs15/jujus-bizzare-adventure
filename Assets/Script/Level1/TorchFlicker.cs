using UnityEngine;

// A torch flame (S3-M3): the light breathes with Perlin noise so the oasis torches feel alive.
// World object: it follows WorldTime, so it freezes with the time stop (the flame particles
// do the same through WorldTimeParticles on the torch).
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    public float baseIntensity = 2.2f;
    public float flicker = 0.6f;              // +/- around the base
    public float speed = 6f;

    Light torchLight;
    float seed;
    float time;

    void Awake()
    {
        torchLight = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    void Update()
    {
        time += WorldTime.DeltaTime * speed;
        float noise = Mathf.PerlinNoise(seed, time) * 2f - 1f;
        torchLight.intensity = baseIntensity + noise * flicker;
    }
}
