using UnityEngine;

// A chandelier hanging from its pivot: it sways slowly and its shadows move with it.
// Part of the world: it hangs still while time is stopped.
public class SwingingLamp : MonoBehaviour
{
    public float angle = 4f;
    public float speed = 0.8f;

    Quaternion rest;
    float time;

    void Start()
    {
        rest = transform.localRotation;
        time = Random.Range(0f, 10f);
    }

    void Update()
    {
        time += WorldTime.DeltaTime * speed;
        // Two different speeds: the lamp draws a slow loop instead of a straight line
        transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(time) * angle, 0f, Mathf.Sin(time * 0.73f) * angle);
    }
}
