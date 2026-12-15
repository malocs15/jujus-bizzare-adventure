using UnityEngine;

// Indoors, the third person camera would go through the walls. After ThirdPersonCamera has placed
// the camera (hence the execution order), this pulls it in front of any wall between it and the player.
// ThirdPersonCamera computes its position from scratch every frame, so nothing has to be put back.
[DefaultExecutionOrder(100)]
public class CameraWallClip : MonoBehaviour
{
    public float headHeight = 1.5f;
    public float cameraRadius = 0.25f;

    static readonly RaycastHit[] hits = new RaycastHit[32];
    Transform player;

    void Start()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null) player = movement.transform;
    }

    void LateUpdate()
    {
        if (player == null) return;
        Vector3 head = player.position + Vector3.up * headHeight;
        Vector3 toCamera = transform.position - head;
        float distance = toCamera.magnitude;
        if (distance < 0.01f) return;

        int count = Physics.SphereCastNonAlloc(head, cameraRadius, toCamera / distance, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        float nearest = distance;
        for (int i = 0; i < count; i++)
            if (hits[i].distance < nearest && IsWall(hits[i].collider)) nearest = hits[i].distance;

        transform.position = head + toCamera / distance * nearest;
    }

    // Characters, debris and thin pillars pass in front of the camera without moving it
    bool IsWall(Collider c)
    {
        return !c.transform.IsChildOf(player.root) && c.attachedRigidbody == null
            && c.GetComponentInParent<LockOnTarget>() == null && c.GetComponentInParent<Pillar>() == null;
    }
}
