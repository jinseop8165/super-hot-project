#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// SUPERHOT-inspired, dependency-free prototype level for Unity 6.
/// Put this file under Assets/Editor; access it from Tools > SUPERHOT.
/// It does not edit other scenes or existing prefabs.
/// </summary>
public static class SuperhotStageBuilder
{
    private const string SceneFolder = "Assets/Scenes";
    private const string MaterialFolder = "Assets/Materials/SuperhotPrototype";
    private const string EnemyGroupName = "Enemies_FromDevelop";

    [MenuItem("Tools/SUPERHOT/01 Create Prototype Stage")]
    private static void CreateStage()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Stop Play Mode before creating the scene.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder(SceneFolder);
        EnsureFolder(MaterialFolder);

        Material white = MaterialAsset("Stage_White", new Color(0.92f, 0.93f, 0.94f));
        Material pale = MaterialAsset("Stage_PaleGray", new Color(0.74f, 0.77f, 0.79f));
        Material black = MaterialAsset("Stage_Charcoal", new Color(0.055f, 0.065f, 0.075f));
        Material red = MaterialAsset("Stage_RedAccent", new Color(0.82f, 0.04f, 0.045f));

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject stage = new GameObject("Stage_Gyeongbin_Geometry");
        Transform root = stage.transform;

        // Unity units: floor at world Y = 0; room footprint 24m x 36m.
        Block("Floor", root, new Vector3(0f, -0.25f, 0f), new Vector3(24f, 0.5f, 36f), white);
        Block("Wall_Left", root, new Vector3(-12f, 2.5f, 0f), new Vector3(0.6f, 5f, 36f), white);
        Block("Wall_Right", root, new Vector3(12f, 2.5f, 0f), new Vector3(0.6f, 5f, 36f), white);
        Block("Wall_Back", root, new Vector3(0f, 2.5f, 18f), new Vector3(24f, 5f, 0.6f), white);
        // Entrance gap is 5m wide; no front wall across the spawn point.
        Block("Front_Wall_Left", root, new Vector3(-7.25f, 2.5f, -18f), new Vector3(9.5f, 5f, 0.6f), white);
        Block("Front_Wall_Right", root, new Vector3(7.25f, 2.5f, -18f), new Vector3(9.5f, 5f, 0.6f), white);
        Block("Entry_Lintel", root, new Vector3(0f, 4.1f, -18f), new Vector3(5f, 1.8f, 0.6f), white);

        // Architectural rhythm: pillars, alcoves and a gallery-like central hall.
        foreach (float x in new[] { -8f, 8f })
        {
            foreach (float z in new[] { -8f, 1f, 10f })
            {
                Block("Pillar", root, new Vector3(x, 2.5f, z), new Vector3(1.1f, 5f, 1.1f), pale);
                Block("Pillar_Foot", root, new Vector3(x, 0.13f, z), new Vector3(1.7f, 0.26f, 1.7f), white);
            }
        }

        // Main fighting space: low solid cover with colliders.
        Block("Cover_Left_Near", root, new Vector3(-4.5f, 0.7f, -6f), new Vector3(3.8f, 1.4f, 1.2f), white);
        Block("Cover_Right_Near", root, new Vector3(4.5f, 0.7f, -3f), new Vector3(3.8f, 1.4f, 1.2f), white);
        Block("Cover_Left_Mid", root, new Vector3(-4.5f, 0.7f, 5f), new Vector3(4.2f, 1.4f, 1.2f), white);
        Block("Cover_Right_Far", root, new Vector3(5.5f, 0.7f, 11.5f), new Vector3(3f, 1.4f, 1.2f), white);
        Block("Center_Display_Platform", root, new Vector3(0f, 0.2f, 13.5f), new Vector3(6f, 0.4f, 4.5f), pale);
        Block("Center_Display_Base", root, new Vector3(0f, 1.0f, 13.5f), new Vector3(1.1f, 1.2f, 1.1f), black);
        Block("Center_Display_Accent", root, new Vector3(0f, 1.7f, 13.5f), new Vector3(0.8f, 0.25f, 0.8f), red);

        // A few dark graphic details for the white/black/red SUPERHOT language.
        Block("Left_Black_Panel", root, new Vector3(-11.65f, 2.2f, 4f), new Vector3(0.08f, 2.9f, 5f), black);
        Block("Right_Black_Panel", root, new Vector3(11.65f, 2.2f, -9f), new Vector3(0.08f, 2.9f, 5f), black);
        Block("Ceiling_Beam", root, new Vector3(0f, 4.85f, 0f), new Vector3(24f, 0.3f, 0.6f), pale);
        Block("Back_Beam", root, new Vector3(0f, 4.85f, 9f), new Vector3(24f, 0.3f, 0.6f), pale);

