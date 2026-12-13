using System.Collections.Generic;
using UnityEngine;

// A beam of sunlight (S2-J1): a light, a visible beam and a box volume, off until a DestructibleWall breaks.
// Every frame, the vampires inside the box (SunlightWeakness) are burned and slowed.
// The box is tested with Physics.OverlapBox: the bosses have no Rigidbody, so
// OnTriggerStay would never be called for them.
[RequireComponent(typeof(BoxCollider))]
public class SunlightZone : MonoBehaviour
{
    [Header("Sun")]
    public GameObject visuals;          // the spot light and the visible beam, shown with the zone
    public bool activeAtStart = false;

    BoxCollider volume;
    bool active;
    readonly HashSet<SunlightWeakness> exposed = new HashSet<SunlightWeakness>();

    public bool IsActive => active;

    void Awake()
    {
        volume = GetComponent<BoxCollider>();
        volume.isTrigger = true;
        SetActive(activeAtStart);
    }

    public void Activate()
    {
        SetActive(true);
    }

    void SetActive(bool on)
    {
        active = on;
        if (visuals != null) visuals.SetActive(on);
    }

    void Update()
    {
        if (!active) return;

        // World time: the sun stops burning while time is stopped
        float dt = WorldTime.DeltaTime;
        Vector3 center = transform.TransformPoint(volume.center);
        Vector3 halfSize = Vector3.Scale(volume.size, transform.lossyScale) * 0.5f;

        // One exposure per vampire, even if several of its colliders are in the beam
        exposed.Clear();
        foreach (Collider hit in Physics.OverlapBox(center, halfSize, transform.rotation, ~0, QueryTriggerInteraction.Collide))
        {
            SunlightWeakness weakness = hit.GetComponentInParent<SunlightWeakness>();
            if (weakness != null && exposed.Add(weakness)) weakness.Expose(gameObject, dt);
        }
    }
}
