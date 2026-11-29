using UnityEngine;

/// <summary>
/// Swimming for the Gorilla Tag style rig. Put this on the SAME object as the GorillaLocomotion Player
/// (it needs the Rigidbody). Below the water surface it turns off gravity, adds drag and lets you swim by
/// pushing the water with your hands: sweep a hand backward to go forward. Above the surface everything is
/// switched back so normal movement works on the boat.
///
/// Editor testing without a headset: WASD to swim, Space up, Left Ctrl down (uses the camera direction).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class DiverSwim : MonoBehaviour
{
    [Header("Hands (found automatically from the Gorilla Player)")]
    public Transform leftHand;
    public Transform rightHand;

    [Header("Strokes")]
    [Tooltip("Speed gained per metre a hand sweeps through the water.")]
    public float strokePower = 2.2f;
    public float minStrokeDistance = 0.002f;
    public float maxSwimSpeed = 7f;

    [Header("Water feel")]
    public float waterDrag = 1.6f;
    [Tooltip("Slow sinking. 0 = perfectly neutral.")]
    public float sinkSpeed = 0.15f;

    [Header("Editor testing")]
    public float keyboardSpeed = 3.5f;

    public bool Underwater { get; private set; }

    private Rigidbody rb;
    private Vector3 lastLeftLocal;
    private Vector3 lastRightLocal;
    private bool hadHands;
    private bool defaultGravity;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        defaultGravity = rb.useGravity;
    }

    private void Start()
    {
        GorillaLocomotion.Player player = GetComponent<GorillaLocomotion.Player>();
        if (leftHand == null && player != null) leftHand = player.leftHandTransform;
        if (rightHand == null && player != null) rightHand = player.rightHandTransform;
    }

    private void FixedUpdate()
    {
        float surface = DiveManager.Instance != null ? DiveManager.Instance.surfaceY : 0f;
        Transform headRef = DiveManager.Instance != null ? DiveManager.Instance.diverTarget : null;
        float y = headRef != null ? headRef.position.y : transform.position.y;

        bool nowUnderwater = y < surface - 0.2f;
        if (nowUnderwater != Underwater)
        {
            Underwater = nowUnderwater;
            rb.useGravity = Underwater ? false : defaultGravity;
        }

        if (!Underwater)
        {
            hadHands = false;
            return;
        }

        float dt = Time.fixedDeltaTime;
        Vector3 v = GetVelocity();

        // Strokes: how far each hand moved relative to the body since last step.
        if (leftHand != null && rightHand != null)
        {
            Vector3 leftLocal = transform.InverseTransformPoint(leftHand.position);
            Vector3 rightLocal = transform.InverseTransformPoint(rightHand.position);

            if (hadHands)
            {
                v += StrokeImpulse(leftLocal - lastLeftLocal);
                v += StrokeImpulse(rightLocal - lastRightLocal);
            }

            lastLeftLocal = leftLocal;
            lastRightLocal = rightLocal;
            hadHands = true;
        }

#if ENABLE_LEGACY_INPUT_MANAGER && UNITY_EDITOR
        Transform cam = Camera.main != null ? Camera.main.transform : transform;
        Vector3 wish = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) wish += cam.forward;
        if (Input.GetKey(KeyCode.S)) wish -= cam.forward;
        if (Input.GetKey(KeyCode.D)) wish += cam.right;
        if (Input.GetKey(KeyCode.A)) wish -= cam.right;
        if (Input.GetKey(KeyCode.Space)) wish += Vector3.up;
        if (Input.GetKey(KeyCode.LeftControl)) wish += Vector3.down;
        if (wish.sqrMagnitude > 0.01f) v = Vector3.Lerp(v, wish.normalized * keyboardSpeed, 1f - Mathf.Exp(-3f * dt));
#endif

        // Drag, a tiny sink, and a speed cap.
        v *= Mathf.Exp(-waterDrag * dt);
        v += Vector3.down * (sinkSpeed * dt);
        v = Vector3.ClampMagnitude(v, maxSwimSpeed);
        SetVelocity(v);
    }

    private Vector3 StrokeImpulse(Vector3 localDelta)
    {
        if (localDelta.magnitude < minStrokeDistance) return Vector3.zero;
        // Pushing the water backward pushes you forward.
        Vector3 worldDelta = transform.TransformDirection(localDelta);
        return -worldDelta * strokePower;
    }

    private Vector3 GetVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
    }

    private void SetVelocity(Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}
