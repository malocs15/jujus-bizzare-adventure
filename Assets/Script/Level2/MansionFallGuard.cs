using UnityEngine;

// The mansion floats over the void: a player who falls off dies (game over, then Retry
// at the last checkpoint). Without it, PlayerMovement's safety net would put him back at
// y = 0.5 at the same x/z, above the void, and he would fall again forever.
public class MansionFallGuard : MonoBehaviour
{
    [Header("Fall")]
    public float killHeight = -10f;     // above PlayerMovement's own net (-20)

    Transform player;
    Health playerHealth;

    void Start()
    {
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;
        player = movement.transform;
        playerHealth = movement.GetComponent<Health>();
    }

    void Update()
    {
        if (playerHealth == null || !playerHealth.IsAlive || player.position.y > killHeight) return;
        playerHealth.TakeDamage(new DamageInfo
        {
            amount = playerHealth.Current,
            point = player.position,
            direction = Vector3.zero,
            source = gameObject
        });
    }
}
