using UnityEngine;

/// <summary>
/// Base class for animals that swim in 3D water with no NavMesh: patrol, hear/see the diver, chase,
/// bite, retreat. Steering uses probe casts to go around rocks and the sea floor, stays between the
/// floor and the surface, and moves up and down like a real swimmer (pitching nose up/down, tail wag).
///
/// You do not add this directly. Use <see cref="SharkAI"/> or <see cref="AnglerFishAI"/>.
/// </summary>
public abstract class SwimmingAnimal : MonoBehaviour
{
    public enum State { Patrol, Investigate, Chase, Retreat }

    [Header("Swimming")]
    public float cruiseSpeed = 3f;
    public float chaseSpeed = 6f;
    public float acceleration = 4f;
    public float turnSpeed = 2.5f;
    [Tooltip("Max nose up/down angle in degrees.")]
    public float maxPitch = 40f;

    [Header("Roaming area (world space)")]
    public Vector3 roamCenter = Vector3.zero;
    public Vector3 roamExtents = new Vector3(60f, 10f, 60f);
    [Tooltip("Never swim above this height (the surface).")]
    public float surfaceY = 0f;
    [Tooltip("Keep this far above the floor.")]
    public float floorClearance = 1.5f;
    public float surfaceMargin = 1.5f;

    [Header("Avoiding walls")]
    public LayerMask obstacleMask = ~0;
    public float probeDistance = 6f;
    public float bodyRadius = 0.6f;

    [Header("Senses")]
    public float sightRange = 25f;
    [Range(10f, 180f)] public float sightHalfAngle = 70f;
    [Tooltip("Hears the diver this close if they are swimming fast (kicking, splashing).")]
    public float hearingRange = 10f;
    public float noisySpeed = 2.5f;
    [Tooltip("Seconds it keeps chasing after losing sight.")]
    public float memoryTime = 6f;

    [Header("Biting")]
    public float biteRange = 1.8f;
    public int biteDamage = 25;
    public float biteKnockback = 6f;
    public float retreatTime = 5f;

    [Header("Visuals (optional)")]
    [Tooltip("Child that wiggles side to side as the animal swims. Leave empty to skip.")]
    public Transform wiggleRoot;
    public float wiggleAmount = 12f;

    public State CurrentState { get; protected set; }

    protected Vector3 velocity;
    protected Vector3 waypoint;
    protected Vector3 lastKnownTarget;
    protected float lostTimer;
    protected float stateTimer;
    protected float scareTimer;
    protected Vector3 scareFrom;

    private float wigglePhase;
    private float repickTimer;

    // ------------------------------------------------------------------ target

    protected Transform Target
    {
        get { return DiveManager.Instance != null ? DiveManager.Instance.diverTarget : null; }
    }

    protected DiverStats TargetStats
    {
        get { return DiveManager.Instance != null ? DiveManager.Instance.diverStats : null; }
    }

    protected virtual void Start()
    {
        if (roamCenter == Vector3.zero) roamCenter = transform.position;
        wigglePhase = Random.value * 10f;
        PickWaypoint();
        CurrentState = State.Patrol;
    }

    // ------------------------------------------------------------------ main loop

    protected virtual void Update()
    {
        float dt = Time.deltaTime;
        stateTimer += dt;
        if (scareTimer > 0f) scareTimer -= dt;

        Think(dt);

        Vector3 desired = DesiredVelocity(dt);
        desired = ApplyAvoidance(desired);
        desired = ApplyDepthLimits(desired);

        velocity = Vector3.Lerp(velocity, desired, 1f - Mathf.Exp(-acceleration * dt));
        Move(dt);
        Animate(dt);
    }

    protected void SetState(State state)
    {
        if (CurrentState == state) return;
        CurrentState = state;
        stateTimer = 0f;
        OnStateEntered(state);
    }

    protected virtual void OnStateEntered(State state) { }

    // ------------------------------------------------------------------ thinking

