using UnityEngine;

// Sets the HUD objective when the player walks in, or when the scene starts.
[RequireComponent(typeof(Collider))]
public class ObjectiveTrigger : MonoBehaviour
{
    [TextArea] public string objective;
    public bool showOnStart;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
        if (showOnStart) Show();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) Show();
    }

    void Show()
    {
        if (HUD.Instance != null) HUD.Instance.SetObjective(objective);
    }
}