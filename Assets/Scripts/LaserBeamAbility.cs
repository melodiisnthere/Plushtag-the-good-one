using System.Collections;
using UnityEngine;

/// <summary>
/// A staff cosmetic ability that fires a cyan flat laser beam.
///
/// The beam is a visual line plus a raycast that stops at touchable objects
/// (walls, colliders) so it cannot pass through them.
///
/// SETUP
///   - Add this component to the cosmetic GameObject.
///   - Assign beamOrigin (the GameObject the beam fires from).
///   - Assign lineRenderer (a LineRenderer on this object or a child).
///   - Optionally assign beamSound (AudioClip) and an AudioSource.
///   - Call Fire() from your cosmetic activation logic (e.g. StaffMenu Enable button).
/// </summary>
[DisallowMultipleComponent]
public class LaserBeamAbility : MonoBehaviour
{
    [Header("Beam Source")]
    [Tooltip("The GameObject the laser fires from. Leave empty to use this object.")]
    public GameObject beamOrigin;

    [Header("Beam Visuals")]
    [Tooltip("The LineRenderer used to draw the cyan flat beam.")]
    public LineRenderer lineRenderer;
    [Tooltip("Color of the beam.")]
    public Color beamColor = Color.cyan;
    [Tooltip("Width of the beam line (flat thickness).")]
    public float beamWidth = 0.05f;
    [Tooltip("Maximum distance the beam can travel.")]
    public float beamLength = 100f;

    [Header("Timing")]
    [Tooltip("How long the beam stays active in seconds.")]
    public float blastDuration = 5f;
    [Tooltip("Cooldown between uses in seconds.")]
    public float cooldownDuration = 3f;

    [Header("Sound")]
    [Tooltip("Sound effect played when the beam fires.")]
    public AudioClip beamSound;
    [Tooltip("AudioSource to play the beam sound on.")]
    public AudioSource audioSource;

    [Header("Layers")]
    [Tooltip("Layers the beam can hit. It will stop at any collider on these layers.")]
    public LayerMask hitLayers = ~0;

    private bool isFiring;
    private float cooldownRemaining;
    private Coroutine blastRoutine;

    public bool IsOnCooldown => cooldownRemaining > 0f;
    public bool IsFiring => isFiring;

    private void Reset()
    {
        if (lineRenderer == null) lineRenderer = GetComponentInChildren<LineRenderer>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (beamOrigin == null) beamOrigin = gameObject;
    }

    private void Start()
    {
        if (lineRenderer == null)
        {
            Debug.LogWarning("[LaserBeamAbility] No LineRenderer assigned. Beam will not be visible.");
        }

        if (lineRenderer != null)
        {
            lineRenderer.startWidth = beamWidth;
            lineRenderer.endWidth = beamWidth;
            lineRenderer.startColor = beamColor;
            lineRenderer.endColor = beamColor;
            lineRenderer.enabled = false;
        }

        if (audioSource == null && beamSound != null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
    }

    private void Update()
    {
        if (cooldownRemaining > 0f)
        {
            cooldownRemaining -= Time.deltaTime;
            if (cooldownRemaining < 0f) cooldownRemaining = 0f;
        }
    }

    /// <summary>Fire the laser beam. Can only be called when not on cooldown.</summary>
    [ContextMenu("Fire Laser")]
    public void Fire()
    {
        if (isFiring || IsOnCooldown) return;

        Transform origin = beamOrigin != null ? beamOrigin.transform : transform;
        if (origin == null) return;

        // Play sound effect.
        if (audioSource != null && beamSound != null)
        {
            audioSource.PlayOneShot(beamSound);
        }

        // Raycast to find where the beam stops (cannot pass through touchable objects).
        RaycastHit hit;
        Vector3 direction = origin.forward;
        bool hitSomething = Physics.Raycast(origin.position, direction, out hit, beamLength, hitLayers);

        Vector3 endPoint = hitSomething ? hit.point : origin.position + direction * beamLength;

        // Draw the beam.
        if (lineRenderer != null)
        {
            lineRenderer.SetPosition(0, origin.position);
            lineRenderer.SetPosition(1, endPoint);
            lineRenderer.enabled = true;
        }

        isFiring = true;
        blastRoutine = StartCoroutine(BlastRoutine(blastDuration, endPoint));
    }

    private IEnumerator BlastRoutine(float duration, Vector3 endPoint)
    {
        yield return new WaitForSeconds(duration);

        if (lineRenderer != null) lineRenderer.enabled = false;
        isFiring = false;
        blastRoutine = null;

        cooldownRemaining = cooldownDuration;
    }

    /// <summary>Stop the beam early.</summary>
    [ContextMenu("Stop Laser")]
    public void Stop()
    {
        if (blastRoutine != null)
        {
            StopCoroutine(blastRoutine);
            blastRoutine = null;
        }
        if (lineRenderer != null) lineRenderer.enabled = false;
        isFiring = false;
    }
}
