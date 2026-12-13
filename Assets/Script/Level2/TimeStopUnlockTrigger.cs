using UnityEngine;

// Story moment at the entrance of the final arena: Star Platinum awakens to the time stop.
// The player walks in, TimeStopAbility is unlocked and the HUD objective explains the key.
[RequireComponent(typeof(Collider))]
public class TimeStopUnlockTrigger : MonoBehaviour
{
    [TextArea] public string objective = "Q: stop time";

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        // Same as Checkpoint: the player's ground check must not take the trigger for the floor
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    void OnTriggerEnter(Collider other)
    {
        TimeStopAbility ability = other.GetComponentInParent<TimeStopAbility>();
        if (ability == null || ability.unlocked) return;

        ability.Unlock();
        if (HUD.Instance != null) HUD.Instance.SetObjective(objective);
    }
}