    private void Think(float dt)
    {
        Transform target = Target;
        bool sensed = target != null && CanSense(target);

        if (scareTimer > 0f)
        {
            SetState(State.Retreat);
            return;
        }

        switch (CurrentState)
        {
            case State.Patrol:
            case State.Investigate:
                if (sensed)
                {
                    lastKnownTarget = target.position;
                    lostTimer = 0f;
                    SetState(State.Chase);
                }
                else if (CurrentState == State.Investigate && ReachedWaypoint(2f))
                {
                    SetState(State.Patrol);
                    PickWaypoint();
                }
                else if (CurrentState == State.Patrol)
                {
                    repickTimer += dt;
                    if (ReachedWaypoint(3f) || repickTimer > 20f) PickWaypoint();
                }
                break;

            case State.Chase:
                if (sensed)
                {
                    lastKnownTarget = target.position;
                    lostTimer = 0f;
                    TryBite(target);
                }
                else
                {
                    lostTimer += dt;
                    if (lostTimer > memoryTime)
                    {
                        waypoint = lastKnownTarget;
                        SetState(State.Investigate);
                    }
                }
                break;

            case State.Retreat:
                if (stateTimer > retreatTime && scareTimer <= 0f)
                {
                    SetState(State.Patrol);
                    PickWaypoint();
                }
                break;
        }
    }

    protected bool CanSense(Transform target)
    {
        DiverStats stats = TargetStats;
        if (stats != null && stats.IsSafe) return false;

        Vector3 to = target.position - transform.position;
        float distance = to.magnitude;
        if (distance < 0.01f) return true;

        float range = sightRange;
        if (stats != null && stats.IsLightOn) range *= SightBoostFromLight;

        // Hearing: close and making noise.
        if (stats != null && distance <= hearingRange && stats.Speed > noisySpeed) return true;

        if (distance > range) return false;

        // Already chasing: keep tracking inside the range without needing the exact view cone.
        bool inCone = Vector3.Angle(transform.forward, to) <= sightHalfAngle;
        if (!inCone && CurrentState != State.Chase) return false;

        return HasLineOfSight(target.position);
    }

    protected virtual float SightBoostFromLight { get { return 1.3f; } }

