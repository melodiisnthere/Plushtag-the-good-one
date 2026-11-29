using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// Lets each player pick what they look like (Plush, Cat, or any model you add) and shows it to everyone.
///
/// SETUP (one time)
///   1. Open Assets/MirrorVR/Player.prefab.
///   2. Select the root object "Player" and click Add Component > CharacterSwitcher.
///      The list fills itself with "Plush" (your current model) and a built-in "Cat".
///   3. Add a CharacterMenu to the scene (see CharacterMenu.cs) so players can choose.
///
/// ADDING YOUR OWN CHARACTER
///   Click + on the Characters list and fill in:
///     Display Name          what the menu shows
///     Existing Model        drag a model that is already inside the Player prefab (like the Plush), OR
///     Head Model / Body Model / Hand Model
///                           drag a prefab into "Prefab". Head Model follows the headset, Body Model follows
///                           the torso, Hand Model is placed on BOTH hands (the left one is mirrored).
///                           Use Position / Euler Angles / Scale to line it up.
///   Spawned models have their colliders and rigidbodies removed so they cannot push anyone around.
///
/// Networking: the chosen number is a SyncVar, so late joiners see the right model too. The choice is saved
/// on this device and re-applied the next time the player joins.
/// </summary>
[DisallowMultipleComponent]
public class CharacterSwitcher : NetworkBehaviour
{
    public enum BuiltInModel { None, Cat }

    [Serializable]
    public class Attach
    {
        [Tooltip("Prefab to spawn. Leave empty for none.")]
        public GameObject prefab;
        public Vector3 position = Vector3.zero;
        public Vector3 eulerAngles = Vector3.zero;
        public Vector3 scale = Vector3.one;
    }

    [Serializable]
    public class Character
    {
        public string displayName = "New Character";

        [Header("Use a model that is already inside the Player prefab (like the Plush)")]
        public GameObject existingModel;

        [Header("Or use a built-in shape model")]
        public BuiltInModel builtIn = BuiltInModel.None;
        [Tooltip("Main colour for built-in models.")]
        public Color tint = new Color(0.95f, 0.62f, 0.25f, 1f);

        [Header("Or spawn your own prefabs")]
        public Attach headModel = new Attach();
        public Attach bodyModel = new Attach();
        [Tooltip("Placed on both hands. The left hand copy is mirrored.")]
        public Attach handModel = new Attach();

        [Tooltip("Show the head model to the player wearing it. Off by default because the camera sits inside it.")]
        public bool showHeadModelToOwner = false;
    }

    [Header("Characters")]
    public List<Character> characters = new List<Character>();

    [Header("References (found automatically by name)")]
    public Transform head;
    public Transform body;
    public Transform leftHand;
    public Transform rightHand;

    [Header("Built-in models")]
    [Tooltip("Optional. Material used for built-in shapes. Leave empty to borrow one from your Plush model.")]
    public Material shapeMaterial;

    /// <summary>The local player's switcher, or null if there is none yet.</summary>
    public static CharacterSwitcher Local { get; private set; }

    /// <summary>Raised on the local player whenever their character changes.</summary>
    public static event Action<int> LocalCharacterChanged;

    public int CurrentIndex { get { return characterIndex; } }

    private const string PrefKey = "PlushTag_Character";
    private const string PlushObjectName = "Plush tag model that looks at you correctly";

    [SyncVar(hook = nameof(OnCharacterIndexChanged))]
    private int characterIndex;

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<Material> createdMaterials = new List<Material>();

    // ------------------------------------------------------------------ setup

    private void Reset()
    {
        ResolveReferences();
        characters = DefaultCharacters();
    }

    private void Awake()
    {
        ResolveReferences();
        if (characters == null || characters.Count == 0) characters = DefaultCharacters();
    }

    private void ResolveReferences()
    {
        if (head == null) head = transform.Find("Head");
        if (body == null) body = transform.Find("Body");
        if (leftHand == null) leftHand = transform.Find("Left Hand");
        if (rightHand == null) rightHand = transform.Find("Right Hand");
    }

    private List<Character> DefaultCharacters()
    {
        Transform plush = FindDeep(transform, PlushObjectName);

        return new List<Character>
        {
            new Character
            {
                displayName = "Plush",
                existingModel = plush != null ? plush.gameObject : null,
            },
            new Character
            {
                displayName = "Cat",
                builtIn = BuiltInModel.Cat,
                tint = new Color(0.95f, 0.62f, 0.25f, 1f),
            },
        };
    }

