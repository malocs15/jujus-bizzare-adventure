using UnityEngine;

// A trail of Vanilla Ice's void left in the mansion (S2-J6): a black mark sliding back and forth.
// Touching it hurts; it can be jumped over. Part of the world: it freezes when time stops.
public class VoidTrap : MonoBehaviour
{
    [Header("Path")]
    public Vector3 travel = new Vector3(0f, 0f, 6f);   // from the start position to the other end
    public float speed = 3f;

    [Header("Damage")]
    public float damage = 20f;
    public float radius = 0.9f;
    public float jumpClearance = 1f;    // a player higher than this above the mark is not touched
    public float hitCooldown = 1f;

    Vector3 start;
    float travelled;
    float cooldown;
    Transform player;
    Health playerHealth;

    void Start()
    {
        start = transform.position;
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;
        player = movement.transform;
        playerHealth = movement.GetComponent<Health>();
    }

    void Update()
    {
        float dt = WorldTime.DeltaTime;
        if (dt <= 0f) return;

        // Back and forth along the path
        travelled += speed * dt;
        float length = travel.magnitude;
        if (length > 0f) transform.position = start + travel * (Mathf.PingPong(travelled, length) / length);

        cooldown -= dt;
        if (playerHealth == null || cooldown > 0f) return;

        Vector3 toPlayer = player.position - transform.position;
        if (toPlayer.y > jumpClearance) return;
        toPlayer.y = 0f;
        if (toPlayer.magnitude > radius) return;

        cooldown = hitCooldown;
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = damage,
            point = player.position,
            direction = toPlayer.normalized,
            source = gameObject
        });
    }
}