    protected bool HasLineOfSight(Vector3 point)
    {
        Vector3 origin = transform.position;
        Vector3 to = point - origin;
        return !Physics.Raycast(origin, to.normalized, to.magnitude - 0.5f, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>Called by flares, lights or anything else that should drive the animal away.</summary>
    public void Scare(Vector3 from, float seconds)
    {
        scareFrom = from;
        scareTimer = Mathf.Max(scareTimer, seconds);
    }

    // ------------------------------------------------------------------ steering

    protected virtual Vector3 DesiredVelocity(float dt)
    {
        switch (CurrentState)
        {
            case State.Chase:
                return ChaseVelocity(dt);

            case State.Retreat:
            {
                Vector3 away = transform.position - (scareTimer > 0f ? scareFrom : lastKnownTarget);
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                Vector3 point = transform.position + away.normalized * 20f;
                point.y = Mathf.Clamp(point.y, roamCenter.y - roamExtents.y, roamCenter.y + roamExtents.y);
                return (point - transform.position).normalized * chaseSpeed;
            }

            case State.Investigate:
                return DirectionTo(waypoint) * cruiseSpeed * 1.2f;

            default:
                return DirectionTo(waypoint) * cruiseSpeed;
        }
    }

    /// <summary>What the animal does while hunting. Shark and angler override this.</summary>
    protected abstract Vector3 ChaseVelocity(float dt);

    /// <summary>Called while chasing and the diver is sensed. Default: bite if close enough.</summary>
    protected virtual void TryBite(Transform target)
    {
        if (Vector3.Distance(transform.position, target.position) > biteRange) return;

        DiverStats stats = TargetStats;
        if (stats != null) stats.TakeDamage(biteDamage, (target.position - transform.position).normalized * biteKnockback);

        lastKnownTarget = target.position;
        SetState(State.Retreat);
    }

    protected Vector3 DirectionTo(Vector3 point)
    {
        Vector3 d = point - transform.position;
        return d.sqrMagnitude < 0.0001f ? transform.forward : d.normalized;
    }

    protected bool ReachedWaypoint(float radius)
    {
        return (waypoint - transform.position).sqrMagnitude < radius * radius;
    }

    protected void PickWaypoint()
    {
        repickTimer = 0f;

        for (int i = 0; i < 10; i++)
        {
            Vector3 candidate = roamCenter + new Vector3(
                Random.Range(-roamExtents.x, roamExtents.x),
                Random.Range(-roamExtents.y, roamExtents.y),
                Random.Range(-roamExtents.z, roamExtents.z));
            candidate.y = Mathf.Min(candidate.y, surfaceY - surfaceMargin);

            // Stay above the sea floor at that spot (a point under the floor is never reachable).
            if (Physics.Raycast(new Vector3(candidate.x, surfaceY, candidate.z), Vector3.down, out RaycastHit floorHit, 500f, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                float minY = floorHit.point.y + floorClearance + bodyRadius;
                if (candidate.y < minY) candidate.y = Mathf.Min(minY + Random.Range(0f, 2f), surfaceY - surfaceMargin);
            }

            if (Physics.CheckSphere(candidate, bodyRadius * 2f, obstacleMask, QueryTriggerInteraction.Ignore)) continue;

            Vector3 to = candidate - transform.position;
            if (Physics.SphereCast(transform.position, bodyRadius, to.normalized, out RaycastHit hit, to.magnitude, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                // Path is blocked. Still accept the nearest of ten tries if nothing better turns up.
                if (i < 9) continue;
            }

            waypoint = candidate;
            return;
        }

        waypoint = transform.position + transform.forward * 8f;
    }

    /// <summary>Bends the desired direction away from nearby walls, rocks and the floor.</summary>
    private Vector3 ApplyAvoidance(Vector3 desired)
    {
        float speed = desired.magnitude;
        if (speed < 0.01f) return desired;

        Vector3 dir = desired / speed;
        Vector3 steer = Vector3.zero;
        Vector3 origin = transform.position;

        Vector3 right = Vector3.Cross(Vector3.up, dir);
        if (right.sqrMagnitude < 0.001f) right = transform.right;
        right.Normalize();
        Vector3 up = Vector3.Cross(dir, right).normalized;

        Vector3[] probes =
        {
            dir,
            (dir + right * 0.6f).normalized,
            (dir - right * 0.6f).normalized,
            (dir + up * 0.6f).normalized,
            (dir - up * 0.6f).normalized,
        };

        float reach = probeDistance + speed * 0.4f;

        for (int i = 0; i < probes.Length; i++)
        {
            if (Physics.SphereCast(origin, bodyRadius, probes[i], out RaycastHit hit, reach, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                float closeness = 1f - Mathf.Clamp01(hit.distance / reach);
                steer += hit.normal * closeness * (i == 0 ? 2.5f : 1.2f);
            }
        }

        if (steer.sqrMagnitude < 0.0001f) return desired;

        Vector3 blended = (dir + steer).normalized;
        return blended * speed;
    }

    /// <summary>Keeps the animal in the water column: above the floor, below the surface.</summary>
    private Vector3 ApplyDepthLimits(Vector3 desired)
    {
        Vector3 pos = transform.position;

        float ceiling = surfaceY - surfaceMargin;
        if (pos.y > ceiling && desired.y > 0f) desired.y = -Mathf.Abs(desired.y) * 0.5f - 0.5f;

        if (Physics.Raycast(pos, Vector3.down, out RaycastHit floor, floorClearance + 6f, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            float gap = floor.distance;
            if (gap < floorClearance)
            {
                float push = 1f - gap / floorClearance;
                desired.y = Mathf.Max(desired.y, 0f) + push * 3f;
            }
        }

        return desired;
    }

    // ------------------------------------------------------------------ motion

    private void Move(float dt)
    {
        if (velocity.sqrMagnitude < 0.0001f) return;

        Vector3 step = velocity * dt;

        // Last-resort safety: never move into a solid.
        if (Physics.SphereCast(transform.position, bodyRadius * 0.8f, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, obstacleMask, QueryTriggerInteraction.Ignore)
            && !hit.collider.transform.IsChildOf(transform))
        {
            velocity = Vector3.ProjectOnPlane(velocity, hit.normal);
            step = velocity * dt;
        }

        transform.position += step;

        Vector3 dir = velocity.normalized;

        // Limit pitch so the animal tilts up and down like swimming, but never flips.
        float pitchLimit = Mathf.Sin(maxPitch * Mathf.Deg2Rad);
        dir.y = Mathf.Clamp(dir.y, -pitchLimit, pitchLimit);
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-turnSpeed * dt));
    }

    private void Animate(float dt)
    {
        if (wiggleRoot == null) return;
        float speedFactor = Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.01f, chaseSpeed));
        wigglePhase += dt * (3f + speedFactor * 7f);
        wiggleRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(wigglePhase) * wiggleAmount * (0.4f + speedFactor), 0f);
    }

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.4f);
        Vector3 center = Application.isPlaying ? roamCenter : (roamCenter == Vector3.zero ? transform.position : roamCenter);
        Gizmos.DrawWireCube(center, roamExtents * 2f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, biteRange);
        if (Application.isPlaying)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, waypoint);
        }
    }
}
