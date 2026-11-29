using UnityEngine;

/// <summary>
/// A sea floor chest. Hold a hand on it (or your head near it in the editor) for a moment to open it.
/// Gives mangos and sometimes a trinket. The lid swings open and the chest keeps glowing a little after.
/// </summary>
public class TreasureChest : MonoBehaviour
{
    [Tooltip("Rotates up when opened. Leave empty for no animation.")]
    public Transform lid;
    public Vector3 lidOpenEuler = new Vector3(-100f, 0f, 0f);
    public Light glow;
    public Transform loot;

    [Header("Opening")]
    public float holdSeconds = 1.2f;
    public float handRadius = 0.6f;
    [Tooltip("Used when the player has no hands tracked (editor testing).")]
    public float headRadius = 1.6f;

    public bool IsOpen { get; private set; }

    private float held;
    private Quaternion lidClosed;
    private float bobPhase;

    private void Start()
    {
        if (lid != null) lidClosed = lid.localRotation;
        if (loot != null) loot.gameObject.SetActive(false);
        bobPhase = Random.value * 6f;
    }

    private void Update()
    {
        DiveManager manager = DiveManager.Instance;
        if (manager == null || manager.diverStats == null) return;

        if (glow != null)
        {
            float pulse = IsOpen ? 0.5f : 0.7f + 0.3f * Mathf.Sin(Time.time * 2f + bobPhase);
            glow.intensity = pulse * 1.5f;
        }

        if (IsOpen)
        {
            if (lid != null)
                lid.localRotation = Quaternion.Slerp(lid.localRotation, lidClosed * Quaternion.Euler(lidOpenEuler), 4f * Time.deltaTime);
            return;
        }

        Vector3 center = transform.position + Vector3.up * 0.4f;
        if (manager.diverStats.TouchedBy(center, handRadius, headRadius))
        {
            held += Time.deltaTime;
            manager.SetInteractProgress(held / holdSeconds);
            if (held >= holdSeconds) Open(manager);
        }
        else
        {
            held = Mathf.Max(0f, held - Time.deltaTime * 2f);
        }
    }

    private void Open(DiveManager manager)
    {
        IsOpen = true;
        manager.ChestOpened();
        if (loot != null) loot.gameObject.SetActive(true);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.4f, handRadius);
    }
}
