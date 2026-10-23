#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene helpers. They do not modify existing geometry, prefabs, or scenes.
/// Save the current Scene after using the menu commands.
/// </summary>
public static class SuperhotTimeSetup
{
    [MenuItem("Tools/SUPERHOT/03 Set Up Time System")]
    private static void AddTimeController()
    {
        if (Object.FindFirstObjectByType<SuperhotTimeController>() != null)
        {
            Debug.Log("SUPERHOT Time System already exists in the Scene.");
            return;
        }

        GameObject system = new GameObject("Superhot_TimeSystem");
        Undo.RegisterCreatedObjectUndo(system, "Add SUPERHOT Time System");
        Undo.AddComponent<SuperhotTimeController>(system);
        Selection.activeGameObject = system;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Created Superhot_TimeSystem. Press Play and hold WASD to test.");
    }

    [MenuItem("Tools/SUPERHOT/04 Add Time Test Objects")]
    private static void AddTestObjects()
    {
        if (GameObject.Find("Time_Test_Objects") != null)
        {
            Debug.Log("Time_Test_Objects already exists; no duplicates were created.");
            return;
        }

        GameObject group = new GameObject("Time_Test_Objects");
        Undo.RegisterCreatedObjectUndo(group, "Add SUPERHOT Test Objects");
        Material red = GetOrCreateTestMaterial();

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "TEST_Rotating_Cube";
        Undo.RegisterCreatedObjectUndo(cube, "Create Rotating Cube");
        cube.transform.SetParent(group.transform);
        cube.transform.position = new Vector3(-3f, 2f, -5f);
        cube.transform.localScale = new Vector3(1.25f, 0.4f, 0.8f);
        cube.GetComponent<Renderer>().sharedMaterial = red;
        Undo.AddComponent<SuperhotTimeTestMotion>(cube);

        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "TEST_Falling_Sphere";
        Undo.RegisterCreatedObjectUndo(sphere, "Create Falling Sphere");
        sphere.transform.SetParent(group.transform);
        sphere.transform.position = new Vector3(3f, 6f, -5f);
        sphere.GetComponent<Renderer>().sharedMaterial = red;
        Rigidbody rb = Undo.AddComponent<Rigidbody>(sphere);
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        Selection.activeGameObject = group;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Added time test objects. The cube rotates and the sphere falls when time advances.");
    }

    private static Material GetOrCreateTestMaterial()
    {
        const string path = "Assets/Materials/Superhot_TimeTest_Red.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("HDRP/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            Debug.LogWarning("Could not find a compatible shader. Test objects will use their default material.");
            return null;
        }

        Material result = new Material(shader);
        Color red = new Color(0.9f, 0.07f, 0.08f, 1f);
        if (result.HasProperty("_BaseColor")) result.SetColor("_BaseColor", red);
        if (result.HasProperty("_Color")) result.SetColor("_Color", red);
        AssetDatabase.CreateAsset(result, path);
        return result;
    }
}
#endif
