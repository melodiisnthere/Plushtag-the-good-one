using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TrinketDef
{
    public string name = "Old Coin";
    [Tooltip("Higher = found more often.")]
    public float weight = 10f;
    [Tooltip("Extra mangos paid out when you surface with it.")]
    public int mangoBonus = 10;

    public TrinketDef() { }
    public TrinketDef(string name, float weight, int bonus) { this.name = name; this.weight = weight; mangoBonus = bonus; }
}

/// <summary>
/// Runs a scuba dive: scatters chests and trash on the sea floor, tracks what the player found, and pays out
/// when they surface. Dying loses half of the unbanked mangos.
///
/// Mangos found during the dive are "pending" until you swim back to the surface (that banks them into the
/// <see cref="MangoWallet"/>). Trinkets are kept in a collection (PlayerPrefs "trinket_NAME").
/// </summary>
public class DiveManager : MonoBehaviour
{
    public static DiveManager Instance { get; private set; }

    [Header("Player")]
    public DiverStats diverStats;
    [Tooltip("What animals look at (the player's head). Found automatically.")]
    public Transform diverTarget;

    [Header("Water")]
    public float surfaceY = 0f;
    public LayerMask floorMask = ~0;

    [Header("Loot scattering")]
    public Vector3 areaCenter = Vector3.zero;
    public Vector2 areaSize = new Vector2(160f, 160f);
    public GameObject chestPrefab;
    public int chestCount = 6;
    public GameObject[] trashPrefabs;
    public int trashCount = 24;
    [Tooltip("Keep chests and trash at least this far deep.")]
    public float minDepth = 3f;

    [Header("Rewards")]
    public Vector2Int chestMangos = new Vector2Int(15, 45);
    [Range(0f, 1f)] public float trinketChance = 0.6f;
    public int trashMangos = 3;
    public int allTrashBonus = 50;
    public List<TrinketDef> trinkets = new List<TrinketDef>
    {
        new TrinketDef("Old Coin", 30, 5),
        new TrinketDef("Sea Glass", 25, 8),
        new TrinketDef("Pearl", 15, 20),
        new TrinketDef("Golden Shell", 10, 30),
        new TrinketDef("Ancient Compass", 6, 50),
        new TrinketDef("Mermaid Comb", 3, 80),
        new TrinketDef("Crystal Skull", 1, 150),
    };

    // ---- state

    public int PendingMangos { get; private set; }
    public int ChestsOpened { get; private set; }
    public int TrashCleaned { get; private set; }
    public int TrashTotal { get; private set; }
    public int ChestsTotal { get; private set; }
    public IReadOnlyList<string> PendingTrinkets { get { return pendingTrinkets; } }
    public float InteractProgress { get; private set; }

    public event Action<string> ToastRaised;

    private readonly List<string> pendingTrinkets = new List<string>();
    private readonly List<GameObject> spawned = new List<GameObject>();
    private int pendingBonusPaid;
    private bool wentDeep;
    private Vector3 startPosition;
    private Quaternion startRotation;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (diverStats == null) diverStats = FindFirstObjectByType<DiverStats>();
        if (diverTarget == null)
        {
            if (diverStats != null && diverStats.head != null) diverTarget = diverStats.head;
            else if (Camera.main != null) diverTarget = Camera.main.transform;
        }
        if (diverStats != null)
        {
            startPosition = diverStats.transform.position;
            startRotation = diverStats.transform.rotation;
        }

