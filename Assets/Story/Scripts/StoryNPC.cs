using TMPro;
using UnityEngine;

/// <summary>
/// A character the story can send you to. Walk close while a "Talk to NPC" objective points at this Id
/// and the conversation starts. Shows a floating name tag that faces you.
/// </summary>
public class StoryNPC : MonoBehaviour
{
    public string id = "captain";
    public string displayName = "Captain";
    public float talkRadius = 2.5f;
    public Vector3 labelOffset = new Vector3(0f, 2.3f, 0f);

    private Transform label;
    private Transform player;

    private void Start()
    {
        GameObject go = new GameObject("Name Tag");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = labelOffset;
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.text = displayName;
        text.fontSize = 3f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        label = go.transform;
    }

    private void Update()
    {
        if (player == null && Camera.main != null) player = Camera.main.transform;
        if (player == null) return;

        if (label != null)
        {
            Vector3 away = label.position - player.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f) label.rotation = Quaternion.LookRotation(away);
        }

        if (StoryManager.Instance != null && (player.position - transform.position).sqrMagnitude <= talkRadius * talkRadius)
            StoryManager.Instance.NotifyNpc(id);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, talkRadius);
    }
}
