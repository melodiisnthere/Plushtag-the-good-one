using System;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Oxygen, health and dive light for the player. Put this on the same object as the player's Rigidbody
/// (the GorillaLocomotion Player object). Sharks and anglers bite through <see cref="TakeDamage"/>.
///
/// Controls: left hand Y button (or L key in the editor) toggles the dive light.
/// Oxygen drains while the head is underwater, faster the deeper you go, and refills at the surface.
/// </summary>
public class DiverStats : MonoBehaviour
{
    [Header("References (found automatically if empty)")]
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;
    public Rigidbody body;

    [Header("Oxygen (seconds of air)")]
    public float maxOxygen = 150f;
    [Tooltip("Extra drain per metre of depth, as a fraction. 0.02 = 20% faster at 10 m.")]
    public float depthDrain = 0.02f;
    public float surfaceRefillPerSecond = 40f;

    [Header("Health")]
    public int maxHealth = 100;
    public float surfaceHealPerSecond = 8f;
    public float invulnerableAfterHit = 1.5f;

    [Header("Dive light")]
    public Light diveLight;
    public bool startWithLightOn = true;

    public float Oxygen { get; private set; }
    public float Health { get; private set; }
    public bool IsLightOn { get { return diveLight != null && diveLight.enabled; } }
    /// <summary>Smoothed swim speed in m/s (animals hear fast swimmers).</summary>
    public float Speed { get; private set; }
    public float Depth { get { return head == null ? 0f : Mathf.Max(0f, SurfaceY - head.position.y); } }
    /// <summary>True when the head is at the surface: animals ignore the player.</summary>
    public bool IsSafe { get { return head != null && head.position.y > SurfaceY - 0.6f; } }
    public bool IsDead { get; private set; }

    public event Action<int> Damaged;
    public event Action Died;

    private float SurfaceY { get { return DiveManager.Instance != null ? DiveManager.Instance.surfaceY : 0f; } }

    private Vector3 lastHeadPos;
    private float hitTimer;
    private bool lastToggle;

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        Oxygen = maxOxygen;
        Health = maxHealth;
    }

    private void Start()
    {
        FindReferences();
        lastHeadPos = head != null ? head.position : transform.position;
        EnsureLight();
        if (diveLight != null) diveLight.enabled = startWithLightOn;
    }

    private void FindReferences()
    {
        GorillaLocomotion.Player player = GetComponent<GorillaLocomotion.Player>();
        if (player == null) player = GorillaLocomotion.Player.Instance;

        if (head == null)
        {
            if (player != null && player.headCollider != null) head = player.headCollider.transform;
            else if (Camera.main != null) head = Camera.main.transform;
        }
        if (leftHand == null && player != null) leftHand = player.leftHandTransform;
        if (rightHand == null && player != null) rightHand = player.rightHandTransform;
    }

    private void EnsureLight()
    {
        if (diveLight != null || head == null) return;
        Transform cam = Camera.main != null ? Camera.main.transform : head;
        GameObject go = new GameObject("Dive Light");
        go.transform.SetParent(cam, false);
        diveLight = go.AddComponent<Light>();
        diveLight.type = LightType.Spot;
        diveLight.range = 30f;
        diveLight.spotAngle = 65f;
        diveLight.intensity = 4f;
        diveLight.color = new Color(0.85f, 0.95f, 1f);
    }

    private void Update()
    {
        if (IsDead) return;
        float dt = Time.deltaTime;

        if (head != null)
        {
            float instant = (head.position - lastHeadPos).magnitude / Mathf.Max(dt, 0.0001f);
            Speed = Mathf.Lerp(Speed, instant, 1f - Mathf.Exp(-6f * dt));
            lastHeadPos = head.position;
        }

        hitTimer -= dt;

        if (IsSafe)
        {
            Oxygen = Mathf.Min(maxOxygen, Oxygen + surfaceRefillPerSecond * dt);
            Health = Mathf.Min(maxHealth, Health + surfaceHealPerSecond * dt);
        }
        else
        {
            float drain = 1f + Depth * depthDrain;
            Oxygen -= drain * dt;
            if (Oxygen <= 0f)
            {
                Oxygen = 0f;
                // Out of air: take damage over time.
                Health -= 10f * dt;
                if (Health <= 0f) Die();
            }
        }

        ReadLightToggle();
    }

    private void ReadLightToggle()
    {
        bool pressed = false;
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (left.isValid && left.TryGetFeatureValue(CommonUsages.secondaryButton, out bool value)) pressed = value;

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKey(KeyCode.L)) pressed = true;
#endif

        if (pressed && !lastToggle && diveLight != null) diveLight.enabled = !diveLight.enabled;
        lastToggle = pressed;
    }

    public void TakeDamage(int amount, Vector3 knockback)
    {
        if (IsDead || hitTimer > 0f || IsSafe) return;
        hitTimer = invulnerableAfterHit;

        Health -= amount;
        if (body != null && !body.isKinematic)
        {
            body.AddForce(knockback, ForceMode.VelocityChange);
        }

        if (Damaged != null) Damaged(amount);
        if (DiveManager.Instance != null) DiveManager.Instance.Toast("Ouch! -" + amount + " HP");

        if (Health <= 0f) Die();
    }

    private void Die()
    {
        if (IsDead) return;
        IsDead = true;
        if (Died != null) Died();
        if (DiveManager.Instance != null) DiveManager.Instance.OnDiverDied();
    }

    /// <summary>Called by DiveManager after respawning.</summary>
    public void ResetStats()
    {
        IsDead = false;
        Oxygen = maxOxygen;
        Health = maxHealth;
        hitTimer = 1.5f;
    }

    /// <summary>True if a hand is within handRadius of the point, or the head is within headRadius.</summary>
    public bool TouchedBy(Vector3 point, float handRadius, float headRadius)
    {
        if (leftHand != null && (leftHand.position - point).sqrMagnitude <= handRadius * handRadius) return true;
        if (rightHand != null && (rightHand.position - point).sqrMagnitude <= handRadius * handRadius) return true;
        return head != null && (head.position - point).sqrMagnitude <= headRadius * headRadius;
    }
}
