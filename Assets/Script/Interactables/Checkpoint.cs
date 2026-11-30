using UnityEngine;

// Checkpoint: when activated, the GameManager stores its id (and saves, S1-J7).
// It is activated by the player walking through it, or by a script (Activate), e.g. when N'Doul falls.
[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    public string checkpointId = "Level1_Start"; // unique in the whole game
    public bool activateOnTouch = true;           // false: only a script can activate it

    [Header("Visual marker (optional)")]
    public Renderer flag;                         // changes colour once activated
    public Color activeColor = new Color(0.3f, 1f, 0.4f);

    public bool Activated { get; private set; }

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        // "Ignore Raycast" layer: the player's ground check must not take the trigger for the floor
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    void OnTriggerEnter(Collider other)
    {
        if (!activateOnTouch || other.GetComponentInParent<PlayerMovement>() == null) return;
        Activate();
    }

    public void Activate()
    {
        if (Activated) return;
        Activated = true;
        if (GameManager.Instance != null) GameManager.Instance.SetCheckpoint(checkpointId);
        if (flag != null) flag.material.color = activeColor;
    }
}
