using UnityEngine;

// A door that slides open and closed (S2-J6). Usually driven by a Lever: its onToggled
// event calls SetOpen in the inspector. It belongs to the world, so it follows WorldTime.
public class Door : MonoBehaviour
{
    [Header("Movement")]
    public Vector3 openOffset = new Vector3(0f, -4.2f, 0f);   // default: sinks into the floor
    public float speed = 3f;                                    // metres per second
    public bool startOpen = false;

    Vector3 closedPosition;
    bool isOpen;

    public bool IsOpen => isOpen;

    void Awake()
    {
        closedPosition = transform.localPosition;
        isOpen = startOpen;
        if (isOpen) transform.localPosition = closedPosition + openOffset;
    }

    public void SetOpen(bool open)
    {
        isOpen = open;
    }

    public void Open() { SetOpen(true); }
    public void Close() { SetOpen(false); }

    void Update()
    {
        Vector3 target = isOpen ? closedPosition + openOffset : closedPosition;
        transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * WorldTime.DeltaTime);
    }
}
