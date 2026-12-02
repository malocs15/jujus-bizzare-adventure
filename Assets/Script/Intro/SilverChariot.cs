using UnityEngine;

// Silver Chariot, Polnareff's Stand: a silver knight floating at his side, fighting with a rapier.
// It only shows what Polnareff's FSM decides (guard, windup, thrust, flurry, stunned):
// the hit tests are Polnareff's, along his own line. World object: animated on WorldTime.
public class SilverChariot : MonoBehaviour
{
    public enum Pose { Guard, Windup, Thrust, Flurry, Stunned, Gone }

    [Header("References")]
    public Transform owner;                 // Polnareff
    public Transform rapier;                // pivot at the grip, blade along local +Z
    public Light glow;

    [Header("Placement (relative to the owner)")]
    public Vector3 guardOffset = new Vector3(0.75f, 0.25f, 0.8f);
    public Vector3 thrustOffset = new Vector3(-0.2f, 0.25f, 1.1f);  // leads the lunge, the rapier hand on his line
    public float followSpeed = 14f;
    public float hoverAmplitude = 0.08f;
    public float hoverFrequency = 2.2f;
    public float appearTime = 0.5f;         // grows out of Polnareff when summoned

    [Header("Rapier")]
    public float bladeLength = 1.3f;
    public float thrustReach = 0.9f;        // how far the rapier shoots forward on a thrust
    public float flurryRate = 14f;          // thrusts per second in a flurry
    public int flurryGhosts = 4;            // extra blades drawn during a flurry: too fast to see just one
    public float ghostSpread = 0.35f;

    [Header("Glow")]
    public Color guardColor = new Color(0.75f, 0.85f, 1f);
    public Color windupColor = new Color(1f, 0.35f, 0.25f);   // telegraph: an attack is coming
    public Color parryColor = Color.white;

    public Pose Current { get; private set; } = Pose.Guard;
    public Vector3 Grip => rapier != null ? rapier.position : transform.position;
    public Vector3 Tip => Grip + RapierForward * bladeLength;
    Vector3 RapierForward => rapier != null ? rapier.forward : transform.forward;

    Transform hand;
    Transform[] ghosts;
    float poseTime;
    float extension;                        // 0 = rapier at rest, 1 = fully extended
    float parryFlash;
    float appearTimer = float.MaxValue;     // already there unless Appear is called

    void Awake()
    {
        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);

        // The flurry ghosts are copies of the rapier, hidden until a flurry
        ghosts = new Transform[flurryGhosts];
        for (int i = 0; i < flurryGhosts && rapier != null; i++)
        {
            ghosts[i] = Instantiate(rapier.gameObject, rapier.parent).transform;
            ghosts[i].name = "RapierGhost" + i;
            ghosts[i].gameObject.SetActive(false);
        }
    }

    public void SetPose(Pose pose)
    {
        if (Current == pose) return;
        Current = pose;
        poseTime = 0f;
        if (ghosts != null)
            foreach (Transform g in ghosts) if (g != null) g.gameObject.SetActive(pose == Pose.Flurry);
        if (pose == Pose.Gone) gameObject.SetActive(false);
    }

    // Summoned by Polnareff: emerges from him and grows to full size (instant: already out)
    public void Appear(bool instant)
    {
        gameObject.SetActive(true);
        appearTimer = instant ? appearTime : 0f;
        if (!instant)
        {
            transform.localScale = Vector3.zero;                    // no full-size frame before LateUpdate
            if (owner != null) transform.SetPositionAndRotation(owner.position, owner.rotation);
        }
        parryFlash = 0.4f;
    }

    // A hit bounced off the rapier
    public void Parry()
    {
        parryFlash = Mathf.Max(parryFlash, 0.25f);
        extension = 0.6f;                   // quick jab forward: the block
    }

    void LateUpdate()
    {
        if (owner == null) return;
        float dt = WorldTime.DeltaTime;
        poseTime += dt;
        parryFlash = Mathf.Max(0f, parryFlash - dt);
        if (appearTimer < appearTime)
        {
            appearTimer += dt;
            transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, appearTimer / appearTime);
        }

        // Body: floats at Polnareff's side, in front of him when it attacks
        bool attacking = Current == Pose.Thrust || Current == Pose.Flurry;
        Vector3 offset = attacking ? thrustOffset : guardOffset;
        if (Current == Pose.Stunned) offset += Vector3.down * 0.3f;
        float bob = Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
        Vector3 wanted = owner.position + owner.rotation * offset + Vector3.up * bob;
        float follow = 1f - Mathf.Exp(-(attacking ? 40f : followSpeed) * dt);   // keeps up with the dash
        transform.position = Vector3.Lerp(transform.position, wanted, follow);
        transform.rotation = Quaternion.Slerp(transform.rotation, owner.rotation, follow);

        UpdateRapier(dt);
        UpdateGlow();
    }

    void UpdateRapier(float dt)
    {
        if (rapier == null) return;

        // How far the blade is pushed out, per pose
        float target = 0f;
        switch (Current)
        {
            case Pose.Windup: target = -0.35f; break;                   // drawn back
            case Pose.Thrust: target = 1f; break;
            case Pose.Flurry: target = Mathf.Abs(Mathf.Sin(poseTime * flurryRate * Mathf.PI)); break;
        }
        float speed = Current == Pose.Flurry ? 60f : 12f;
        extension = Mathf.MoveTowards(extension, target, speed * dt);

        // Held in the right hand, pointing at the enemy (down when stunned)
        Vector3 forward = Current == Pose.Stunned
            ? (transform.forward + Vector3.down * 1.2f).normalized
            : (transform.forward + Vector3.down * 0.08f).normalized;
        Vector3 grip = hand != null ? hand.position : transform.position + transform.rotation * new Vector3(0.25f, 1.2f, 0.3f);
        rapier.SetPositionAndRotation(grip + forward * extension * thrustReach, Quaternion.LookRotation(forward));

        if (Current != Pose.Flurry) return;
        for (int i = 0; i < ghosts.Length; i++)
        {
            if (ghosts[i] == null) continue;
            // Each ghost thrusts out of phase, spread around the real blade
            float phase = poseTime * flurryRate * Mathf.PI + (i + 1) * 1.3f;
            float ext = Mathf.Abs(Mathf.Sin(phase));
            float angle = (i + 1) * 360f / (ghosts.Length + 1);
            Vector3 side = Quaternion.AngleAxis(angle, forward) * transform.up * ghostSpread;
            ghosts[i].SetPositionAndRotation(grip + side + forward * ext * thrustReach, Quaternion.LookRotation(forward));
        }
    }

    void UpdateGlow()
    {
        if (glow == null) return;
        Color color = Current == Pose.Windup ? windupColor : guardColor;
        float intensity = Current == Pose.Windup ? 6f : 2f;
        if (parryFlash > 0f)
        {
            color = parryColor;
            intensity = 10f;
        }
        glow.color = color;
        glow.intensity = intensity;
    }

    public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
        return Vector3.Distance(p, a + ab * t);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(Grip, Tip);
    }
}
