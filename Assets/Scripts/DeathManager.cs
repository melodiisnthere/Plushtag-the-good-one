using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages the death sequence. Replaces the old "kick" crash behavior.
///
/// When the player dies:
///   1. The "You Died" screen GameObject activates for deathScreenDuration seconds.
///   2. The player is teleported to the afterlife location (afterlifeTeleportPoint under afterlifeLocation).
///   3. All other players become invisible and their voices are muted.
///   4. Scene objects registered with DeathSceneObject are disabled/enabled accordingly.
///
/// Pressing "Go Back" reloads the scene, re-enables everything, and teleports the player to lobbySpawn.
///
/// SETUP
///   - Add this component to a GameObject in your scene (or the camera rig).
///   - Assign the references in the Inspector.
///   - Add DeathSceneObject to any scene GameObject that should be disabled when dead and re-enabled on return.
///   - Hook UI buttons to GoBack() and TestSequence().
/// </summary>
[DisallowMultipleComponent]
public class DeathManager : MonoBehaviour
{
    [Header("Death Screen")]
    [Tooltip("The 'You Died' screen GameObject (usually a child of your camera object).")]
    public GameObject deathScreen;
    [Tooltip("How many seconds the death screen stays active before despawning.")]
    public float deathScreenDuration = 4f;

    [Header("Afterlife Teleport")]
    [Tooltip("Name of the GameObject that is the afterlife teleport destination. Found by name at runtime.")]
    public string afterlifeLocationName = "Afterlife";
    [Tooltip("The specific teleport point within the afterlife to spawn at. If empty, uses afterlifeLocation's transform.")]
    public Transform afterlifeTeleportPoint;
    [Tooltip("The environment GameObject referenced for the afterlife.")]
    public GameObject environment;

    [Header("Lobby Respawn")]
    [Tooltip("The GameObject the player is teleported to when pressing Go Back.")]
    public Transform lobbySpawn;

    [Header("Other Players")]
    [Tooltip("Tag used to identify other player GameObjects. Used to hide them and mute their voices while dead.")]
    public string playerTag = "Player";
    [Tooltip("How long to wait after death before hiding other players and muting their voices.")]
    public float hidePlayersDelay = 0.5f;

    [Header("UI Buttons (optional)")]
    [Tooltip("Button that calls GoBack() to return from the afterlife.")]
    public Button goBackButton;
    [Tooltip("Button that calls TestSequence() to simulate a death.")]
    public Button testSequenceButton;

    private bool isDead;
    private Coroutine deathScreenRoutine;
    private readonly List<GameObject> hiddenPlayers = new List<GameObject>();
    private readonly List<AudioSource> mutedAudioSources = new List<AudioSource>();
    private Vector3 deathPosition;
    private Quaternion deathRotation;

    public static DeathManager Instance { get; private set; }
    public bool IsDead => isDead;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (goBackButton != null) goBackButton.onClick.AddListener(GoBack);
        if (testSequenceButton != null) testSequenceButton.onClick.AddListener(TestSequence);

        if (deathScreen != null) deathScreen.SetActive(false);
    }

    /// <summary>Trigger the full death sequence.</summary>
    [ContextMenu("Die")]
    public void Die()
    {
        if (isDead) return;
        isDead = true;

        deathPosition = transform.position;
        deathRotation = transform.rotation;

        // Show death screen for the configured duration, then despawn it.
        if (deathScreen != null)
        {
            deathScreen.SetActive(true);
            if (deathScreenRoutine != null) StopCoroutine(deathScreenRoutine);
            deathScreenRoutine = StartCoroutine(DespawnDeathScreenAfter(deathScreenDuration));
        }

        // Teleport to the afterlife.
        Transform destination = afterlifeTeleportPoint != null ? afterlifeTeleportPoint : FindAfterlifeLocation();
        if (destination != null)
        {
            Teleport(destination.position, destination.rotation);
        }
        else
        {
            Debug.LogWarning("[DeathManager] Could not find afterlife destination. Check afterlifeLocationName and afterlifeTeleportPoint.");
        }

        // Hide other players and mute their voices after a brief delay.
        StartCoroutine(HideOtherPlayersAfter(hidePlayersDelay));

        // Notify registered scene objects that the player is dead.
        foreach (var obj in FindObjectsOfType<DeathSceneObject>())
        {
            obj.OnPlayerDied();
        }

        Debug.Log("[DeathManager] Player died. Teleported to afterlife.");
    }

    /// <summary>Return from the afterlife: reload scene, re-enable everything, teleport to lobby spawn.</summary>
    [ContextMenu("Go Back")]
    public void GoBack()
    {
        if (!isDead) return;
        isDead = false;

        // Restore other players.
        RestoreOtherPlayers();

        // Notify registered scene objects that the player is back.
        foreach (var obj in FindObjectsOfType<DeathSceneObject>())
        {
            obj.OnPlayerRespawned();
        }

        // Reload the current scene to restore map state, then teleport to lobby spawn.
        StartCoroutine(ReloadAndReturnToLobby());
    }

    /// <summary>Simulate a death for testing.</summary>
    [ContextMenu("Test Sequence")]
    public void TestSequence()
    {
        Die();
    }

    // ------------------------------------------------------------------ internals

    private IEnumerator DespawnDeathScreenAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (deathScreen != null) deathScreen.SetActive(false);
        deathScreenRoutine = null;
    }

    private IEnumerator HideOtherPlayersAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        HideOtherPlayers();
    }

    private void HideOtherPlayers()
    {
        foreach (var go in GameObject.FindGameObjectsWithTag(playerTag))
        {
            if (go == gameObject) continue;

            // Disable renderers so the player is invisible.
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.enabled = false;
            }

            // Mute audio sources so you can't hear their voices.
            foreach (var audio in go.GetComponentsInChildren<AudioSource>())
            {
                audio.mute = true;
                mutedAudioSources.Add(audio);
            }

            hiddenPlayers.Add(go);
        }
    }

    private void RestoreOtherPlayers()
    {
        foreach (var go in hiddenPlayers)
        {
            if (go == null) continue;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.enabled = true;
            }
            foreach (var audio in go.GetComponentsInChildren<AudioSource>())
            {
                audio.mute = false;
            }
        }
        hiddenPlayers.Clear();
        mutedAudioSources.Clear();
    }

    private Transform FindAfterlifeLocation()
    {
        if (!string.IsNullOrEmpty(afterlifeLocationName))
        {
            var go = GameObject.Find(afterlifeLocationName);
            if (go != null) return go.transform;
        }
        return null;
    }

    private void Teleport(Vector3 position, Quaternion rotation)
    {
        var controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = false;
            transform.position = position;
            transform.rotation = rotation;
            controller.enabled = true;
        }
        else
        {
            transform.position = position;
            transform.rotation = rotation;
        }
    }

    private IEnumerator ReloadAndReturnToLobby()
    {
        // Small delay so UI can process the button click.
        yield return new WaitForSeconds(0.2f);

        // Reload the current scene to restore map state.
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);

        // After reload, teleport to lobby spawn. We do this on the next frame
        // so objects have been instantiated.
        yield return null;
        if (lobbySpawn != null)
        {
            Teleport(lobbySpawn.position, lobbySpawn.rotation);
        }
    }
}
