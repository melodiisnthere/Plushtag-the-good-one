using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Walk into this zone to load another scene (for example the boat back to the island).</summary>
[RequireComponent(typeof(Collider))]
public class SceneExitTrigger : MonoBehaviour
{
    public string sceneName = "StoryMode";

    private static bool loading;

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void Awake() { loading = false; }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<GorillaLocomotion.Player>() == null && !other.CompareTag("Player")) return;
        Load(sceneName);
    }

    public static void Load(string scene)
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogWarning("Scene '" + scene + "' is not in Build Settings (File > Build Profiles > Scene List).");
            return;
        }
        loading = true;
        SceneManager.LoadScene(scene);
    }
}
