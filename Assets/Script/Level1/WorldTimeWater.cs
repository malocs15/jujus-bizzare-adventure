using UnityEngine;

// Feeds the JuJu/Water shader clock with WorldTime, so this water stops flowing during the
// time stop (Geb's water wall). WaterClaw does the same for the claw.
[RequireComponent(typeof(Renderer))]
public class WorldTimeWater : MonoBehaviour
{
    Renderer target;
    MaterialPropertyBlock block;
    float clock;

    void Awake()
    {
        target = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    void Update()
    {
        clock += WorldTime.DeltaTime;
        target.GetPropertyBlock(block);
        block.SetFloat("_WaterTime", clock);
        target.SetPropertyBlock(block);
    }
}
