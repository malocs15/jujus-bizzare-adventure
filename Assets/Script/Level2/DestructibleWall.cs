using UnityEngine;

// A wall the Stand can punch through (S2-J1). When it breaks, the sunlight behind it
// comes in: its SunlightZones switch on and burn the vampires standing in the beam.
[RequireComponent(typeof(Health), typeof(Collider))]
public class DestructibleWall : MonoBehaviour
{
    [Header("Sunlight let in")]
    public SunlightZone[] sunlight;

    [Header("Debris")]
    public int debrisCount = 14;
    public float debrisLifetime = 4f;
    public float debrisSpeed = 6f;

    Health health;
    Vector3 lastHitDirection;

    void Start()
    {
        health = GetComponent<Health>();
        health.Damaged += OnDamaged;
        health.Died += Break;
    }

    void OnDestroy()
    {
        if (health == null) return;
        health.Damaged -= OnDamaged;
        health.Died -= Break;
    }

    // Remembered so the debris fly away from the punch
    void OnDamaged(DamageInfo info)
    {
        lastHitDirection = info.direction.normalized;
    }

    void Break()
    {
        foreach (SunlightZone zone in sunlight)
            if (zone != null) zone.Activate();

        Debris.Burst(GetComponent<Collider>(), lastHitDirection, debrisCount, debrisSpeed, debrisLifetime);
        Destroy(gameObject);
    }
}