    private static Transform FindDeep(Transform root, string name)
    {
        Queue<Transform> queue = new Queue<Transform>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            Transform current = queue.Dequeue();
            if (current.name == name) return current;
            for (int i = 0; i < current.childCount; i++) queue.Enqueue(current.GetChild(i));
        }
        return null;
    }

    // ------------------------------------------------------------------ networking

    public override void OnStartClient()
    {
        ResolveReferences();
        ApplyCharacter(characterIndex);
    }

    public override void OnStartLocalPlayer()
    {
        Local = this;

        int saved = PlayerPrefs.GetInt(PrefKey, 0);
        if (saved < 0 || saved >= characters.Count) saved = 0;
        if (saved != characterIndex) CmdSetCharacter(saved);
    }

    public override void OnStopLocalPlayer()
    {
        if (Local == this) Local = null;
    }

    private void OnDestroy()
    {
        if (Local == this) Local = null;
        ClearSpawned();
    }

    /// <summary>Pick a character by its position in the Characters list. Local player only.</summary>
    public void SetCharacter(int index)
    {
        if (!isLocalPlayer) return;
        if (characters == null || index < 0 || index >= characters.Count) return;

        PlayerPrefs.SetInt(PrefKey, index);
        CmdSetCharacter(index);
    }

    /// <summary>Cycle to the next character. Handy for a button.</summary>
    public void NextCharacter()
    {
        if (characters == null || characters.Count == 0) return;
        SetCharacter((characterIndex + 1) % characters.Count);
    }

    [Command]
    private void CmdSetCharacter(int index)
    {
        if (characters == null || index < 0 || index >= characters.Count) return;
        characterIndex = index;
    }

    private void OnCharacterIndexChanged(int oldValue, int newValue)
    {
        ApplyCharacter(newValue);
        if (isLocalPlayer && LocalCharacterChanged != null) LocalCharacterChanged(newValue);
    }

#if UNITY_EDITOR && ENABLE_LEGACY_INPUT_MANAGER
    private void Update()
    {
        // Editor testing: F9 cycles characters for the local player.
        if (isLocalPlayer && Input.GetKeyDown(KeyCode.F9)) NextCharacter();
    }
