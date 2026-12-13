using UnityEngine;

// On a vampire (Vanilla Ice, DIO): in a SunlightZone he burns and slows down.
// The boss reads SpeedFactor when it sets its speeds.
[RequireComponent(typeof(Health))]
public class SunlightWeakness : MonoBehaviour
{
    [Header("In the sun")]
    public float damagePerSecond = 8f;
    [Range(0.1f, 1f)] public float slowFactor = 0.5f;

    Health health;
    int lastExposedFrame = -10;

    // Exposed this frame or the last one (the zone may update before or after the boss)
    public bool InSun => Time.frameCount - lastExposedFrame <= 1;
    public float SpeedFactor => InSun ? slowFactor : 1f;

    void Awake()
    {
        health = GetComponent<Health>();
    }

    // Called every frame by a SunlightZone; source = the zone, so a boss can tell sunlight apart
    public void Expose(GameObject sun, float dt)
    {
        lastExposedFrame = Time.frameCount;
        if (dt <= 0f) return;
        health.TakeDamage(new DamageInfo
        {
            amount = damagePerSecond * dt,
            point = transform.position,
            direction = Vector3.zero,      // environment damage: no knockback
            source = sun
        });
    }
}
