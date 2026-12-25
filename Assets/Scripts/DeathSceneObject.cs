using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Registers a scene GameObject so DeathManager can disable it when the player dies
/// and re-enable it when the player returns from the afterlife.
///
/// This prevents the player from falling out of the map when the lobby map is
/// disabled while they are in the afterlife scene.
///
/// SETUP
///   - Add this component to any scene GameObject that should toggle on death/respawn.
///   - List the GameObjects to disable in "Disable When Dead".
///   - List the GameObjects to enable in "Enable When Dead" (optional).
///   - DeathManager calls OnPlayerDied() / OnPlayerRespawned() automatically.
/// </summary>
[DisallowMultipleComponent]
public class DeathSceneObject : MonoBehaviour
{
    [Header("Disable When Dead")]
    [Tooltip("GameObjects to disable when the player dies (e.g. lobby map).")]
    public List<GameObject> disableWhenDead = new List<GameObject>();

    [Header("Enable When Dead")]
    [Tooltip("GameObjects to enable when the player dies (optional).")]
    public List<GameObject> enableWhenDead = new List<GameObject>();

    private readonly List<GameObject> originallyDisabled = new List<GameObject>();

    public void OnPlayerDied()
    {
        foreach (var go in disableWhenDead)
        {
            if (go == null) continue;
            if (go.activeSelf)
            {
                go.SetActive(false);
                originallyDisabled.Add(go);
            }
        }

        foreach (var go in enableWhenDead)
        {
            if (go == null) continue;
            go.SetActive(true);
        }
    }

    public void OnPlayerRespawned()
    {
        // Re-enable anything we disabled.
        foreach (var go in originallyDisabled)
        {
            if (go == null) continue;
            go.SetActive(true);
        }
        originallyDisabled.Clear();

        // Disable anything we enabled when dead.
        foreach (var go in enableWhenDead)
        {
            if (go == null) continue;
            go.SetActive(false);
        }
    }
}
