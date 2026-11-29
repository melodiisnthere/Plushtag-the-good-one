using UnityEngine;

/// <summary>
/// An invisible zone. When the player walks in, tells the story "reached place Id".
/// Needs a Collider set to Is Trigger. Optionally loads a scene too (SceneName).
/// </summary>
[RequireComponent(typeof(Collider))]
public class StoryTrigger : MonoBehaviour
{
    public string id = "boat_dock";
    [Tooltip("Optional: also load this scene when entered (must be in Build Settings).")]
    public string sceneName = "";

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<GorillaLocomotion.Player>() == null && !other.CompareTag("Player")) return;

        if (StoryManager.Instance != null) StoryManager.Instance.NotifyTrigger(id);
        if (!string.IsNullOrEmpty(sceneName)) SceneExitTrigger.Load(sceneName);
    }
}
