using UnityEngine;

// Decor particles (torch flames, sand haze) freeze with the time stop like the rest of the world (S3-M3).
public class WorldTimeParticles : MonoBehaviour
{
    ParticleSystem[] systems;
    float lastScale = -1f;

    void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>();
    }

    void Update()
    {
        if (Mathf.Approximately(WorldTime.Scale, lastScale)) return;
        lastScale = WorldTime.Scale;
        foreach (ParticleSystem ps in systems)
        {
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpeed = lastScale;
        }
    }
}
