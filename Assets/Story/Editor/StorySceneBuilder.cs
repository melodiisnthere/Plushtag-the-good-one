using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Plush Tag > Story > Build Story Scene
/// Makes Assets/Scenes/StoryMode.unity: a small island hub with a dock, a captain NPC, and chapter 1
/// already wired up (talk to the captain, walk the dock, dive, come back with 50 mangos).
/// The story text is placeholder. Edit it on the Story Manager object in the Inspector.
/// </summary>
public static class StorySceneBuilder
{
    private const string Root = "Assets/Story";
    private const string ScenePath = "Assets/Scenes/StoryMode.unity";
    private const string RigPath = "Assets/Resources/GorillaPrefabs/Gorilla Rig.prefab";

    [MenuItem("Plush Tag/Story/Build Story Scene")]
    public static void Build()
    {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Story scene", "Assets/Scenes/StoryMode.unity already exists. Rebuild it from scratch?", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        Random.InitState(42);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.66f, 0.72f);
        RenderSettings.fog = false;

        GameObject sun = new GameObject("Sunlight");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        BuildIsland();
        StoryNPC captain = BuildCaptain();
        BuildDockTrigger();
        GameObject player = BuildPlayer();

        GameObject managerObject = new GameObject("Story Manager");
        StoryManager manager = managerObject.AddComponent<StoryManager>();
        manager.chapters = DefaultChapters();
        manager.ui = player != null ? player.GetComponentInChildren<StoryDialogueUI>(true) : null;
        manager.resetOnPlay = false;

        EditorSceneManager.SaveScene(scene, ScenePath);
        ScubaSceneBuilder.AddToBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Story scene built",
            "Saved Assets/Scenes/StoryMode.unity and added it to Build Settings.\n" +
            "Edit the story on the Story Manager object. Plush Tag > Story > Reset Story Progress starts over.\n" +
            "In the editor, Space or click advances dialogue. If you haven't yet, run Plush Tag > Scuba > Build Scuba Scene so the dive scene exists.", "OK");
    }

    [MenuItem("Plush Tag/Story/Reset Story Progress")]
    public static void Reset()
    {
        StoryManager.ResetProgress();
        Debug.Log("Story progress reset.");
    }

    // ------------------------------------------------------------------ story content

    private static List<StoryChapter> DefaultChapters()
    {
        StoryChapter one = new StoryChapter { title = "Washed Ashore" };

        one.beats.Add(new StoryBeat
        {
            id = "wake",
            speaker = "Narrator",
            lines = new[]
            {
                "You wake up on a warm beach. Salt in your fur, mango trees swaying overhead.",
                "Somewhere down the dock, someone is shouting at the sea.",
            },
            objective = StoryObjectiveType.TalkToNpc,
            targetId = "captain",
            hint = "Walk up to the Captain",
            afterSpeaker = "Captain",
            afterLines = new[]
            {
                "Ha! You're awake. Thought the tide had taken you.",
                "This reef used to be gorgeous. Now it's full of junk, and there's sunken treasure down there too.",
            },
        });

        one.beats.Add(new StoryBeat
        {
            id = "dock",
            speaker = "Captain",
            lines = new[] { "Take my boat out and dive. Clean up what you can, grab what shines.", "And watch for sharks. Angler fish too, if you go deep." },
            objective = StoryObjectiveType.ReachTrigger,
            targetId = "boat_dock",
            hint = "Walk to the end of the dock",
        });

        one.beats.Add(new StoryBeat
        {
            id = "launch",
            speaker = "Captain",
            lines = new string[0],
            objective = StoryObjectiveType.LoadScene,
            sceneName = "ScubaDive",
        });

        one.beats.Add(new StoryBeat
        {
            id = "mangos",
            speaker = "Captain",
            lines = new string[0],
            objective = StoryObjectiveType.EarnMangos,
            amount = 50,
            hint = "Bring back 50 mangos from a dive",
            afterLines = new[] { "Now THAT is a haul! Mangos for the island, and a cleaner reef.", "Come find me soon. There is more to this story." },
        });

        return new List<StoryChapter> { one };
    }

    // ------------------------------------------------------------------ world

    private static void BuildIsland()
    {
        Material sand = Mat("Island Sand", new Color(0.82f, 0.74f, 0.52f));
        Material grass = Mat("Island Grass", new Color(0.3f, 0.55f, 0.25f));
        Material wood = Mat("Dock Wood", new Color(0.5f, 0.33f, 0.18f));
        Material water = Mat("Story Water", new Color(0.15f, 0.5f, 0.75f));
        Material trunk = Mat("Palm Trunk", new Color(0.4f, 0.28f, 0.16f));

        Box("Ocean", new Vector3(0f, -0.9f, 0f), new Vector3(400f, 1f, 400f), water);
        Box("Island Sand", new Vector3(0f, -0.4f, 0f), new Vector3(44f, 1f, 44f), sand);
        Box("Island Grass", new Vector3(0f, -0.35f, -6f), new Vector3(30f, 1f, 28f), grass);
        Box("Dock", new Vector3(0f, 0.05f, 28f), new Vector3(3.5f, 0.3f, 18f), wood);

        for (int i = 0; i < 8; i++)
        {
            float x = Random.Range(-16f, 16f);
            float z = Random.Range(-18f, 6f);
            if (Mathf.Abs(x) < 4f && z > -2f) continue;

            GameObject palm = new GameObject("Palm Tree");
            palm.transform.position = new Vector3(x, 0.1f, z);

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = "Trunk";
            stem.transform.SetParent(palm.transform, false);
            stem.transform.localPosition = new Vector3(0f, 2f, 0f);
            stem.transform.localScale = new Vector3(0.4f, 2f, 0.4f);
            stem.GetComponent<MeshRenderer>().sharedMaterial = trunk;

            GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            leaves.name = "Leaves";
            Object.DestroyImmediate(leaves.GetComponent<Collider>());
            leaves.transform.SetParent(palm.transform, false);
            leaves.transform.localPosition = new Vector3(0f, 4.4f, 0f);
            leaves.transform.localScale = new Vector3(3.2f, 1.1f, 3.2f);
            leaves.GetComponent<MeshRenderer>().sharedMaterial = grass;
        }
    }

    private static StoryNPC BuildCaptain()
    {
        Material coat = Mat("Captain Coat", new Color(0.15f, 0.25f, 0.5f));
        Material hat = Mat("Captain Hat", new Color(0.95f, 0.95f, 0.9f));

        GameObject root = new GameObject("Captain");
        root.transform.position = new Vector3(5f, 0.2f, 7f);
        root.transform.rotation = Quaternion.Euler(0f, -120f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 1f, 0f);
        body.GetComponent<MeshRenderer>().sharedMaterial = coat;

        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = "Hat";
        Object.DestroyImmediate(cap.GetComponent<Collider>());
        cap.transform.SetParent(root.transform, false);
        cap.transform.localPosition = new Vector3(0f, 2.1f, 0f);
        cap.transform.localScale = new Vector3(0.7f, 0.12f, 0.7f);
        cap.GetComponent<MeshRenderer>().sharedMaterial = hat;

        StoryNPC npc = root.AddComponent<StoryNPC>();
        npc.id = "captain";
        npc.displayName = "Captain";
        return npc;
    }

    private static void BuildDockTrigger()
    {
        GameObject go = new GameObject("Dock End Trigger");
        go.transform.position = new Vector3(0f, 1.5f, 35f);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(3.5f, 3f, 2f);
        StoryTrigger trigger = go.AddComponent<StoryTrigger>();
        trigger.id = "boat_dock";
        trigger.sceneName = "ScubaDive";
    }

    private static GameObject BuildPlayer()
    {
        GameObject rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
        GameObject playerObject;
        Camera cam;
        Vector3 spawn = new Vector3(0f, 1.6f, 0f);

        if (rigAsset != null)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigAsset);
            GorillaLocomotion.Player locomotion = rig.GetComponentInChildren<GorillaLocomotion.Player>();
            playerObject = locomotion != null ? locomotion.gameObject : rig;
            rig.transform.position += spawn - playerObject.transform.position;

            cam = null;
            foreach (Camera c in rig.GetComponentsInChildren<Camera>(true))
            {
                if (c.name == "Main Camera") { cam = c; break; }
                if (cam == null) cam = c;
            }
        }
        else
        {
            playerObject = new GameObject("Player");
            playerObject.transform.position = spawn;
            Rigidbody body = playerObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            playerObject.AddComponent<SphereCollider>().radius = 0.3f;

            GameObject camObject = new GameObject("Main Camera");
            camObject.tag = "MainCamera";
            camObject.transform.SetParent(playerObject.transform, false);
            cam = camObject.AddComponent<Camera>();
            camObject.AddComponent<AudioListener>();
        }

        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            if (cam.GetComponent<StoryDialogueUI>() == null) cam.gameObject.AddComponent<StoryDialogueUI>();
        }
        return cam != null ? cam.gameObject : playerObject;
    }

    // ------------------------------------------------------------------ helpers

    private static GameObject Box(string name, Vector3 pos, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static Material Mat(string name, Color color)
    {
        string path = Root + "/Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
