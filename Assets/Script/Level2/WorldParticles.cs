using UnityEngine;

// Scenery particles (dust in the moonlight) follow WorldTime: they hang in the air during a time stop.
[RequireComponent(typeof(ParticleSystem))]
public class WorldParticles : MonoBehaviour
{
    ParticleSystem particles;

    void Awake()
    {
        particles = GetComponent<ParticleSystem>();
    }

    void Update()
    {
        ParticleSystem.MainModule main = particles.main;
        main.simulationSpeed = WorldTime.Scale;
    }
}
