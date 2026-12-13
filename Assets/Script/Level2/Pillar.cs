using UnityEngine;

// Mansion pillar: an obstacle for the player and for DIO's steering,
// but Vanilla Ice's charge goes straight through it and breaks it.
[RequireComponent(typeof(Collider))]
public class Pillar : MonoBehaviour
{
    [Header("Debris")]
    public int debrisCount = 6;
    public float debrisLifetime = 3f;
    public float debrisSpeed = 5f;

    bool broken;

    public void Break(Vector3 pushDirection)
    {
        if (broken) return;
        broken = true;
        Debris.Burst(GetComponent<Collider>(), pushDirection, debrisCount, debrisSpeed, debrisLifetime);
        Destroy(gameObject);
    }
}
