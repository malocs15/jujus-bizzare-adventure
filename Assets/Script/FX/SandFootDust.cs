using UnityEngine;

// Dust kicked up by the player's feet on sand (S3-M1). The particle system emits by distance
// travelled (world space); this only switches it on while the player walks on a SandSurface.
[RequireComponent(typeof(PlayerMovement))]
public class SandFootDust : MonoBehaviour
{
    public ParticleSystem dust;               // child at the feet, Emission "rate over distance"
    public float minSpeed = 0.5f;             // standing still or shuffling: no dust
    public LayerMask groundLayers = ~0;

    PlayerMovement movement;
    float checkTimer;
    bool onSand;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (dust == null) return;

        // The ground under the feet changes rarely: no need to raycast every frame
        checkTimer -= Time.deltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = 0.15f;
            onSand = Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.8f,
                                     groundLayers, QueryTriggerInteraction.Ignore)
                     && hit.collider.GetComponentInParent<SandSurface>() != null;
        }

        ParticleSystem.EmissionModule emission = dust.emission;
        emission.enabled = onSand && movement.IsGrounded && movement.CurrentSpeed > minSpeed;
    }
}
