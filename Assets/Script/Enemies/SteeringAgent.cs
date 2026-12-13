using UnityEngine;

// Home-made steering (no NavMesh): seek, pursuit and raycast obstacle avoidance.
// It moves the transform directly. The owner calls Tick() once per frame with WorldTime.
public class SteeringAgent : MonoBehaviour
{
    [Header("Movement")]
    public float maxSpeed = 4f;
    public float maxForce = 12f;          // how fast the velocity can change
    public float turnSpeed = 540f;        // degrees per second
    public bool planar = true;            // ground enemies stay at the same height

    [Header("Obstacle avoidance")]
    public float lookAhead = 3f;          // length of the front ray
    public float whiskerAngle = 35f;      // angle of the two side rays
    public float bodyRadius = 0.5f;
    public float eyeHeight = 1f;          // rays start above the floor
    public float avoidWeight = 2f;
    public LayerMask obstacleLayers = ~0;

    [Header("Wander")]
    public float wanderDistance = 3f;     // circle centre, in front of the agent
    public float wanderRadius = 2f;
    public float wanderJitter = 120f;     // how fast the aim drifts, degrees per second

    [HideInInspector] public Transform ignoreTarget;   // the player: chased, not avoided

    public Vector3 Velocity { get; private set; }

    Vector3 steering;   // force requested this frame
    float wanderAngle;

    // Head straight to a point.
    public void Seek(Vector3 target)
    {
        Vector3 desired = Keep(target - transform.position).normalized * maxSpeed;
        steering += desired - Velocity;
    }

    // Head to where a moving target will be when we reach it.
    public void Pursue(Vector3 targetPosition, Vector3 targetVelocity)
    {
        float distance = Vector3.Distance(transform.position, targetPosition);
        float prediction = distance / Mathf.Max(maxSpeed, 0.01f);
        Seek(targetPosition + targetVelocity * prediction);
    }

    // Run straight away from a point: the opposite of Seek.
    public void Flee(Vector3 threat)
    {
        Vector3 desired = Keep(transform.position - threat).normalized * maxSpeed;
        steering += desired - Velocity;
    }

    // Run away from where a moving threat will be: the opposite of Pursue (Reynolds evade).
    public void Evade(Vector3 threatPosition, Vector3 threatVelocity)
    {
        float distance = Vector3.Distance(transform.position, threatPosition);
        float prediction = distance / Mathf.Max(maxSpeed, 0.01f);
        Flee(threatPosition + threatVelocity * prediction);
    }

    // Roam randomly: aim at a point drifting on a circle in front of the agent (Reynolds wander).
    // dt is the caller's WorldTime delta, so wandering freezes with the time stop.
    public void Wander(float dt)
    {
        wanderAngle += Random.Range(-wanderJitter, wanderJitter) * dt;
        Vector3 forward = Flat(Velocity).sqrMagnitude > 0.01f ? Flat(Velocity).normalized : Flat(transform.forward).normalized;
        Vector3 centre = transform.position + forward * wanderDistance;
        Vector3 offset = Quaternion.AngleAxis(wanderAngle, Vector3.up) * forward * wanderRadius;
        Seek(centre + offset);
    }

    // Slow down, stopping in about a quarter of a second.
    public void Brake()
    {
        steering += -Velocity * 4f;
    }

    public void Tick(float dt)
    {
        if (Velocity.sqrMagnitude > 0.01f) steering += Avoidance() * avoidWeight;

        steering = Vector3.ClampMagnitude(steering, maxForce);
        Velocity = Vector3.ClampMagnitude(Keep(Velocity + steering * dt), maxSpeed);
        transform.position += Velocity * dt;

        Vector3 look = Flat(Velocity);
        if (look.sqrMagnitude > 0.01f)
        {
            Quaternion wanted = Quaternion.LookRotation(look);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * dt);
        }
        steering = Vector3.zero;
    }

    // Three rays in front: a hit pushes away from the wall and along it.
    Vector3 Avoidance()
    {
        Vector3 forward = Flat(Velocity).normalized;
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 push = Vector3.zero;

        for (int i = -1; i <= 1; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(i * whiskerAngle, Vector3.up) * forward;
            float length = i == 0 ? lookAhead : lookAhead * 0.6f;
            if (!Physics.SphereCast(origin, bodyRadius, dir, out RaycastHit hit, length,
                                    obstacleLayers, QueryTriggerInteraction.Ignore)) continue;
            if (hit.normal.y > 0.7f) continue;                                   // floor or slope
            if (hit.transform.IsChildOf(transform)) continue;                    // ourselves
            if (ignoreTarget != null && hit.transform.IsChildOf(ignoreTarget)) continue;

            Vector3 normal = Flat(hit.normal).normalized;
            Vector3 along = Vector3.Cross(Vector3.up, normal);                   // slide along the wall
            if (Vector3.Dot(along, i == 0 ? transform.right : -dir) < 0f) along = -along;
            float strength = 1f - hit.distance / length;                         // closer = stronger
            push += (normal * 0.5f + along) * strength * maxSpeed;
        }
        return push;
    }

    Vector3 Keep(Vector3 v) => planar ? Flat(v) : v;
    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, origin + transform.forward * lookAhead);
    }
}