using UnityEngine;

// N'Doul (S2-M4): Geb's user, sitting in the open on a rock at the end of the second sand field.
// It is not a fight: a single hit beats him (rush, charged punch or thrown stone).
// When he falls: every Geb of the level vanishes with its wall of water (which blocks the way
// to the oasis, so the boss is never reached without the parry), the player gains a level
// (parry at level 3) and the checkpoint next to him is activated, in that order so the save keeps the new level.
// If the player already has that level when the scene loads (Retry, Continue), he is already beaten.
[RequireComponent(typeof(Health))]
public class NDoul : MonoBehaviour
{
    [Header("On defeat")]
    public int levelGiven = 3;             // player level after beating him: parry
    public Checkpoint checkpoint;          // activated when he falls (activateOnTouch off)
    public GameObject waterWall;           // Geb's wall of water blocking the way to the oasis: drops when he falls
    public Transform body;                 // tipped over when he falls
    public float fallTime = 0.6f;

    public bool Defeated { get; private set; }

    Health health;
    float fallTimer;
    Quaternion standingRotation;

    void Awake()
    {
        health = GetComponent<Health>();
        health.Died += OnDied;
        if (body != null) standingRotation = body.localRotation;
    }

    void Start()
    {
        // Scene reloaded after his defeat: no second reward, and Geb stays gone
        if (GameManager.Instance != null && GameManager.Instance.PlayerLevel >= levelGiven)
        {
            Fall(false);
            fallTimer = fallTime;          // lying down straight away, no fall animation
            if (body != null) body.localRotation = standingRotation * Quaternion.Euler(0f, 0f, 85f);
        }
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    void OnDied()
    {
        Fall(true);
    }

    // grantReward is false when he was already beaten before the scene was loaded
    void Fall(bool grantReward)
    {
        if (Defeated) return;
        Defeated = true;
        foreach (Geb geb in FindObjectsByType<Geb>(FindObjectsSortMode.None)) geb.Vanish();
        if (waterWall != null) waterWall.SetActive(false);
        if (grantReward)
        {
            if (GameManager.Instance != null) GameManager.Instance.GrantLevel();
            if (checkpoint != null) checkpoint.Activate();     // saves, with the level just gained
        }

        // Nothing left to hit or lock on to
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        LockOnTarget target = GetComponent<LockOnTarget>();
        if (target != null) target.enabled = false;
    }

    void Update()
    {
        if (!Defeated || body == null || fallTimer >= fallTime) return;

        // He tips over sideways (world object: follows WorldTime)
        fallTimer += WorldTime.DeltaTime;
        float t = Mathf.SmoothStep(0f, 1f, fallTimer / fallTime);
        body.localRotation = standingRotation * Quaternion.Euler(0f, 0f, 85f * t);
    }
}
