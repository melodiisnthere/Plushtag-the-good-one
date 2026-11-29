using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Plush Tag > Scuba > Build Scuba Scene
/// Creates prefabs (shark, angler fish, chest, trash) and a ready-to-play dive scene at
/// Assets/Scenes/ScubaDive.unity. Everything is built from simple shapes so you can swap in real models later:
/// open a prefab, delete the shapes, drop your model in, keep the scripts.
/// </summary>
public static class ScubaSceneBuilder
{
    private const string Root = "Assets/Scuba";
    private const string ScenePath = "Assets/Scenes/ScubaDive.unity";
    private const string RigPath = "Assets/Resources/GorillaPrefabs/Gorilla Rig.prefab";

    private const float SurfaceY = 0f;
    private const float HalfSize = 100f;
    private const int Cells = 100;

    [MenuItem("Plush Tag/Scuba/Build Scuba Scene")]
    public static void Build()
    {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Scuba scene", "Assets/Scenes/ScubaDive.unity already exists. Rebuild it from scratch?", "Rebuild", "Cancel"))
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Random.InitState(1234);
        EnsureFolder(Root, "Prefabs");
        EnsureFolder(Root, "Materials");
        EnsureFolder(Root, "Generated");

        GameObject shark = MakeShark();
        GameObject angler = MakeAngler();
        GameObject chest = MakeChest();
        GameObject[] trash = { MakeBottle(), MakeCan(), MakeTire(), MakeBag() };

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SetupLighting();
        Mesh seabed = BuildSeabed();
        BuildScenery();
        BuildSurfaceAndBoat();
        GameObject player = BuildPlayer();
        DiverStats stats = player.GetComponent<DiverStats>();

        // Dive manager
        GameObject managerObject = new GameObject("Dive Manager");
        DiveManager manager = managerObject.AddComponent<DiveManager>();
        manager.diverStats = stats;
        manager.surfaceY = SurfaceY;
        manager.areaCenter = Vector3.zero;
        manager.areaSize = new Vector2(150f, 150f);
        manager.chestPrefab = chest;
        manager.trashPrefabs = trash;
        manager.chestCount = 6;
        manager.trashCount = 24;

        // Animals
        GameObject animals = new GameObject("Animals");
        for (int i = 0; i < 3; i++)
        {
            Vector3 center = new Vector3(Random.Range(-45f, 45f), -14f, Random.Range(-45f, 45f));
            SpawnAnimal(shark, animals.transform, "Shark " + (i + 1), center, new Vector3(55f, 9f, 55f));
        }
        for (int i = 0; i < 2; i++)
        {
            Vector3 center = new Vector3(Random.Range(-40f, 40f), -30f, Random.Range(-40f, 40f));
            SpawnAnimal(angler, animals.transform, "Angler Fish " + (i + 1), center, new Vector3(50f, 5f, 50f));
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("Scuba scene built",
            "Saved Assets/Scenes/ScubaDive.unity and added it to Build Settings.\nPress Play. In the editor: WASD swims, Space up, Left Ctrl down, L toggles the light.", "OK");
    }

    // ------------------------------------------------------------------ player

    private static GameObject BuildPlayer()
    {
        GameObject rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
        GameObject playerObject;
        Camera cam;

        if (rigAsset != null)
        {
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigAsset);
            GorillaLocomotion.Player locomotion = rig.GetComponentInChildren<GorillaLocomotion.Player>();
            playerObject = locomotion != null ? locomotion.gameObject : rig;

            Vector3 target = new Vector3(0f, SurfaceY + 1.6f, 0f);
            rig.transform.position += target - playerObject.transform.position;

            cam = FindRigCamera(rig);
        }
        else
        {
            playerObject = new GameObject("Diver");
            playerObject.transform.position = new Vector3(0f, SurfaceY + 1.6f, 0f);
            Rigidbody body = playerObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.useGravity = true;
            playerObject.AddComponent<SphereCollider>().radius = 0.3f;

            GameObject camObject = new GameObject("Main Camera");
            camObject.tag = "MainCamera";
            camObject.transform.SetParent(playerObject.transform, false);
            cam = camObject.AddComponent<Camera>();
            camObject.AddComponent<AudioListener>();
        }

        if (playerObject.GetComponent<Rigidbody>() == null)
        {
            Debug.LogWarning("Scuba builder: the Gorilla Rig has no Rigidbody on its Player object. Swimming needs one.");
        }
        else
        {
            if (playerObject.GetComponent<DiverSwim>() == null) playerObject.AddComponent<DiverSwim>();
        }

        if (playerObject.GetComponent<DiverStats>() == null) playerObject.AddComponent<DiverStats>();

        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.18f, 0.3f);
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 400f);
            if (cam.GetComponent<DiveHUD>() == null) cam.gameObject.AddComponent<DiveHUD>();
            playerObject.GetComponent<DiverStats>().head = cam.transform;
        }

        return playerObject;
    }

    private static Camera FindRigCamera(GameObject rig)
    {
        Camera[] cameras = rig.GetComponentsInChildren<Camera>(true);
        foreach (Camera c in cameras) if (c.name == "Main Camera") return c;
        return cameras.Length > 0 ? cameras[0] : null;
    }

    // ------------------------------------------------------------------ world

    private static void SetupLighting()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.18f, 0.3f);
        RenderSettings.fogDensity = 0.018f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.3f, 0.42f);
        RenderSettings.skybox = null;

        GameObject sun = new GameObject("Sunlight");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.65f, 0.85f, 1f);
        light.intensity = 0.9f;
        sun.transform.rotation = Quaternion.Euler(60f, -30f, 0f);
    }

    private static float HeightAt(float x, float z)
    {
        float h = -32f
            + 10f * Mathf.PerlinNoise(x * 0.02f + 100f, z * 0.02f + 100f)
            + 4f * Mathf.PerlinNoise(x * 0.07f, z * 0.07f);

        // Flatter near the boat so the first dive is easy to read.
        float centerDist = Mathf.Sqrt(x * x + z * z);
        h = Mathf.Lerp(-18f, h, Mathf.Clamp01(centerDist / 40f));

        // Rising walls around the edge keep players and animals inside.
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        float wall = Mathf.Clamp01((edge - (HalfSize - 18f)) / 16f);
        h += wall * wall * 70f;
        return h;
    }

    private static Mesh BuildSeabed()
    {
        int n = Cells + 1;
        Vector3[] verts = new Vector3[n * n];
        Vector2[] uvs = new Vector2[n * n];
        float cell = HalfSize * 2f / Cells;

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                float wx = -HalfSize + x * cell;
                float wz = -HalfSize + z * cell;
                verts[z * n + x] = new Vector3(wx, HeightAt(wx, wz), wz);
                uvs[z * n + x] = new Vector2(x * 0.25f, z * 0.25f);
            }
        }

        int[] tris = new int[Cells * Cells * 6];
        int t = 0;
        for (int z = 0; z < Cells; z++)
        {
            for (int x = 0; x < Cells; x++)
            {
                int a = z * n + x;
                int b = a + n;
                int c = a + 1;
                int d = b + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = c; tris[t++] = b; tris[t++] = d;
            }
        }

        Mesh mesh = new Mesh { name = "Seabed" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        string path = Root + "/Generated/Seabed.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        GameObject go = new GameObject("Seabed");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = Mat("Sand", new Color(0.62f, 0.58f, 0.42f), 0.1f);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return mesh;
    }

    private static void BuildScenery()
    {
        GameObject scenery = new GameObject("Scenery");
        Material rock = Mat("Rock", new Color(0.28f, 0.3f, 0.33f), 0.2f);
        Material kelp = Mat("Kelp", new Color(0.1f, 0.45f, 0.2f), 0.3f);

        for (int i = 0; i < 40; i++)
        {
            float x = Random.Range(-HalfSize + 25f, HalfSize - 25f);
            float z = Random.Range(-HalfSize + 25f, HalfSize - 25f);
            if (Mathf.Sqrt(x * x + z * z) < 14f) continue;

            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            r.name = "Rock";
            r.transform.SetParent(scenery.transform);
            Vector3 scale = new Vector3(Random.Range(3f, 9f), Random.Range(2f, 6f), Random.Range(3f, 9f));
            r.transform.localScale = scale;
            r.transform.position = new Vector3(x, HeightAt(x, z) + scale.y * 0.2f, z);
            r.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
            r.GetComponent<MeshRenderer>().sharedMaterial = rock;
        }

        for (int i = 0; i < 90; i++)
        {
            float x = Random.Range(-HalfSize + 20f, HalfSize - 20f);
            float z = Random.Range(-HalfSize + 20f, HalfSize - 20f);
            GameObject k = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            k.name = "Kelp";
            k.transform.SetParent(scenery.transform);
            Object.DestroyImmediate(k.GetComponent<Collider>());
            float h = Random.Range(2f, 5f);
            k.transform.localScale = new Vector3(0.3f, h, 0.3f);
            k.transform.position = new Vector3(x, HeightAt(x, z) + h, z);
            k.GetComponent<MeshRenderer>().sharedMaterial = kelp;
        }
    }

    private static void BuildSurfaceAndBoat()
    {
        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "Water Surface";
        Object.DestroyImmediate(surface.GetComponent<Collider>());
        surface.transform.position = new Vector3(0f, SurfaceY, 0f);
        surface.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // faces down: seen from underwater
        surface.transform.localScale = new Vector3(600f, 600f, 1f);
        surface.GetComponent<MeshRenderer>().sharedMaterial = TransparentMat("Water Surface", new Color(0.35f, 0.7f, 0.9f, 0.45f));

        GameObject boat = new GameObject("Dive Boat");
        Material wood = Mat("Boat Wood", new Color(0.55f, 0.36f, 0.2f), 0.3f);
        Material white = Mat("Boat White", new Color(0.9f, 0.92f, 0.95f), 0.4f);

        GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hull.name = "Hull";
        hull.transform.SetParent(boat.transform);
        hull.transform.localScale = new Vector3(7f, 1f, 3f);
        hull.transform.position = new Vector3(0f, SurfaceY + 0.1f, 0f);
        hull.GetComponent<MeshRenderer>().sharedMaterial = wood;

        GameObject cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cabin.name = "Cabin";
        cabin.transform.SetParent(boat.transform);
        cabin.transform.localScale = new Vector3(2.2f, 1.8f, 2.4f);
        cabin.transform.position = new Vector3(-2f, SurfaceY + 1.5f, 0f);
        cabin.GetComponent<MeshRenderer>().sharedMaterial = white;

        // Walk onto this end of the deck to go back to the story island (needs the StoryMode scene in Build Settings).
        GameObject exit = new GameObject("Return To Island");
        exit.transform.SetParent(boat.transform);
        exit.transform.position = new Vector3(3f, SurfaceY + 1.6f, 0f);
        BoxCollider box = exit.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1.5f, 2.5f, 2.5f);
        exit.AddComponent<SceneExitTrigger>().sceneName = "StoryMode";
    }

    // ------------------------------------------------------------------ animals

    private static void SpawnAnimal(GameObject prefab, Transform parent, string name, Vector3 center, Vector3 extents)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = name;
        instance.transform.SetParent(parent);
        instance.transform.position = center;
        instance.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        SwimmingAnimal animal = instance.GetComponent<SwimmingAnimal>();
        animal.roamCenter = center;
        animal.roamExtents = extents;
        animal.surfaceY = SurfaceY;
    }

    private static GameObject MakeShark()
    {
        GameObject root = new GameObject("Shark");
        SharkAI ai = root.AddComponent<SharkAI>();
        ai.cruiseSpeed = 3.5f;
        ai.chaseSpeed = 7f;
        ai.sightRange = 30f;
        ai.hearingRange = 12f;
        ai.biteRange = 2f;
        ai.biteDamage = 30;
        ai.bodyRadius = 0.7f;
        ai.turnSpeed = 2.2f;

        Transform visual = NewChild(root.transform, "Visual");
        ai.wiggleRoot = visual;

        Material gray = Mat("Shark Gray", new Color(0.4f, 0.48f, 0.55f), 0.5f);
        Material belly = Mat("Shark Belly", new Color(0.9f, 0.93f, 0.95f), 0.4f);
        Material dark = Mat("Eye Black", new Color(0.02f, 0.02f, 0.02f), 0.9f);

        Part(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.9f, 1.7f, 0.9f), gray);
        Part(visual, PrimitiveType.Capsule, "Belly", new Vector3(0f, -0.18f, 0.1f), new Vector3(90f, 0f, 0f), new Vector3(0.7f, 1.4f, 0.7f), belly);
        Part(visual, PrimitiveType.Cube, "Dorsal Fin", new Vector3(0f, 0.55f, -0.1f), new Vector3(-20f, 0f, 0f), new Vector3(0.08f, 0.7f, 0.55f), gray);
        Part(visual, PrimitiveType.Cube, "Tail Upper", new Vector3(0f, 0.3f, -1.9f), new Vector3(-30f, 0f, 0f), new Vector3(0.08f, 0.9f, 0.45f), gray);
        Part(visual, PrimitiveType.Cube, "Tail Lower", new Vector3(0f, -0.25f, -1.8f), new Vector3(25f, 0f, 0f), new Vector3(0.08f, 0.6f, 0.35f), gray);
        Part(visual, PrimitiveType.Cube, "Left Fin", new Vector3(-0.6f, -0.2f, 0.4f), new Vector3(0f, 20f, 40f), new Vector3(0.7f, 0.06f, 0.4f), gray);
        Part(visual, PrimitiveType.Cube, "Right Fin", new Vector3(0.6f, -0.2f, 0.4f), new Vector3(0f, -20f, -40f), new Vector3(0.7f, 0.06f, 0.4f), gray);
        Part(visual, PrimitiveType.Sphere, "Left Eye", new Vector3(-0.32f, 0.12f, 1.2f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f), dark);
        Part(visual, PrimitiveType.Sphere, "Right Eye", new Vector3(0.32f, 0.12f, 1.2f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f), dark);

        return SavePrefab(root, "Shark");
    }

    private static GameObject MakeAngler()
    {
        GameObject root = new GameObject("Angler Fish");
        AnglerFishAI ai = root.AddComponent<AnglerFishAI>();
        ai.cruiseSpeed = 2f;
        ai.chaseSpeed = 4f;
        ai.sightRange = 16f;
        ai.sightHalfAngle = 100f;
        ai.hearingRange = 7f;
        ai.biteRange = 2.2f;
        ai.biteDamage = 35;
        ai.bodyRadius = 0.8f;
        ai.turnSpeed = 3f;
        ai.maxPitch = 30f;
        ai.wiggleAmount = 8f;

        Transform visual = NewChild(root.transform, "Visual");
        ai.wiggleRoot = visual;

        Material skin = Mat("Angler Skin", new Color(0.14f, 0.12f, 0.16f), 0.3f);
        Material mouth = Mat("Angler Mouth", new Color(0.35f, 0.05f, 0.08f), 0.2f);
        Material teeth = Mat("Angler Teeth", new Color(0.95f, 0.95f, 0.85f), 0.5f);
        Material eye = Mat("Angler Eye", new Color(0.95f, 0.9f, 0.3f), 0.8f);
        Material lure = EmissiveMat("Angler Lure", new Color(0.4f, 1f, 0.9f));

        Part(visual, PrimitiveType.Sphere, "Body", Vector3.zero, Vector3.zero, new Vector3(1.6f, 1.4f, 2f), skin);
        Part(visual, PrimitiveType.Sphere, "Mouth", new Vector3(0f, -0.2f, 0.75f), Vector3.zero, new Vector3(1.2f, 0.7f, 1.0f), mouth);
        for (int i = 0; i < 7; i++)
        {
            float a = (i / 6f - 0.5f) * 1.1f;
            Part(visual, PrimitiveType.Cube, "Tooth", new Vector3(Mathf.Sin(a) * 0.55f, -0.05f, 1.18f - Mathf.Abs(a) * 0.15f), new Vector3(0f, 0f, 0f), new Vector3(0.06f, 0.28f, 0.06f), teeth);
        }
        Part(visual, PrimitiveType.Cube, "Tail", new Vector3(0f, 0f, -1.3f), new Vector3(0f, 0f, 0f), new Vector3(0.08f, 0.9f, 0.7f), skin);
        Part(visual, PrimitiveType.Sphere, "Left Eye", new Vector3(-0.45f, 0.35f, 0.6f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), eye);
        Part(visual, PrimitiveType.Sphere, "Right Eye", new Vector3(0.45f, 0.35f, 0.6f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), eye);

        Part(visual, PrimitiveType.Cylinder, "Lure Stalk", new Vector3(0f, 0.95f, 0.65f), new Vector3(60f, 0f, 0f), new Vector3(0.05f, 0.5f, 0.05f), skin);
        GameObject bulb = Part(visual, PrimitiveType.Sphere, "Lure Bulb", new Vector3(0f, 1.4f, 1.15f), Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), lure);

        GameObject lightObject = new GameObject("Lure Light");
        lightObject.transform.SetParent(bulb.transform, false);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 14f;
        light.intensity = 2.5f;
        light.color = ai.lureColor;

        ai.lureLight = light;
        ai.lureRenderer = bulb.GetComponent<Renderer>();

        return SavePrefab(root, "AnglerFish");
    }

    // ------------------------------------------------------------------ loot

    private static GameObject MakeChest()
    {
        GameObject root = new GameObject("Treasure Chest");
        TreasureChest chest = root.AddComponent<TreasureChest>();

        Material wood = Mat("Chest Wood", new Color(0.45f, 0.27f, 0.12f), 0.3f);
        Material gold = EmissiveMat("Gold", new Color(1f, 0.78f, 0.2f), 0.6f);

        Part(root.transform, PrimitiveType.Cube, "Base", new Vector3(0f, 0.3f, 0f), Vector3.zero, new Vector3(1.1f, 0.6f, 0.7f), wood);
        Part(root.transform, PrimitiveType.Cube, "Band Left", new Vector3(-0.35f, 0.3f, 0f), Vector3.zero, new Vector3(0.1f, 0.62f, 0.72f), gold);
        Part(root.transform, PrimitiveType.Cube, "Band Right", new Vector3(0.35f, 0.3f, 0f), Vector3.zero, new Vector3(0.1f, 0.62f, 0.72f), gold);

        // Lid pivots on its back edge.
        Transform lid = NewChild(root.transform, "Lid Pivot");
        lid.localPosition = new Vector3(0f, 0.6f, -0.35f);
        Part(lid, PrimitiveType.Cube, "Lid", new Vector3(0f, 0.1f, 0.35f), Vector3.zero, new Vector3(1.1f, 0.25f, 0.7f), wood);
        Part(lid, PrimitiveType.Cube, "Lock", new Vector3(0f, 0.02f, 0.72f), Vector3.zero, new Vector3(0.12f, 0.2f, 0.06f), gold);
        chest.lid = lid;

        Transform loot = NewChild(root.transform, "Loot");
        Part(loot, PrimitiveType.Sphere, "Coin A", new Vector3(-0.2f, 0.62f, 0f), Vector3.zero, new Vector3(0.28f, 0.14f, 0.28f), gold);
        Part(loot, PrimitiveType.Sphere, "Coin B", new Vector3(0.15f, 0.64f, 0.1f), Vector3.zero, new Vector3(0.3f, 0.14f, 0.3f), gold);
        Part(loot, PrimitiveType.Sphere, "Coin C", new Vector3(0f, 0.68f, -0.12f), Vector3.zero, new Vector3(0.26f, 0.14f, 0.26f), gold);
        chest.loot = loot;

        GameObject lightObject = new GameObject("Glow");
        lightObject.transform.SetParent(root.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 5f;
        light.color = new Color(1f, 0.8f, 0.35f);
        chest.glow = light;

        return SavePrefab(root, "TreasureChest");
    }

    private static GameObject MakeBottle()
    {
        GameObject root = new GameObject("Trash Bottle");
        root.AddComponent<TrashItem>();
        Material green = Mat("Bottle Green", new Color(0.2f, 0.6f, 0.3f), 0.7f);
        Part(root.transform, PrimitiveType.Cylinder, "Bottle", Vector3.zero, new Vector3(0f, 0f, 80f), new Vector3(0.12f, 0.2f, 0.12f), green);
        Part(root.transform, PrimitiveType.Cylinder, "Neck", new Vector3(0.24f, 0f, 0f), new Vector3(0f, 0f, 80f), new Vector3(0.05f, 0.08f, 0.05f), green);
        return SavePrefab(root, "Trash_Bottle");
    }

    private static GameObject MakeCan()
    {
        GameObject root = new GameObject("Trash Can");
        root.AddComponent<TrashItem>();
        Material metal = Mat("Can Metal", new Color(0.7f, 0.7f, 0.72f), 0.8f);
        Part(root.transform, PrimitiveType.Cylinder, "Can", Vector3.zero, new Vector3(70f, 0f, 0f), new Vector3(0.14f, 0.13f, 0.14f), metal);
        return SavePrefab(root, "Trash_Can");
    }

    private static GameObject MakeTire()
    {
        GameObject root = new GameObject("Trash Tire");
        TrashItem item = root.AddComponent<TrashItem>();
        item.handRadius = 0.7f;
        Material rubber = Mat("Tire Rubber", new Color(0.06f, 0.06f, 0.07f), 0.2f);
        Part(root.transform, PrimitiveType.Cylinder, "Tire", Vector3.zero, new Vector3(75f, 0f, 0f), new Vector3(0.8f, 0.15f, 0.8f), rubber);
        return SavePrefab(root, "Trash_Tire");
    }

    private static GameObject MakeBag()
    {
        GameObject root = new GameObject("Trash Bag");
        root.AddComponent<TrashItem>();
        Material plastic = Mat("Bag Plastic", new Color(0.85f, 0.88f, 0.9f), 0.6f);
        Part(root.transform, PrimitiveType.Sphere, "Bag", Vector3.zero, Vector3.zero, new Vector3(0.5f, 0.25f, 0.4f), plastic);
        return SavePrefab(root, "Trash_Bag");
    }

    // ------------------------------------------------------------------ helpers

    private static Transform NewChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>A coloured primitive child with its collider removed.</summary>
    private static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static GameObject SavePrefab(GameObject root, string name)
    {
        string path = Root + "/Prefabs/" + name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        return s != null ? s : Shader.Find("Standard");
    }

    private static Material Mat(string name, Color color, float smoothness)
    {
        string path = Root + "/Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(LitShader());
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material EmissiveMat(string name, Color color, float glow = 2f)
    {
        Material m = Mat(name, color, 0.5f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * glow);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material TransparentMat(string name, Color color)
    {
        string path = Root + "/Materials/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // visible from both sides
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    public static void AddToBuildSettings(string path)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        foreach (EditorBuildSettingsScene s in scenes) if (s.path == path) return;

        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[scenes.Length + 1];
        System.Array.Copy(scenes, updated, scenes.Length);
        updated[scenes.Length] = new EditorBuildSettingsScene(path, true);
        EditorBuildSettings.scenes = updated;
    }
}
