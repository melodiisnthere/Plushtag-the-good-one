using UnityEngine;

/// <summary>
/// Angler fish: lives deep, drifts slowly and pulses its glowing lure. Divers who shine a light draw it in.
/// It creeps toward the diver, then lunges in a straight, committed line. Swim sideways or up as it lunges
/// to dodge. After a lunge it sinks back into the dark.
/// </summary>
public class AnglerFishAI : SwimmingAnimal
{
    private enum Phase { Lure, Lunge }

    [Header("Angler hunting")]
    [Tooltip("Starts the lunge from this distance.")]
    public float ambushRange = 8f;
    public float lureApproachSpeed = 1.6f;
    public float lungeSpeed = 13f;
    public float lungeDuration = 1.1f;
    [Tooltip("Degrees per second the lunge can turn. Very low: it commits to a line.")]
    public float lungeTrackingDegrees = 20f;
    [Tooltip("Seconds of staring at the lure before it can lunge (a small warning for the diver).")]
    public float minLureTime = 1.2f;

    [Header("Lure")]
    public Light lureLight;
    public Renderer lureRenderer;
    public float lureBaseIntensity = 2.5f;
    public Color lureColor = new Color(0.4f, 1f, 0.9f, 1f);

    private Phase phase;
    private float phaseTimer;
    private Vector3 lungeDirection;
    private MaterialPropertyBlock block;
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    protected override float SightBoostFromLight { get { return 1.8f; } }

    protected override void OnStateEntered(State state)
    {
        if (state == State.Chase)
        {
            phase = Phase.Lure;
            phaseTimer = 0f;
        }
    }

    protected override void Update()
    {
        base.Update();
        PulseLure();
    }

    protected override Vector3 ChaseVelocity(float dt)
    {
        Transform target = Target;
        if (target == null) return transform.forward * cruiseSpeed;

        phaseTimer += dt;
        Vector3 aim = lostTimer > 0f ? lastKnownTarget : target.position;
        float distance = Vector3.Distance(transform.position, aim);

        if (phase == Phase.Lure)
        {
            if (distance <= ambushRange && phaseTimer >= minLureTime)
            {
                phase = Phase.Lunge;
                phaseTimer = 0f;
                lungeDirection = DirectionTo(aim);
            }
            else
            {
                // Drift in, hovering gently up and down.
                Vector3 drift = DirectionTo(aim) * lureApproachSpeed;
                drift.y += Mathf.Sin(Time.time * 1.5f) * 0.4f;
                return drift;
            }
        }

        Vector3 wanted = DirectionTo(aim);
        float maxRadians = lungeTrackingDegrees * Mathf.Deg2Rad * dt;
        lungeDirection = Vector3.RotateTowards(lungeDirection, wanted, maxRadians, 0f).normalized;

        if (phaseTimer >= lungeDuration)
        {
            // Missed. Sink away and go back to patrolling deep.
            lastKnownTarget = aim;
            SetState(State.Retreat);
            return Vector3.down * cruiseSpeed;
        }

        return lungeDirection * lungeSpeed;
    }

    private void PulseLure()
    {
        float speed = CurrentState == State.Chase ? 6f : 2f;
        float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * speed);

        if (lureLight != null)
        {
            lureLight.color = lureColor;
            lureLight.intensity = lureBaseIntensity * pulse;
        }

        if (lureRenderer != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            lureRenderer.GetPropertyBlock(block);
            block.SetColor(EmissionId, lureColor * (pulse * 3f));
            lureRenderer.SetPropertyBlock(block);
        }
    }
}