        GameObject spawn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spawn.name = "PlayerSpawn_VisualMarker_RemoveForGameplay";
        spawn.transform.SetParent(root);
        spawn.transform.position = new Vector3(0f, 0.03f, -14f);
        spawn.transform.localScale = new Vector3(0.65f, 0.03f, 0.65f);
        spawn.GetComponent<Renderer>().sharedMaterial = black;
        Object.DestroyImmediate(spawn.GetComponent<Collider>());

        GameObject lights = new GameObject("Stage_Lighting");
        GameObject keyLight = new GameObject("Directional_Light");
        keyLight.transform.SetParent(lights.transform);
        keyLight.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        Light light = keyLight.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.color = Color.white;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.68f, 0.69f, 0.7f);
        RenderSettings.fog = false;

        GameObject cameraGo = new GameObject("Stage_Preview_Camera_DisableWhenPlayerCameraAdded");
        Camera camera = cameraGo.AddComponent<Camera>();
        cameraGo.AddComponent<AudioListener>();
        cameraGo.transform.position = new Vector3(0f, 15f, -28f);
        cameraGo.transform.LookAt(new Vector3(0f, 1f, 1f));
        camera.fieldOfView = 55f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.96f, 0.97f, 0.98f);

        GameObject enemies = new GameObject(EnemyGroupName);
        enemies.transform.position = Vector3.zero;

        string scenePath = AssetDatabase.GenerateUniqueAssetPath(SceneFolder + "/Stage_Gyeongbin.unity");
        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = stage;
        EditorUtility.DisplayDialog("SUPERHOT", "Prototype stage created at:\n" + scenePath + "\n\nSelect a humanoid prefab, then run Tools > SUPERHOT > 02 Place Selected Humanoid.", "OK");
    }

    [MenuItem("Tools/SUPERHOT/02 Place Selected Humanoid")]
    private static void PlaceSelectedHumanoid()
    {
        GameObject source = Selection.activeObject as GameObject;
        if (source == null || !PrefabUtility.IsPartOfPrefabAsset(source))
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Select a humanoid Prefab ASSET in the Project panel first.", "OK");
            return;
        }

        if (!SceneManager.GetActiveScene().path.Contains("Stage_Gyeongbin"))
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Open the generated Stage_Gyeongbin scene first.", "OK");
            return;
        }

        GameObject enemies = GameObject.Find(EnemyGroupName);
        if (enemies == null)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "This scene does not contain the stage enemy group.", "OK");
            return;
        }
        if (enemies.transform.childCount > 0)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Humanoids were already placed in this stage. Remove or move them manually before placing more.", "OK");
            return;
        }

        Vector3[] spots = {
            new Vector3(-6f, 0f, 8f),
            new Vector3(0f, 0f, 6f),
            new Vector3(6f, 0f, 6f),
            new Vector3(2f, 0f, -1f)
        };
        foreach (Vector3 spot in spots)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source, SceneManager.GetActiveScene());
            Undo.RegisterCreatedObjectUndo(instance, "Place SUPERHOT humanoid");
            instance.transform.SetParent(enemies.transform);
            instance.transform.position = spot;
            instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = enemies;
        EditorUtility.DisplayDialog("SUPERHOT", "Placed 4 linked prefab instances. Check model scale, pivot height and orientation; then press Ctrl+S.", "OK");
    }

    [MenuItem("Tools/SUPERHOT/02 Place Selected Humanoid", true)]
    private static bool CanPlaceSelectedHumanoid()
    {
        GameObject source = Selection.activeObject as GameObject;
        return source != null && PrefabUtility.IsPartOfPrefabAsset(source) && !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void EnsureFolder(string path)
    {
        string[] segments = path.Split('/');
        string parent = segments[0];
        for (int i = 1; i < segments.Length; i++)
        {
            string next = parent + "/" + segments[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, segments[i]);
            parent = next;
        }
    }

    private static Material MaterialAsset(string assetName, Color color)
    {
        string path = MaterialFolder + "/" + assetName + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("HDRP/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) throw new System.Exception("No compatible shader found to generate the prototype materials.");

        Material material = new Material(shader);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject Block(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.position = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }
}
#endif