        ScatterLoot();
        Toast("Find chests, clean trash, avoid sharks!");
    }

    private void Update()
    {
        // Progress is re-set every frame by whatever the player is holding on to.
        InteractProgress = Mathf.MoveTowards(InteractProgress, 0f, Time.deltaTime * 4f);

        if (diverStats == null || diverStats.head == null || diverStats.IsDead) return;

        if (diverStats.Depth > 4f) wentDeep = true;
        if (wentDeep && diverStats.IsSafe) Bank();
    }

    // ------------------------------------------------------------------ loot

    public void ScatterLoot()
    {
        for (int i = 0; i < spawned.Count; i++) if (spawned[i] != null) Destroy(spawned[i]);
        spawned.Clear();
        ChestsTotal = 0;
        TrashTotal = 0;

        if (chestPrefab != null)
        {
            for (int i = 0; i < chestCount; i++)
            {
                if (TryFindFloor(out Vector3 point, out Vector3 normal))
                {
                    Quaternion rot = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                    GameObject chest = Instantiate(chestPrefab, point, rot);
                    spawned.Add(chest);
                    ChestsTotal++;
                }
            }
        }

        if (trashPrefabs != null && trashPrefabs.Length > 0)
        {
            for (int i = 0; i < trashCount; i++)
            {
                GameObject prefab = trashPrefabs[UnityEngine.Random.Range(0, trashPrefabs.Length)];
                if (prefab == null) continue;
                if (TryFindFloor(out Vector3 point, out Vector3 normal))
                {
                    Quaternion rot = Quaternion.Euler(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f));
                    GameObject trash = Instantiate(prefab, point + normal * 0.25f, rot);
                    spawned.Add(trash);
                    TrashTotal++;
                }
            }
        }
    }

    private bool TryFindFloor(out Vector3 point, out Vector3 normal)
    {
        for (int i = 0; i < 20; i++)
        {
            Vector3 origin = areaCenter + new Vector3(
                UnityEngine.Random.Range(-areaSize.x * 0.5f, areaSize.x * 0.5f),
                0f,
                UnityEngine.Random.Range(-areaSize.y * 0.5f, areaSize.y * 0.5f));
            origin.y = surfaceY + 5f;

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 500f, floorMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y > surfaceY - minDepth) continue;
                if (hit.normal.y < 0.6f) continue;   // too steep
                point = hit.point;
                normal = hit.normal;
                return true;
            }
        }

        point = Vector3.zero;
        normal = Vector3.up;
        return false;
    }

    // ------------------------------------------------------------------ rewards

    public void AddMangos(int amount, string reason)
    {
        PendingMangos += amount;
        Toast("+" + amount + " mangos" + (string.IsNullOrEmpty(reason) ? "" : " (" + reason + ")"));
    }

    public string ChestOpened()
    {
        ChestsOpened++;
        AddMangos(UnityEngine.Random.Range(chestMangos.x, chestMangos.y + 1), "chest");

        string trinket = null;
        if (UnityEngine.Random.value <= trinketChance) trinket = RollTrinket();
        if (trinket != null)
        {
            pendingTrinkets.Add(trinket);
            Toast("Found: " + trinket + "!");
        }
        return trinket;
    }

    public void TrashPickedUp()
    {
        TrashCleaned++;
        AddMangos(trashMangos, "trash");

        if (TrashTotal > 0 && TrashCleaned >= TrashTotal && pendingBonusPaid == 0)
        {
            pendingBonusPaid = allTrashBonus;
            AddMangos(allTrashBonus, "ocean cleaned!");
        }
    }

    private string RollTrinket()
    {
        float total = 0f;
        for (int i = 0; i < trinkets.Count; i++) total += Mathf.Max(0f, trinkets[i].weight);
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < trinkets.Count; i++)
        {
            roll -= Mathf.Max(0f, trinkets[i].weight);
            if (roll <= 0f) return trinkets[i].name;
        }
        return trinkets[trinkets.Count - 1].name;
    }

    private int TrinketBonus(string name)
    {
        for (int i = 0; i < trinkets.Count; i++) if (trinkets[i].name == name) return trinkets[i].mangoBonus;
        return 0;
    }

    /// <summary>Surfacing: pending loot becomes real.</summary>
    public void Bank()
    {
        if (PendingMangos <= 0 && pendingTrinkets.Count == 0) { wentDeep = false; return; }

        int total = PendingMangos;
        for (int i = 0; i < pendingTrinkets.Count; i++)
        {
            string key = "trinket_" + pendingTrinkets[i];
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            total += TrinketBonus(pendingTrinkets[i]);
        }
        PlayerPrefs.Save();

        MangoWallet.Add(total);
        Toast("Dive complete! +" + total + " mangos banked");

        PendingMangos = 0;
        pendingTrinkets.Clear();
        wentDeep = false;
    }

    public static int TrinketCount(string name)
    {
        return PlayerPrefs.GetInt("trinket_" + name, 0);
    }

    // ------------------------------------------------------------------ death

    public void OnDiverDied()
    {
        int lost = PendingMangos / 2;
        PendingMangos -= lost;
        pendingTrinkets.Clear();
        Toast("You passed out! Lost " + lost + " mangos and your trinkets.");
        Invoke(nameof(Respawn), 2.5f);
    }

    private void Respawn()
    {
        if (diverStats == null) return;

        Rigidbody rb = diverStats.body;
        if (rb != null)
        {
            rb.isKinematic = true;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif
            rb.angularVelocity = Vector3.zero;
        }

        diverStats.transform.SetPositionAndRotation(startPosition, startRotation);
        Physics.SyncTransforms();
        if (rb != null) rb.isKinematic = false;

        diverStats.ResetStats();
        wentDeep = false;
    }

    // ------------------------------------------------------------------ misc

    public void SetInteractProgress(float value)
    {
        InteractProgress = Mathf.Max(InteractProgress, Mathf.Clamp01(value));
    }

    public void Toast(string message)
    {
        if (ToastRaised != null) ToastRaised(message);
    }
}
