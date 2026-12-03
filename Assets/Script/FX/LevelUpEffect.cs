using UnityEngine;

// Golden burst around the player when he gains a level (S3-M1), from GameManager.LevelUp.
public class LevelUpEffect : MonoBehaviour
{
    public GameObject effect;                 // prefab, destroys itself (Stop Action: Destroy)

    void OnEnable()
    {
        if (GameManager.Instance != null) GameManager.Instance.LevelUp += Play;
    }

    void OnDisable()
    {
        if (GameManager.Instance != null) GameManager.Instance.LevelUp -= Play;
    }

    void Play(int level)
    {
        if (effect != null) Instantiate(effect, transform.position, Quaternion.identity, transform);   // follows the player
    }
}
