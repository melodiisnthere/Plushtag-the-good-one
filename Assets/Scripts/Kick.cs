using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

public class Kick : NetworkBehaviour
{
    public NetworkIdentity playerIdentity;

    void OnTriggerEnter(Collider other)
    {
        // Only the server should handle the detection logic
        if (!isServer) return;

        NetworkIdentity otherIdentity = other.GetComponent<NetworkIdentity>();

        if (otherIdentity == null) return;

        // Prevent the owner of this object from triggering themselves (optional)
        if (otherIdentity == playerIdentity) return;

        // Ensure the target actually has a valid client connection
        if (otherIdentity.connectionToClient == null) return;

        // Trigger the death sequence on the target client instead of kicking/crashing them
        TargetDie(otherIdentity.connectionToClient);
    }

    // Tells the target client to start the death sequence (death screen, teleport to afterlife, etc.)
    [TargetRpc]
    void TargetDie(NetworkConnectionToClient conn)
    {
        DeathManager deathManager = FindObjectOfType<DeathManager>();
        if (deathManager != null)
        {
            deathManager.Die();
        }
        else
        {
            Debug.LogWarning("[Kick] No DeathManager found in scene. Cannot trigger death sequence.");
        }
    }
}