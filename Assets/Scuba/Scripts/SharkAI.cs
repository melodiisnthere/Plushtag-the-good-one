using UnityEngine;

/// <summary>
/// Shark: cruises the open water, notices the diver by sight or by splashing, then circles at a distance
/// before charging. The charge locks onto where the diver WAS and only tracks slowly, so a sideways dodge
/// at the last second makes it miss. After a miss or a bite it backs off and circles again.
/// </summary>
public class SharkAI : SwimmingAnimal
{
    private enum Phase { Circle, Charge }

    [Header("Shark hunting")]
    public float circleRadius = 11f;
    public Vector2 circleTimeRange = new Vector2(3f, 6f);
    public float chargeSpeed = 11f;
    public float chargeDuration = 2.6f;
    [Tooltip("How fast the charge can turn toward the diver, in degrees per second. Lower = easier to dodge.")]
    public float chargeTrackingDegrees = 45f;
    [Tooltip("Charges right away if the diver is closer than this.")]
    public float panicRange = 6f;

    private Phase phase;
    private float phaseTimer;
    private float circleTime;
    private float orbitDirection = 1f;
    private Vector3 chargeDirection;

    protected override void OnStateEntered(State state)
    {
        if (state != State.Chase) return;
        BeginCircle();
    }

    private void BeginCircle()
    {
        phase = Phase.Circle;
        phaseTimer = 0f;
        circleTime = Random.Range(circleTimeRange.x, circleTimeRange.y);
        orbitDirection = Random.value < 0.5f ? -1f : 1f;
    }

    private void BeginCharge(Transform target)
    {
        phase = Phase.Charge;
        phaseTimer = 0f;
        chargeDirection = DirectionTo(target.position);
    }

    protected override Vector3 ChaseVelocity(float dt)
    {
        Transform target = Target;
        if (target == null) return transform.forward * cruiseSpeed;

        phaseTimer += dt;
        Vector3 toTarget = target.position - transform.position;
        float distance = toTarget.magnitude;

        // Keep chasing the last place it saw the diver if the view is blocked.
        Vector3 aim = lostTimer > 0f ? lastKnownTarget : target.position;

        if (phase == Phase.Circle)
        {
            if (phaseTimer >= circleTime || distance < panicRange)
            {
                BeginCharge(target);
            }
            else
            {
                Vector3 flat = transform.position - aim;
                flat.y = 0f;
                if (flat.sqrMagnitude < 0.01f) flat = -transform.forward;
                Vector3 outward = flat.normalized;
                Vector3 tangent = Vector3.Cross(Vector3.up, outward) * orbitDirection;

                Vector3 ringPoint = aim + outward * circleRadius + tangent * 4f;
                // Drift up or down toward the diver's depth while circling.
                ringPoint.y = Mathf.Lerp(transform.position.y, aim.y, 0.5f);
                return DirectionTo(ringPoint) * chaseSpeed * 0.75f;
            }
        }

        // Charge: slow tracking so a dodge works.
        Vector3 wanted = DirectionTo(aim);
        float maxRadians = chargeTrackingDegrees * Mathf.Deg2Rad * dt;
        chargeDirection = Vector3.RotateTowards(chargeDirection, wanted, maxRadians, 0f).normalized;

        if (phaseTimer >= chargeDuration)
        {
            BeginCircle();   // missed
            return transform.forward * chaseSpeed * 0.6f;
        }

        return chargeDirection * chargeSpeed;
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, panicRange);
    }
}
