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
        SpawnDebris(pushDirection);
        Destroy(gameObject);
    }

    // A few small cubes thrown along the charge: enough to read the impact, no extra asset needed
    void SpawnDebris(Vector3 pushDirection)
    {
        Renderer pillarRenderer = GetComponent<Renderer>();
        Bounds bounds = GetComponent<Collider>().bounds;
        for (int i = 0; i < debrisCount; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "PillarDebris";
            piece.transform.position = bounds.center + Random.insideUnitSphere * bounds.extents.x;
            piece.transform.localScale = Vector3.one * Random.Range(0.2f, 0.45f);
            if (pillarRenderer != null) piece.GetComponent<Renderer>().sharedMaterial = pillarRenderer.sharedMaterial;

            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.linearVelocity = (pushDirection + Random.insideUnitSphere * 0.6f + Vector3.up * 0.5f) * debrisSpeed;
            Destroy(piece, debrisLifetime);
        }
    }
}
