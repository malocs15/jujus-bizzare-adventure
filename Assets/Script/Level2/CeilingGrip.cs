using UnityEngine;
using UnityEngine.InputSystem;

// The way out of Vanilla Ice's ultimate attack: a yellow light on the ceiling of the round room.
// Trap: the player is stuck under it but can still look around. If he aims at the light and
// presses Grab (right click), his Stand lifts him and holds on to the ceiling with one hand.
// Release: the Stand brings him down next to the boss and he can move again.
// The player and his Stand are not frozen by the time stop: Time.deltaTime.
[DefaultExecutionOrder(50)]   // after StandController and before the camera wall clip: last word on the pose
public class CeilingGrip : MonoBehaviour
{
    enum GripState { Idle, Trapped, Hanging, Landing }

    [Header("Aim")]
    public float aimTolerance = 15f;           // degrees between the view and the light
    public float lookUpPitch = -82f;           // the camera may look straight up while trapped
    public float hangingPitch = 15f;           // then it looks down at the boss

    [Header("Lift")]
    public float liftTime = 0.7f;
    public float landTime = 0.6f;
    public float standBelowCeiling = 2.35f;    // feet of the Stand, when its hand is on the ceiling
    public Vector3 playerFromStand = new Vector3(-0.26f, -0.85f, 0.35f);   // his right hand in the Stand's left hand
    public Vector3 landingOffset = new Vector3(0f, 0f, -3f);

    [Header("Room")]
    public float floorY = 0.5f;

    [Header("Yellow light")]
    public Light glow;
    public float idleIntensity = 25f;
    public float trapIntensity = 160f;

    public bool IsHanging => state == GripState.Hanging;
    public Vector3 FloorPoint => new Vector3(transform.position.x, floorY, transform.position.z);

    GripState state = GripState.Idle;
    float timer;
    Vector3 from;
    float normalMinPitch;

    PlayerMovement player;
    CharacterController body;
    StandController stand;
    StandCombat combat;
    StandGrab grab;
    Animator animator;
    ThirdPersonCamera view;
    InputAction grabAction;

    void Start()
    {
        player = FindFirstObjectByType<PlayerMovement>();
        body = player.GetComponent<CharacterController>();
        stand = player.GetComponent<StandController>();
        combat = player.GetComponent<StandCombat>();
        grab = player.GetComponent<StandGrab>();
        animator = player.GetComponentInChildren<Animator>();
        view = FindFirstObjectByType<ThirdPersonCamera>();
        normalMinPitch = view.minPitch;
        grabAction = InputSystem.actions.FindAction("Player/Grab", true);
        glow.intensity = idleIntensity;
    }

    // ---------- Called by the boss ----------

    public void Trap()
    {
        if (state != GripState.Idle) return;
        SetControl(false);
        view.minPitch = lookUpPitch;
        Enter(GripState.Trapped);
    }

    public void Release()
    {
        if (state == GripState.Hanging) Enter(GripState.Landing);
    }

    // ---------- States ----------

    void Enter(GripState next)
    {
        state = next;
        timer = 0f;
        from = player.transform.position;
    }

    void Update()
    {
        timer += Time.deltaTime;
        bool trapped = state == GripState.Trapped;
        glow.intensity = trapped ? trapIntensity * (0.75f + 0.25f * Mathf.Sin(Time.time * 5f)) : idleIntensity;

        switch (state)
        {
            case GripState.Trapped:
                // Slides to the exact middle of the room, then stays there
                MovePlayer(FloorPoint, 0.4f);
                animator.SetFloat(player.speedParameter, 0f);
                if (grabAction.WasPressedThisFrame()) TryHang();
                break;

            case GripState.Hanging:
                MovePlayer(StandPoint() + PlayerFromStand(), liftTime);
                SetAirborne(true);
                break;

            case GripState.Landing:
                MovePlayer(FloorPoint + landingOffset, landTime);
                if (timer >= landTime) Land();
                break;
        }
    }

    public bool TryHang()
    {
        if (state != GripState.Trapped || player.State == PlayerState.Dead || !AimingAtLight()) return false;
        if (stand.State == StandState.Hidden || stand.State == StandState.Dismissing) stand.ToggleStand();
        view.minPitch = hangingPitch;
        Enter(GripState.Hanging);
        return true;
    }

    bool AimingAtLight()
    {
        Transform cam = view.transform;
        return Vector3.Angle(cam.forward, transform.position - cam.position) <= aimTolerance;
    }

    void Land()
    {
        view.minPitch = normalMinPitch;
        SetAirborne(false);
        SetControl(true);
        Enter(GripState.Idle);
    }

    // ---------- Player ----------

    void MovePlayer(Vector3 target, float duration)
    {
        player.transform.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, timer / duration));
    }

    // The scripts that let the player act; the CharacterController too, because we move him by hand
    void SetControl(bool on)
    {
        if (player.State != PlayerState.Dead) player.ChangeState(PlayerState.Locomotion);
        combat.enabled = on;
        grab.enabled = on;
        player.enabled = on;
        body.enabled = on;
        stand.enabled = true;
    }

    void SetAirborne(bool on)
    {
        animator.SetBool(player.groundedParameter, !on);
        animator.SetBool(player.freeFallParameter, on);
    }

    // ---------- The Stand holds the ceiling ----------

    Vector3 StandPoint()
    {
        return transform.position + Vector3.down * standBelowCeiling;
    }

    Vector3 PlayerFromStand()
    {
        return player.transform.rotation * playerFromStand;
    }

    void LateUpdate()
    {
        if (state != GripState.Hanging && state != GripState.Landing) return;

        // Once it is out, the Stand can no longer be dismissed: it is holding the player
        if (stand.State == StandState.Following) stand.enabled = false;
        Transform standBody = stand.StandTransform;
        standBody.SetPositionAndRotation(player.transform.position - PlayerFromStand(), player.transform.rotation);

        Animator standAnimator = standBody.GetComponentInChildren<Animator>();
        if (standAnimator == null) return;
        PointArm(standAnimator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.up);
        PointArm(standAnimator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Vector3.down);
        PointArm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Vector3.up);
    }

    // Straightens an arm in a direction: each bone is turned so that the next one lies that way
    static void PointArm(Animator a, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 direction)
    {
        Transform u = a.GetBoneTransform(upper), l = a.GetBoneTransform(lower), h = a.GetBoneTransform(hand);
        if (u == null || l == null || h == null) return;
        u.rotation = Quaternion.FromToRotation(l.position - u.position, direction) * u.rotation;
        l.rotation = Quaternion.FromToRotation(h.position - l.position, direction) * l.rotation;
    }
}
