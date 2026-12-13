using UnityEngine;

// A few small cubes thrown out of a broken object (pillar, wall): enough to read the impact,
// no extra asset needed. The cubes use the material of the broken object.
public static class Debris
{
    public static void Burst(Collider source, Vector3 pushDirection, int count, float speed, float lifetime)
    {
        Renderer sourceRenderer = source.GetComponent<Renderer>();
        Bounds bounds = source.bounds;
        float spread = Mathf.Min(bounds.extents.x, bounds.extents.z) + 0.3f;

        for (int i = 0; i < count; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Debris";
            piece.transform.position = bounds.center + Random.insideUnitSphere * spread;
            piece.transform.localScale = Vector3.one * Random.Range(0.2f, 0.45f);
            if (sourceRenderer != null) piece.GetComponent<Renderer>().sharedMaterial = sourceRenderer.sharedMaterial;

            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.linearVelocity = (pushDirection + Random.insideUnitSphere * 0.6f + Vector3.up * 0.5f) * speed;
            Object.Destroy(piece, lifetime);
        }
    }
}
