using UnityEngine;

// What Vanilla Ice looks like: a violet bubble (he cannot be hurt), or the bubble half closed with
// his beige head, chest and arms coming out of it (hit him!). VanillaIce decides, this class animates.
// Part of the world: it follows WorldTime.
public class VanillaIceLook : MonoBehaviour
{
    [Header("Parts")]
    public Transform bubble;
    public Transform bust;
    public Light voidLight;                    // violet light of the bubble, dimmed when he is out

    [Header("Opening")]
    public float openTime = 0.25f;
    public float openBubbleScale = 1.25f;
    public float openBubbleHeight = 0.65f;
    public float bustHiddenDepth = 1.2f;       // how far the body sinks into the bubble
    public float turnSpeed = 240f;             // he looks around for the player

    [Header("Effects")]
    public float roarSize = 0.5f;              // the bubble swells and shakes when he gets angry
    public float burnTime = 2.5f;
    [ColorUsage(false, true)] public Color burnColor = new Color(5f, 1.6f, 0.2f);

    Vector3 closedScale;
    float lightIntensity;
    Vector3 closedPosition;
    Vector3 bustPosition;
    Renderer[] bustRenderers;
    float open;            // 0 = bubble, 1 = body outside
    float roar;
    bool wantOpen;

    void Awake()
    {
        closedScale = bubble.localScale;
        closedPosition = bubble.localPosition;
        bustPosition = bust.localPosition;
        lightIntensity = voidLight.intensity;
        bustRenderers = bust.GetComponentsInChildren<Renderer>(true);
        Apply();
    }

    public void SetOpen(bool value)
    {
        wantOpen = value;
    }

    // 1 = furious, 0 = calm
    public void SetRoar(float amount)
    {
        roar = Mathf.Clamp01(amount);
    }

    public void FaceTowards(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(direction), turnSpeed * WorldTime.DeltaTime);
    }

    // The sun: he glows, then shrinks to nothing
    public void SetBurn(float amount)
    {
        amount = Mathf.Clamp01(amount);
        foreach (Renderer r in bustRenderers) r.material.SetColor("_EmissionColor", burnColor * amount);
        transform.localScale = Vector3.one * (1f - amount * amount * amount);
    }

    void Update()
    {
        open = Mathf.MoveTowards(open, wantOpen ? 1f : 0f, WorldTime.DeltaTime / openTime);
        Apply();
    }

    void Apply()
    {
        float t = Mathf.SmoothStep(0f, 1f, open);
        float swell = 1f + roar * roarSize * (0.7f + 0.3f * Mathf.Sin(Time.time * 40f));
        bubble.localScale = Vector3.Lerp(closedScale, Vector3.one * openBubbleScale, t) * swell;
        bubble.localPosition = Vector3.Lerp(closedPosition, Vector3.up * openBubbleHeight, t);

        voidLight.intensity = lightIntensity * Mathf.Lerp(1f, 0.1f, t);

        bust.gameObject.SetActive(open > 0.01f);
        bust.localPosition = bustPosition + Vector3.down * bustHiddenDepth * (1f - t);
        bust.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, t);
    }
}
