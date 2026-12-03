using UnityEngine;

// Footstep sounds (S3-M2): a step every stride while the player walks or runs on the ground,
// soft and crunchy on sand, harder on rock and wood. A step is also heard on landing.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerFootsteps : MonoBehaviour
{
    public AudioClip[] sandSteps;
    public AudioClip[] hardSteps;             // rock, wreck, arena floor
    [Range(0f, 1f)] public float volume = 0.35f;
    public float walkStride = 0.75f;          // metres between two steps when walking
    public float runStride = 1.4f;
    public float minAirTime = 0.25f;          // shorter hops (slopes, small ledges) make no landing sound
    public LayerMask groundLayers = ~0;

    PlayerMovement movement;
    AudioSource source;
    float travelled;
    float checkTimer;
    bool onSand;
    bool wasGrounded = true;
    float airTime;
    int lastIndex = -1;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;             // the player's own steps: always heard the same
    }

    void Update()
    {
        checkTimer -= Time.deltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = 0.15f;
            onSand = SandSurface.Under(transform.position, groundLayers);
        }

        if (Time.deltaTime <= 0f) return;         // paused or game over
        bool grounded = movement.IsGrounded;
        if (!grounded) airTime += Time.deltaTime;
        else if (!wasGrounded)
        {
            // Landing: the surface is checked now (the last check may have been too high), a bit louder
            onSand = SandSurface.Under(transform.position, groundLayers);
            checkTimer = 0.15f;
            if (airTime >= minAirTime && movement.State != PlayerState.Dead) Step(1.2f);
            airTime = 0f;
        }
        wasGrounded = grounded;

        bool walking = grounded && (movement.State == PlayerState.Locomotion || movement.State == PlayerState.Rush
                                    || movement.State == PlayerState.Grab);
        if (!walking || movement.CurrentSpeed < 0.3f)
        {
            travelled = walkStride * 0.5f;    // the first step comes half a stride after starting
            return;
        }

        float run = Mathf.InverseLerp(movement.walkSpeed, movement.runSpeed, movement.CurrentSpeed);
        travelled += movement.CurrentSpeed * Time.deltaTime;
        if (travelled < Mathf.Lerp(walkStride, runStride, run)) return;
        travelled = 0f;
        Step(1f);
    }

    void Step(float loudness)
    {
        AudioClip[] clips = onSand ? sandSteps : hardSteps;
        if (clips == null || clips.Length == 0) return;

        // Never the same clip twice in a row, and a slightly different pitch each time
        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastIndex) index = (index + 1) % clips.Length;
        lastIndex = index;

        float master = AudioManager.Instance != null ? AudioManager.Instance.SfxVolume : 1f;
        source.pitch = Random.Range(0.9f, 1.1f);
        source.PlayOneShot(clips[index], volume * loudness * master);
    }
}
