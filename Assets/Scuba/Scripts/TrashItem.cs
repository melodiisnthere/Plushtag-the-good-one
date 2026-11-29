using UnityEngine;

/// <summary>
/// Litter on the sea floor. Touch it with a hand to clean it up for mangos.
/// It shrinks away when collected. A little bob and spin helps you spot it.
/// </summary>
public class TrashItem : MonoBehaviour
{
    public float handRadius = 0.45f;
    public float headRadius = 1.2f;
    public float spinSpeed = 20f;
    public float bobHeight = 0.08f;

    private bool collected;
    private Vector3 basePosition;
    private Vector3 baseScale;
    private float phase;

    private void Start()
    {
        basePosition = transform.position;
        baseScale = transform.localScale;
        phase = Random.value * 6f;
    }

    private void Update()
    {
        if (collected) return;

        transform.position = basePosition + Vector3.up * (Mathf.Sin(Time.time * 1.5f + phase) * bobHeight);
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        DiveManager manager = DiveManager.Instance;
        if (manager != null && manager.diverStats != null && manager.diverStats.TouchedBy(transform.position, handRadius, headRadius))
        {
            collected = true;
            manager.TrashPickedUp();
            StartCoroutine(Shrink());
        }
    }

    private System.Collections.IEnumerator Shrink()
    {
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            transform.localScale = baseScale * Mathf.Clamp01(1f - t / 0.35f);
            yield return null;
        }
        Destroy(gameObject);
    }
}