#endif

    // ------------------------------------------------------------------ applying a character

    private void ApplyCharacter(int index)
    {
        if (characters == null || characters.Count == 0) return;
        index = Mathf.Clamp(index, 0, characters.Count - 1);

        ClearSpawned();

        // Existing models (like the Plush) are simply switched on or off.
        for (int i = 0; i < characters.Count; i++)
        {
            Character c = characters[i];
            if (c != null && c.existingModel != null) c.existingModel.SetActive(i == index);
        }

        Character chosen = characters[index];
        if (chosen == null) return;

        if (chosen.builtIn == BuiltInModel.Cat) BuildCat(chosen);

        SpawnAttach(chosen.headModel, head, false, chosen.showHeadModelToOwner);
        SpawnAttach(chosen.bodyModel, body, false, true);
        SpawnAttach(chosen.handModel, rightHand, false, true);
        SpawnAttach(chosen.handModel, leftHand, true, true);
    }

    private void SpawnAttach(Attach attach, Transform parent, bool mirrorX, bool visibleToOwner)
    {
        if (attach == null || attach.prefab == null || parent == null) return;

        GameObject instance = Instantiate(attach.prefab, parent);
        Transform t = instance.transform;
        t.localPosition = attach.position;
        t.localRotation = Quaternion.Euler(attach.eulerAngles);
        t.localScale = mirrorX ? new Vector3(-attach.scale.x, attach.scale.y, attach.scale.z) : attach.scale;

        StripPhysics(instance);
        if (isLocalPlayer && !visibleToOwner) HideRenderers(instance);
        spawned.Add(instance);
    }

    private void ClearSpawned()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) Destroy(spawned[i]);
        }
        spawned.Clear();

        for (int i = 0; i < createdMaterials.Count; i++)
        {
            if (createdMaterials[i] != null) Destroy(createdMaterials[i]);
        }
        createdMaterials.Clear();
    }

    private static void StripPhysics(GameObject root)
    {
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
    }

    private static void HideRenderers(GameObject root)
    {
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
    }

    // ------------------------------------------------------------------ built-in cat

    private void BuildCat(Character character)
    {
        Color fur = character.tint;
        Color furDark = Color.Lerp(fur, Color.black, 0.25f);
        Color pink = new Color(0.98f, 0.62f, 0.68f, 1f);
        Color eyeColor = new Color(0.08f, 0.08f, 0.1f, 1f);
        Color whisker = new Color(0.95f, 0.95f, 0.95f, 1f);

        Material furMat = MakeMaterial(fur);
        Material darkMat = MakeMaterial(furDark);
        Material pinkMat = MakeMaterial(pink);
        Material eyeMat = MakeMaterial(eyeColor);
        Material whiskerMat = MakeMaterial(whisker);

        // Head: follows the headset.
        if (head != null)
        {
            Transform root = NewGroup("Cat Head", head);
            Part("Skull", PrimitiveType.Sphere, root, new Vector3(0f, 0f, 0.02f), Vector3.zero, new Vector3(0.30f, 0.26f, 0.28f), furMat);

            for (int side = -1; side <= 1; side += 2)
            {
                // Ears are tilted flat shapes, with a pink inner patch in front.
                Part("Ear", PrimitiveType.Cube, root, new Vector3(0.10f * side, 0.15f, 0.01f), new Vector3(0f, 0f, -35f * side), new Vector3(0.09f, 0.11f, 0.04f), furMat);
                Part("Inner Ear", PrimitiveType.Cube, root, new Vector3(0.10f * side, 0.145f, 0.035f), new Vector3(0f, 0f, -35f * side), new Vector3(0.05f, 0.07f, 0.01f), pinkMat);
                Part("Eye", PrimitiveType.Sphere, root, new Vector3(0.065f * side, 0.03f, 0.145f), Vector3.zero, new Vector3(0.045f, 0.055f, 0.03f), eyeMat);

                for (int w = 0; w < 3; w++)
                {
                    float tilt = (w - 1) * 12f;
                    Part("Whisker", PrimitiveType.Cube, root, new Vector3(0.12f * side, -0.025f + (w - 1) * 0.02f, 0.14f),
                        new Vector3(0f, 0f, tilt * side), new Vector3(0.14f, 0.004f, 0.004f), whiskerMat);
                }
            }

            Part("Nose", PrimitiveType.Sphere, root, new Vector3(0f, -0.01f, 0.155f), Vector3.zero, new Vector3(0.035f, 0.025f, 0.025f), pinkMat);

            if (isLocalPlayer && !character.showHeadModelToOwner) HideRenderers(root.gameObject);
        }

        // Body and tail: follow the torso.
        if (body != null)
        {
            Transform root = NewGroup("Cat Body", body);
            Part("Torso", PrimitiveType.Capsule, root, new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.26f, 0.22f, 0.26f), furMat);
            Part("Belly", PrimitiveType.Sphere, root, new Vector3(0f, -0.12f, 0.07f), Vector3.zero, new Vector3(0.18f, 0.2f, 0.12f), darkMat);

            Transform tail = NewGroup("Tail", root);
            tail.localPosition = new Vector3(0f, -0.2f, -0.12f);
            tail.localRotation = Quaternion.Euler(-50f, 0f, 0f);
            Part("Tail Shape", PrimitiveType.Capsule, tail, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.05f, 0.14f, 0.05f), furMat);
            tail.gameObject.AddComponent<CatTailSway>();
        }

        // Paws: one on each hand.
        BuildPaw(rightHand, furMat, pinkMat);
        BuildPaw(leftHand, furMat, pinkMat);
    }

    private void BuildPaw(Transform hand, Material furMat, Material padMat)
    {
        if (hand == null) return;
        Transform root = NewGroup("Cat Paw", hand);
        Part("Paw", PrimitiveType.Sphere, root, new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0.11f, 0.09f, 0.12f), furMat);
        Part("Pad", PrimitiveType.Sphere, root, new Vector3(0f, -0.032f, 0.04f), Vector3.zero, new Vector3(0.05f, 0.02f, 0.05f), padMat);
    }

    private Transform NewGroup(string name, Transform parent)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        spawned.Add(group);
        return group.transform;
    }

    private static void Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        Transform t = part.transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(euler);
        t.localScale = scale;

        Renderer renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Makes a plain-colour material, borrowing a shader that is already used by the Plush so it works in builds.</summary>
    private Material MakeMaterial(Color color)
    {
        Material source = shapeMaterial != null ? shapeMaterial : FindBorrowedMaterial();

        Material material;
        if (source != null)
        {
            material = new Material(source);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            material = new Material(shader);
        }

        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", null);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", null);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);

        createdMaterials.Add(material);
        return material;
    }

    private Material FindBorrowedMaterial()
    {
        foreach (Character c in characters)
        {
            if (c == null || c.existingModel == null) continue;
            foreach (Renderer r in c.existingModel.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
        }
        return null;
    }
}

/// <summary>Gentle side-to-side tail wag for the built-in cat.</summary>
public class CatTailSway : MonoBehaviour
{
    public float speed = 3f;
    public float angle = 22f;

    private Quaternion baseRotation;

    private void Start()
    {
        baseRotation = transform.localRotation;
    }

    private void Update()
    {
        transform.localRotation = baseRotation * Quaternion.Euler(0f, Mathf.Sin(Time.time * speed) * angle, 0f);
    }
}
