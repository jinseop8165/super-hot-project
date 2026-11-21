#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class SuperhotStageBuilder
{
    private const string SceneFolder = "Assets/Scenes";
    private const string MaterialFolder = "Assets/Materials/SuperhotDetailedStage";

    private sealed class Palette
    {
        public Material White;
        public Material OffWhite;
        public Material LightGray;
        public Material Concrete;
        public Material Charcoal;
        public Material Black;
        public Material Red;
        public Material Glass;
        public Material Steel;
        public Material Lamp;
    }

    [MenuItem("SUPERHOT/Generate Detailed Stage")]
    private static void GenerateStage()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Exit Play Mode before generating the stage.", "OK");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureFolder(SceneFolder);
        EnsureFolder(MaterialFolder);

        Palette materials = CreatePalette();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Transform root = new GameObject("SUPERHOT_Detailed_Stage").transform;

        BuildElevator(root, materials);
        BuildLobby(root, materials);
        BuildOfficeWings(root, materials);
        BuildFirstCorridor(root, materials);
        BuildAtrium(root, materials);
        BuildCornerCorridor(root, materials);
        BuildFactory(root, materials);
        BuildFinalOffice(root, materials);
        BuildExteriorContext(root, materials);
        BuildSpawnPoints(root);
        BuildLighting(root, materials);
        BuildPreviewCamera(root);

        string scenePath = AssetDatabase.GenerateUniqueAssetPath(
            SceneFolder + "/Stage_Gyeongbin_Detailed.unity"
        );

        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root.gameObject;

        EditorUtility.DisplayDialog(
            "SUPERHOT",
            "Detailed stage created at:\n" + scenePath +
            "\n\nElevator doors are permanently open." +
            "\nEnemy and player locations are empty transforms." +
            "\nThe original scenes have not been overwritten.",
            "OK"
        );
    }

    [MenuItem("SUPERHOT/Rebuild Selected Zone")]
    private static void RebuildSelectedZone()
    {
        GameObject rootObject = GameObject.Find("SUPERHOT_Detailed_Stage");
        Transform selection = Selection.activeTransform;

        if (rootObject == null || selection == null)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Open the generated scene and select a zone.", "OK");
            return;
        }

        Transform root = rootObject.transform;
        while (selection != null && selection.parent != root)
        {
            selection = selection.parent;
        }

        if (selection == null)
        {
            EditorUtility.DisplayDialog("SUPERHOT", "Select a zone under SUPERHOT_Detailed_Stage.", "OK");
            return;
        }

        string zoneName = selection.name;
        if (!IsRebuildableZone(zoneName))
        {
            EditorUtility.DisplayDialog("SUPERHOT", "This zone cannot be rebuilt independently.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Rebuild only this zone?",
            "Existing objects inside '" + zoneName + "' will be replaced. Other zones will remain unchanged.",
            "Rebuild", "Cancel"))
        {
            return;
        }

        Palette p = CreatePalette();
        Undo.DestroyObjectImmediate(selection.gameObject);

        switch (zoneName)
        {
            case "01_Elevator_Open_At_Start":
                BuildElevator(root, p);
                break;
            case "02_Lobby_And_First_Encounter":
                BuildLobby(root, p);
                break;
            case "03_Glass_Office_Wings":
                BuildOfficeWings(root, p);
                break;
            case "04_Main_Corridor_A_Seven_Meters_Wide":
                BuildFirstCorridor(root, p);
                break;
            case "05_Visible_Interior_Atrium":
                BuildAtrium(root, p);
                break;
            case "06_Glazed_Corners_B_And_C":
                BuildCornerCorridor(root, p);
                break;
            case "07_Large_Industrial_Factory_44x50m":
                BuildFactory(root, p);
                break;
            case "08_Final_Open_Plan_Office_50x50m":
                BuildFinalOffice(root, p);
                break;
            case "09_Exterior_Visible_Through_Windows":
                BuildExteriorContext(root, p);
                break;
            case "10_Gameplay_Transforms_No_Runtime_Scripts":
                BuildSpawnPoints(root);
                break;
            case "11_Stage_Lighting":
                BuildLighting(root, p);
                break;
        }

        Transform rebuilt = root.Find(zoneName);
        if (rebuilt != null)
        {
            Undo.RegisterCreatedObjectUndo(rebuilt.gameObject, "Rebuild " + zoneName);
            Selection.activeGameObject = rebuilt.gameObject;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    private static bool IsRebuildableZone(string name)
    {
        switch (name)
        {
            case "01_Elevator_Open_At_Start":
            case "02_Lobby_And_First_Encounter":
            case "03_Glass_Office_Wings":
            case "04_Main_Corridor_A_Seven_Meters_Wide":
            case "05_Visible_Interior_Atrium":
            case "06_Glazed_Corners_B_And_C":
            case "07_Large_Industrial_Factory_44x50m":
            case "08_Final_Open_Plan_Office_50x50m":
            case "09_Exterior_Visible_Through_Windows":
            case "10_Gameplay_Transforms_No_Runtime_Scripts":
            case "11_Stage_Lighting":
                return true;
            default:
                return false;
        }
    }

    private static void BuildElevator(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "01_Elevator_Open_At_Start");

        Box(zone, "Cabin_Floor", new Vector3(0f, -0.14f, -8.25f),
            new Vector3(4.1f, 0.28f, 4.5f), p.Steel);
        Box(zone, "Cabin_Ceiling", new Vector3(0f, 3.35f, -8.25f),
            new Vector3(4.1f, 0.22f, 4.5f), p.LightGray);
        Box(zone, "Rear_Panel", new Vector3(0f, 1.65f, -10.5f),
            new Vector3(4.1f, 3.3f, 0.15f), p.OffWhite);
        Box(zone, "Left_Panel", new Vector3(-2.05f, 1.65f, -8.25f),
            new Vector3(0.15f, 3.3f, 4.5f), p.OffWhite);
        Box(zone, "Right_Panel", new Vector3(2.05f, 1.65f, -8.25f),
            new Vector3(0.15f, 3.3f, 4.5f), p.OffWhite);

        Box(zone, "Left_Front_Jamb", new Vector3(-1.68f, 1.65f, -6f),
            new Vector3(0.75f, 3.3f, 0.16f), p.Concrete);
        Box(zone, "Right_Front_Jamb", new Vector3(1.68f, 1.65f, -6f),
            new Vector3(0.75f, 3.3f, 0.16f), p.Concrete);
        Box(zone, "Door_Head", new Vector3(0f, 3.03f, -6f),
            new Vector3(2.6f, 0.54f, 0.2f), p.Charcoal);
        Box(zone, "Door_Threshold", new Vector3(0f, 0.012f, -6f),
            new Vector3(2.65f, 0.024f, 0.4f), p.Steel, false);

        Box(zone, "Open_Door_Left_Parked", new Vector3(-1.72f, 1.39f, -5.93f),
            new Vector3(0.58f, 2.78f, 0.09f), p.Steel, false);
        Box(zone, "Open_Door_Right_Parked", new Vector3(1.72f, 1.39f, -5.93f),
            new Vector3(0.58f, 2.78f, 0.09f), p.Steel, false);

        for (int i = 0; i < 3; i++)
        {
            float z = -9.6f + i * 1.35f;
            Box(zone, "Wall_Seam_Left_" + i, new Vector3(-1.97f, 1.65f, z),
                new Vector3(0.02f, 3.05f, 0.035f), p.Steel, false);
            Box(zone, "Wall_Seam_Right_" + i, new Vector3(1.97f, 1.65f, z),
                new Vector3(0.02f, 3.05f, 0.035f), p.Steel, false);
        }

        Box(zone, "Left_Handrail", new Vector3(-1.88f, 0.95f, -8.4f),
            new Vector3(0.12f, 0.08f, 3.1f), p.Charcoal, false);
        Box(zone, "Right_Handrail", new Vector3(1.88f, 0.95f, -8.4f),
            new Vector3(0.12f, 0.08f, 3.1f), p.Charcoal, false);
        Box(zone, "Rear_Handrail", new Vector3(0f, 0.95f, -10.3f),
            new Vector3(3.1f, 0.08f, 0.12f), p.Charcoal, false);
        Box(zone, "Button_Panel", new Vector3(1.92f, 1.35f, -7.2f),
            new Vector3(0.06f, 0.85f, 0.32f), p.Charcoal, false);

        for (int i = 0; i < 4; i++)
        {
            Box(zone, "Button_" + i, new Vector3(1.882f, 1.62f - i * 0.17f, -7.2f),
                new Vector3(0.025f, 0.07f, 0.07f), i == 0 ? p.Red : p.Lamp, false);
        }

        for (int i = -1; i <= 1; i++)
        {
            Box(zone, "Ceiling_Light_" + i, new Vector3(i * 0.92f, 3.219f, -8.3f),
                new Vector3(0.25f, 0.018f, 3.15f), p.Lamp, false);
        }
    }

    private static void BuildLobby(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "02_Lobby_And_First_Encounter");
        Floor(zone, "Lobby_Floor", 0f, 1f, 18f, 14f, p.White);
        Ceiling(zone, "Lobby_Ceiling", 0f, 1f, 18f, 14f, 4.5f, p.OffWhite);

        WallX(zone, "Entrance_Wall_Left", -9f, -1.35f, -6f, 4.5f, p.White);
        WallX(zone, "Entrance_Wall_Right", 1.35f, 9f, -6f, 4.5f, p.White);
        WallX(zone, "Hallway_Wall_Left", -9f, -3.5f, 8f, 4.5f, p.White);
        WallX(zone, "Hallway_Wall_Right", 3.5f, 9f, 8f, 4.5f, p.White);
        FacadeZ(zone, "Lobby_Exterior_West", -9f, -6f, 8f, 4.5f, 3.5f, p);
        FacadeZ(zone, "Lobby_Exterior_East", 9f, -6f, 8f, 4.5f, 3.5f, p);

        Box(zone, "Reception_Base", new Vector3(-5.8f, 0.58f, 3.5f),
            new Vector3(3.8f, 1.16f, 1.15f), p.Concrete);
        Box(zone, "Reception_Top", new Vector3(-5.8f, 1.19f, 3.5f),
            new Vector3(4.15f, 0.08f, 1.4f), p.Charcoal);
        Box(zone, "Reception_Front_Accent", new Vector3(-5.8f, 0.58f, 2.91f),
            new Vector3(3.3f, 0.06f, 0.02f), p.Red, false);
        Monitor(zone, new Vector3(-5.2f, 1.22f, 3.7f), 180f, p);

        Bench(zone, new Vector3(6f, 0f, -1.3f), p);
        Bench(zone, new Vector3(6f, 0f, 2.5f), p);
        Planter(zone, new Vector3(-7.8f, 0f, -4.2f), p);
        Planter(zone, new Vector3(7.5f, 0f, 5.6f), p);

        Box(zone, "Lobby_Sign_Back", new Vector3(0f, 3.55f, -5.82f),
            new Vector3(2.4f, 0.3f, 0.05f), p.Charcoal, false);
        Box(zone, "Lobby_Sign_Light", new Vector3(0f, 3.55f, -5.785f),
            new Vector3(1.2f, 0.06f, 0.02f), p.Lamp, false);

        AddCeilingLights(zone, 0f, -4f, 6f, 4.35f, 2, p);
        AddFloorJoints(zone, -8.6f, 8.6f, -5.7f, 7.7f, 3.4f, p);
    }

    private static void BuildOfficeWings(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "03_Glass_Office_Wings");
        OfficeWing(zone, "West_Wing", -18f, -3.5f, 12f, 31f, true, p);
        OfficeWing(zone, "East_Wing", 3.5f, 18f, 12f, 31f, false, p);
    }

    private static void OfficeWing(
        Transform parent, string name, float x0, float x1,
        float z0, float z1, bool westWing, Palette p)
    {
        Transform wing = Group(parent, name);
        float centerX = (x0 + x1) * 0.5f;
        float centerZ = (z0 + z1) * 0.5f;
        Floor(wing, "Office_Floor", centerX, centerZ, x1 - x0, z1 - z0, p.White);
        Ceiling(wing, "Office_Ceiling", centerX, centerZ, x1 - x0, z1 - z0, 4.5f, p.OffWhite);
        WallX(wing, "Office_South_Wall", x0, x1, z0, 4.5f, p.White);
        WallX(wing, "Office_North_Wall", x0, x1, z1, 4.5f, p.White);

        float corridorSide = westWing ? x1 : x0;
        float exteriorSide = westWing ? x0 : x1;
        FacadeZ(wing, "Exterior_Window_Facade", exteriorSide, z0, z1, 4.5f, 3.8f, p);

        GlazedWallWithDoorZ(wing, "Corridor_Office_Glass", corridorSide,
            z0, z1, 20.6f, 2.1f, 4.5f, p);

        float innerX = westWing ? x1 - 4f : x0 + 4f;
        Desk(wing, new Vector3(innerX, 0f, 15.7f), westWing ? 270f : 90f, p);
        Desk(wing, new Vector3(innerX, 0f, 26.6f), westWing ? 270f : 90f, p);
        Desk(wing, new Vector3(centerX, 0f, 16.5f), 180f, p);
        Desk(wing, new Vector3(centerX, 0f, 27f), 0f, p);
        Cabinet(wing, new Vector3(westWing ? x0 + 1.2f : x1 - 1.2f, 0f, 22.7f), p);
        Planter(wing, new Vector3(centerX, 0f, 29.4f), p);
        AddCeilingLights(wing, centerX, 15.5f, 28f, 4.35f, 3, p);
    }

    private static void BuildFirstCorridor(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "04_Main_Corridor_A_Seven_Meters_Wide");
        Floor(zone, "Corridor_A_Floor", 0f, 25.5f, 7f, 35f, p.White);
        Ceiling(zone, "Corridor_A_Ceiling", 0f, 25.5f, 7f, 35f, 4.5f, p.OffWhite);

        WallZ(zone, "West_Entry_Wall", -3.5f, 8f, 12f, 4.5f, p.White);
        WallZ(zone, "East_Entry_Wall", 3.5f, 8f, 12f, 4.5f, p.White);
        WallZ(zone, "West_Near_Corner", -3.5f, 31f, 35f, 4.5f, p.White);
        WallZ(zone, "East_Near_Corner", 3.5f, 31f, 35f, 4.5f, p.White);

        AddCeilingLights(zone, 0f, 10f, 35f, 4.35f, 7, p);
        AddFloorJoints(zone, -3.35f, 3.35f, 8.5f, 34.5f, 3.5f, p);

        for (int i = 0; i < 4; i++)
        {
            float z = 12.8f + i * 5.5f;
            Box(zone, "Direction_Wall_Panel_" + i,
                new Vector3(-3.25f, 2.2f, z), new Vector3(0.06f, 0.45f, 1.4f),
                p.LightGray, false);
        }

        Box(zone, "Turn_One_Column", new Vector3(-3.2f, 2.25f, 39f),
            new Vector3(0.65f, 4.5f, 0.65f), p.Concrete);
    }

    private static void BuildAtrium(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "05_Visible_Interior_Atrium");
        Floor(zone, "Atrium_Floor", 30.5f, 26f, 17f, 18f, p.White);
        Ceiling(zone, "Atrium_Roof", 30.5f, 26f, 17f, 18f, 8.2f, p.OffWhite);
        FacadeX(zone, "Atrium_Exterior_South", 22f, 39f, 17f, 8.2f, 4.25f, p);
        WallZ(zone, "Atrium_Wall_West", 22f, 17f, 35f, 8.2f, p.White);
        WallZ(zone, "Atrium_Wall_East", 39f, 17f, 35f, 8.2f, p.White);

        for (int i = 0; i < 3; i++)
        {
            float x = 25f + i * 5.5f;
            Box(zone, "Atrium_Vertical_Pier_" + i, new Vector3(x, 4.1f, 18f),
                new Vector3(0.6f, 8.2f, 0.6f), p.Concrete);
        }

        Box(zone, "Atrium_Sculpture_Base", new Vector3(30.5f, 0.4f, 26f),
            new Vector3(2.8f, 0.8f, 2.8f), p.Concrete);
        Cylinder(zone, "Atrium_Sculpture", new Vector3(30.5f, 2.25f, 26f),
            0.6f, 3.7f, Quaternion.Euler(0f, 0f, 14f), p.Charcoal);
        Bench(zone, new Vector3(25.5f, 0f, 28.2f), p);
        Bench(zone, new Vector3(35.5f, 0f, 25f), p);
        Planter(zone, new Vector3(24f, 0f, 19f), p);
        Planter(zone, new Vector3(37f, 0f, 31f), p);
    }

    private static void BuildCornerCorridor(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "06_Glazed_Corners_B_And_C");

        Floor(zone, "Corridor_B_Floor", 22.75f, 39f, 52.5f, 8f, p.White);
        Ceiling(zone, "Corridor_B_Ceiling", 22.75f, 39f, 52.5f, 8f, 4.5f, p.OffWhite);

        FacadeX(zone, "CORNER_01_Panoramic_Window", -3.5f, 13f, 43f, 4.5f, 4.0f, p);
        FacadeX(zone, "Corridor_B_North_Glass", 13f, 41f, 43f, 4.5f, 4f, p);
        FacadeX(zone, "Corridor_B_Atrium_Glass", 5f, 41f, 35f, 4.5f, 4f, p);
        WallX(zone, "Corner_01_South_Return", 3.5f, 5f, 35f, 4.5f, p.White);
        WallZ(zone, "Corridor_B_West_Cap", -3.5f, 35f, 43f, 4.5f, p.White);
        AddCeilingLightsX(zone, 6f, 40f, 39f, 4.35f, 8, p);

        Floor(zone, "Corridor_C_Floor", 45f, 54.5f, 8f, 39f, p.White);
        Ceiling(zone, "Corridor_C_Ceiling", 45f, 54.5f, 8f, 39f, 4.5f, p.OffWhite);
        FacadeZ(zone, "CORNER_02_And_East_Panoramic_Window", 49f,
            35f, 73.5f, 4.5f, 4f, p);
        WallZ(zone, "Corridor_C_WestWall_Bottom", 41f, 43f, 54f, 4.5f, p.White);
        FacadeZ(zone, "Corridor_C_West_Office_Glass", 41f,
            54f, 73.5f, 4.5f, 4.2f, p);
        AddCeilingLights(zone, 45f, 45f, 72f, 4.35f, 7, p);

        Box(zone, "Corner_01_Mullion", new Vector3(0f, 2.25f, 42.8f),
            new Vector3(0.25f, 4.5f, 0.25f), p.Steel);
        Box(zone, "Corner_02_Mullion", new Vector3(48.85f, 2.25f, 42.85f),
            new Vector3(0.25f, 4.5f, 0.25f), p.Steel);
        Box(zone, "Factory_Direction_Overhead", new Vector3(45f, 3.78f, 68f),
            new Vector3(4.8f, 0.36f, 0.12f), p.Charcoal, false);
        Box(zone, "Factory_Direction_Light", new Vector3(45f, 3.78f, 67.92f),
            new Vector3(1.5f, 0.09f, 0.02f), p.Lamp, false);
    }

    private static void BuildFactory(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "07_Large_Industrial_Factory_44x50m");
        Floor(zone, "Factory_Concrete_Floor", 45f, 99f, 44f, 50f, p.Concrete);
        Ceiling(zone, "Factory_Roof", 45f, 99f, 44f, 50f, 10.2f, p.LightGray);

        WallX(zone, "Factory_Entry_South_Left", 23f, 41f, 74f, 10.2f, p.White);
        WallX(zone, "Factory_Entry_South_Right", 49f, 67f, 74f, 10.2f, p.White);
        WallX(zone, "Factory_Entry_Header", 41f, 49f, 74f, 10.2f, p.White, 4.4f);
        WallX(zone, "Factory_Exit_North_Left", 23f, 40f, 124f, 10.2f, p.White);
        WallX(zone, "Factory_Exit_North_Right", 50f, 67f, 124f, 10.2f, p.White);
        WallX(zone, "Factory_Exit_Header", 40f, 50f, 124f, 10.2f, p.White, 5.0f);

        IndustrialFacadeZ(zone, "Industrial_West_Facade", 23f, 74f, 124f, p);
        IndustrialFacadeZ(zone, "Industrial_East_Facade", 67f, 74f, 124f, p);

        for (int zIndex = 0; zIndex < 5; zIndex++)
        {
            float z = 78f + zIndex * 10.5f;
            Box(zone, "Roof_Truss_Lower_" + zIndex,
                new Vector3(45f, 8.8f, z), new Vector3(43f, 0.28f, 0.32f), p.Steel);
            Box(zone, "Roof_Truss_Upper_" + zIndex,
                new Vector3(45f, 9.75f, z), new Vector3(43f, 0.2f, 0.27f), p.Steel);

            for (int xIndex = 0; xIndex < 5; xIndex++)
            {
                float x = 27f + xIndex * 9f;
                Box(zone, "Truss_Web_" + zIndex + "_" + xIndex,
                    new Vector3(x, 9.28f, z), new Vector3(0.2f, 1.1f, 0.25f),
                    p.Steel, false);
            }
        }

        for (int i = 0; i < 5; i++)
        {
            float z = 79f + i * 10f;
            Box(zone, "Left_Structural_Column_" + i,
                new Vector3(27f, 5.1f, z), new Vector3(0.95f, 10.2f, 0.95f), p.Concrete);
            Box(zone, "Right_Structural_Column_" + i,
                new Vector3(63f, 5.1f, z), new Vector3(0.95f, 10.2f, 0.95f), p.Concrete);
        }

        for (int i = 0; i < 5; i++)
        {
            float z = 79f + i * 10f;
            Rack(zone, new Vector3(32f, 0f, z), p);
            Rack(zone, new Vector3(58f, 0f, z), p);
        }

        Conveyor(zone, new Vector3(33.5f, 0f, 104f), 12f, p);
        Conveyor(zone, new Vector3(56.5f, 0f, 93f), 13f, p);
        Machinery(zone, new Vector3(32f, 0f, 115.5f), p);
        Machinery(zone, new Vector3(57f, 0f, 111.5f), p);

        for (int i = 0; i < 6; i++)
        {
            float z = 78f + i * 7.4f;
            Box(zone, "Factory_Safety_Floor_Stripe_" + i,
                new Vector3(39.5f, 0.012f, z), new Vector3(0.08f, 0.024f, 3.4f),
                p.Charcoal, false);
            Box(zone, "Factory_Safety_Floor_Stripe_Right_" + i,
                new Vector3(50.5f, 0.012f, z), new Vector3(0.08f, 0.024f, 3.4f),
                p.Charcoal, false);
        }

        for (int i = 0; i < 6; i++)
        {
            float z = 77f + i * 8f;
            Box(zone, "Factory_Ceiling_Light_" + i,
                new Vector3(45f, 9.83f, z), new Vector3(5.5f, 0.05f, 0.55f),
                p.Lamp, false);
        }

        Cylinder(zone, "High_Pipe_One", new Vector3(29f, 7.45f, 99f),
            0.25f, 43f, Quaternion.Euler(90f, 0f, 0f), p.Steel, false);
        Cylinder(zone, "High_Pipe_Two", new Vector3(61f, 7.5f, 99f),
            0.17f, 43f, Quaternion.Euler(90f, 0f, 0f), p.Charcoal, false);

        for (int i = 0; i < 3; i++)
        {
            Box(zone, "Pallet_" + i, new Vector3(35.3f, 0.11f, 82f + i * 13f),
                new Vector3(2.2f, 0.22f, 1.5f), p.Steel);
            Crate(zone, new Vector3(35.3f, 0.22f, 82f + i * 13f), 1.1f, p);
        }
    }

    private static void BuildFinalOffice(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "08_Final_Open_Plan_Office_50x50m");
        Floor(zone, "Final_Office_Floor", 45f, 149f, 50f, 50f, p.White);
        Ceiling(zone, "Final_Office_Ceiling", 45f, 149f, 50f, 50f, 5.8f, p.OffWhite);

        WallX(zone, "Office_Entry_Wall_Left", 20f, 40f, 124f, 5.8f, p.White);
        WallX(zone, "Office_Entry_Wall_Right", 50f, 70f, 124f, 5.8f, p.White);
        WallX(zone, "Office_Entry_Header", 40f, 50f, 124f, 5.8f, p.White, 4.5f);

        FacadeZ(zone, "Panoramic_West_Office_Facade", 20f, 124f, 174f, 5.8f, 5f, p);
        FacadeZ(zone, "Panoramic_East_Office_Facade", 70f, 124f, 174f, 5.8f, 5f, p);
        FacadeX(zone, "Floor_To_Ceiling_North_View", 20f, 70f, 174f, 5.8f, 5f, p);

        for (int i = 0; i < 6; i++)
        {
            float z = 129f + i * 8f;
            Box(zone, "Final_Column_West_" + i,
                new Vector3(23f, 2.9f, z), new Vector3(0.85f, 5.8f, 0.85f), p.Concrete);
            Box(zone, "Final_Column_East_" + i,
                new Vector3(67f, 2.9f, z), new Vector3(0.85f, 5.8f, 0.85f), p.Concrete);
        }

        for (int row = 0; row < 3; row++)
        {
            float z = 136f + row * 7.5f;
            Desk(zone, new Vector3(28f, 0f, z), 0f, p);
            Desk(zone, new Vector3(35f, 0f, z), 180f, p);
            Desk(zone, new Vector3(55f, 0f, z), 0f, p);
            Desk(zone, new Vector3(62f, 0f, z), 180f, p);
        }

        MeetingRoom(zone, new Vector3(28.5f, 0f, 164f), 14f, 13f, p);
        Lounge(zone, new Vector3(61f, 0f, 164f), p);

        for (int i = 0; i < 5; i++)
        {
            float z = 130f + i * 9f;
            Box(zone, "Ceiling_Cross_Beam_" + i,
                new Vector3(45f, 5.62f, z), new Vector3(49f, 0.18f, 0.2f),
                p.LightGray, false);
        }

        for (int i = 0; i < 4; i++)
        {
            float x = 30f + i * 10f;
            for (int j = 0; j < 5; j++)
            {
                float z = 130f + j * 9f;
                Box(zone, "Office_Light_" + i + "_" + j,
                    new Vector3(x, 5.62f, z), new Vector3(1.6f, 0.03f, 0.35f),
                    p.Lamp, false);
            }
        }

        AddFloorJoints(zone, 20.5f, 69.5f, 124.5f, 173.5f, 5.0f, p);
    }

    private static void BuildExteriorContext(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "09_Exterior_Visible_Through_Windows");
        Box(zone, "Outside_East_Plaza", new Vector3(81f, -0.35f, 40f),
            new Vector3(23f, 0.4f, 120f), p.LightGray);
        Box(zone, "Outside_West_Plaza", new Vector3(-31f, -0.35f, 40f),
            new Vector3(23f, 0.4f, 120f), p.LightGray);

        for (int i = 0; i < 5; i++)
        {
            float z = 10f + i * 32f;
            float height = 13f + (i % 3) * 7f;
            Box(zone, "Distant_Building_East_" + i,
                new Vector3(99f, height * 0.5f, z),
                new Vector3(13f, height, 15f), p.OffWhite);
            Box(zone, "Distant_Building_West_" + i,
                new Vector3(-57f, (height + 5f) * 0.5f, z),
                new Vector3(17f, height + 5f, 19f), p.LightGray);
        }

        for (int i = 0; i < 6; i++)
        {
            float x = 12f + i * 13.5f;
            Box(zone, "North_Skyline_" + i,
                new Vector3(x, 11f + (i % 3) * 2.5f, 204f),
                new Vector3(8f, 22f + (i % 3) * 5f, 10f), p.LightGray);
        }
    }

    private static void BuildSpawnPoints(Transform parent)
    {
        Transform points = Group(parent, "10_Gameplay_Transforms_No_Runtime_Scripts");
        CreatePoint(points, "PlayerSpawn_Elevator", new Vector3(0f, 0.1f, -8.6f), 0f);

        CreatePoint(points, "EnemySpawn_01_First_Encounter", new Vector3(0f, 0.1f, 2f), 180f);
        CreatePoint(points, "EnemySpawn_02_Corridor_A", new Vector3(-1f, 0.1f, 25f), 180f);
        CreatePoint(points, "EnemySpawn_03_First_Corner", new Vector3(10f, 0.1f, 39f), 270f);
        CreatePoint(points, "EnemySpawn_04_Glass_Hall", new Vector3(29f, 0.1f, 39f), 270f);
        CreatePoint(points, "EnemySpawn_05_Second_Corner", new Vector3(45f, 0.1f, 48f), 180f);
        CreatePoint(points, "EnemySpawn_06_Factory_Entry", new Vector3(44f, 0.1f, 81f), 180f);
        CreatePoint(points, "EnemySpawn_07_Factory_Left", new Vector3(35f, 0.1f, 95f), 180f);
        CreatePoint(points, "EnemySpawn_08_Factory_Right", new Vector3(52f, 0.1f, 109f), 180f);
        CreatePoint(points, "EnemySpawn_09_Factory_Exit", new Vector3(45f, 0.1f, 117f), 180f);
        CreatePoint(points, "EnemySpawn_10_Final_Office", new Vector3(43f, 0.1f, 137f), 180f);
        CreatePoint(points, "EnemySpawn_11_Final_Office_Left", new Vector3(33f, 0.1f, 151f), 180f);
        CreatePoint(points, "EnemySpawn_12_Final_Office_Right", new Vector3(59f, 0.1f, 149f), 180f);
        CreatePoint(points, "EnemySpawn_13_Final_Back", new Vector3(46f, 0.1f, 166f), 180f);

        CreatePoint(points, "Area_01_Lobby_Entry", new Vector3(0f, 0.1f, -5f), 0f);
        CreatePoint(points, "Area_02_First_Corner", new Vector3(0f, 0.1f, 37f), 90f);
        CreatePoint(points, "Area_03_Second_Corner", new Vector3(45f, 0.1f, 40f), 0f);
        CreatePoint(points, "Area_04_Factory_Entry", new Vector3(45f, 0.1f, 75f), 0f);
        CreatePoint(points, "Area_05_Final_Office", new Vector3(45f, 0.1f, 126f), 0f);
        CreatePoint(points, "StageClear_Reference", new Vector3(45f, 0.1f, 168f), 0f);
    }

    private static void BuildLighting(Transform parent, Palette p)
    {
        Transform zone = Group(parent, "11_Stage_Lighting");
        GameObject sunlight = new GameObject("Sun_Directional");
        sunlight.transform.SetParent(zone);
        sunlight.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
        Light sun = sunlight.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = Color.white;
        sun.shadows = LightShadows.Soft;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.78f, 0.79f, 0.81f);
        RenderSettings.fog = false;

        PointLight(zone, "Lobby_Light", new Vector3(0f, 3.95f, 1f), 15f, 2.0f);
        PointLight(zone, "Hallway_A_Light", new Vector3(0f, 3.95f, 25f), 22f, 2.0f);
        PointLight(zone, "Corner_01_Light", new Vector3(7f, 3.95f, 39f), 15f, 1.8f);
        PointLight(zone, "Hallway_B_Light", new Vector3(26f, 3.95f, 39f), 23f, 2.0f);
        PointLight(zone, "Corner_02_Light", new Vector3(45f, 3.95f, 49f), 16f, 1.8f);
        PointLight(zone, "Hallway_C_Light", new Vector3(45f, 3.95f, 65f), 20f, 2.0f);
        PointLight(zone, "Factory_Light_A", new Vector3(36f, 8.7f, 88f), 26f, 2.0f);
        PointLight(zone, "Factory_Light_B", new Vector3(55f, 8.7f, 107f), 26f, 2.0f);
        PointLight(zone, "Office_Light_A", new Vector3(31f, 5.2f, 140f), 27f, 2.0f);
        PointLight(zone, "Office_Light_B", new Vector3(59f, 5.2f, 140f), 27f, 2.0f);
        PointLight(zone, "Office_Light_C", new Vector3(45f, 5.2f, 166f), 27f, 2.0f);
    }

    private static void BuildPreviewCamera(Transform parent)
    {
        GameObject cameraObject = new GameObject("Preview_Camera_Disable_When_Adding_Player");
        cameraObject.transform.SetParent(parent);
        cameraObject.transform.position = new Vector3(0f, 1.7f, -8.6f);
        cameraObject.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 72f;
        camera.backgroundColor = new Color(0.95f, 0.96f, 0.97f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        cameraObject.AddComponent<AudioListener>();
    }

    private static void GlazedWallWithDoorZ(
        Transform parent, string name, float x, float zStart, float zEnd,
        float doorCenter, float doorWidth, float height, Palette p)
    {
        Transform group = Group(parent, name);
        float leftEnd = doorCenter - doorWidth * 0.5f;
        float rightStart = doorCenter + doorWidth * 0.5f;
        FacadeZ(group, "South_Glass_Section", x, zStart, leftEnd, height, 3.2f, p);
        FacadeZ(group, "North_Glass_Section", x, rightStart, zEnd, height, 3.2f, p);
        Box(group, "Door_Frame_Left", new Vector3(x, 1.35f, leftEnd),
            new Vector3(0.25f, 2.7f, 0.15f), p.Steel);
        Box(group, "Door_Frame_Right", new Vector3(x, 1.35f, rightStart),
            new Vector3(0.25f, 2.7f, 0.15f), p.Steel);
        Box(group, "Door_Header", new Vector3(x, 3.6f, doorCenter),
            new Vector3(0.25f, 1.8f, doorWidth), p.OffWhite);
    }

    private static void FacadeZ(
        Transform parent, string name, float x, float zStart, float zEnd,
        float height, float bayLength, Palette p)
    {
        if (zEnd <= zStart)
        {
            return;
        }

        Transform facade = Group(parent, name);
        int bays = Mathf.Max(1, Mathf.CeilToInt((zEnd - zStart) / bayLength));
        float step = (zEnd - zStart) / bays;
        float bottom = 0.75f;
        float top = height - 0.55f;

        WallZ(facade, "Opaque_Low_Spandrel", x, zStart, zEnd, bottom, p.White);
        Box(facade, "Opaque_Upper_Head", new Vector3(x, (top + height) * 0.5f,
            (zStart + zEnd) * 0.5f),
            new Vector3(0.24f, height - top, zEnd - zStart), p.OffWhite);

        for (int i = 0; i < bays; i++)
        {
            float z = zStart + (i + 0.5f) * step;
            Box(facade, "Window_Glass_" + i,
                new Vector3(x, (bottom + top) * 0.5f, z),
                new Vector3(0.07f, top - bottom, step - 0.14f), p.Glass);
            Box(facade, "Mid_Window_Rail_" + i,
                new Vector3(x, 1.05f, z),
                new Vector3(0.1f, 0.055f, step - 0.14f), p.Steel, false);
        }

        for (int i = 0; i <= bays; i++)
        {
            Box(facade, "Vertical_Mullion_" + i,
                new Vector3(x, (bottom + top) * 0.5f, zStart + i * step),
                new Vector3(0.15f, top - bottom, 0.15f), p.Steel);
        }
    }

    private static void FacadeX(
        Transform parent, string name, float xStart, float xEnd, float z,
        float height, float bayLength, Palette p)
    {
        if (xEnd <= xStart)
        {
            return;
        }

        Transform facade = Group(parent, name);
        int bays = Mathf.Max(1, Mathf.CeilToInt((xEnd - xStart) / bayLength));
        float step = (xEnd - xStart) / bays;
        float bottom = 0.75f;
        float top = height - 0.55f;

        WallX(facade, "Opaque_Low_Spandrel", xStart, xEnd, z, bottom, p.White);
        Box(facade, "Opaque_Upper_Head", new Vector3((xStart + xEnd) * 0.5f,
            (top + height) * 0.5f, z),
            new Vector3(xEnd - xStart, height - top, 0.24f), p.OffWhite);

        for (int i = 0; i < bays; i++)
        {
            float x = xStart + (i + 0.5f) * step;
            Box(facade, "Window_Glass_" + i,
                new Vector3(x, (bottom + top) * 0.5f, z),
                new Vector3(step - 0.14f, top - bottom, 0.07f), p.Glass);
            Box(facade, "Mid_Window_Rail_" + i,
                new Vector3(x, 1.05f, z),
                new Vector3(step - 0.14f, 0.055f, 0.1f), p.Steel, false);
        }

        for (int i = 0; i <= bays; i++)
        {
            Box(facade, "Vertical_Mullion_" + i,
                new Vector3(xStart + i * step, (bottom + top) * 0.5f, z),
                new Vector3(0.15f, top - bottom, 0.15f), p.Steel);
        }
    }

    private static void IndustrialFacadeZ(
        Transform parent, string name, float x, float zStart, float zEnd, Palette p)
    {
        Transform facade = Group(parent, name);
        WallZ(facade, "Lower_Concrete_Wall", x, zStart, zEnd, 2.6f, p.White);
        Box(facade, "Upper_Concrete_Wall", new Vector3(x, 8.4f, (zStart + zEnd) * 0.5f),
            new Vector3(0.32f, 3.6f, zEnd - zStart), p.White);

        int count = 10;
        float step = (zEnd - zStart) / count;
        for (int i = 0; i < count; i++)
        {
            float z = zStart + (i + 0.5f) * step;
            Box(facade, "Industrial_High_Window_" + i,
                new Vector3(x, 4.6f, z),
                new Vector3(0.08f, 4f, step - 0.22f), p.Glass);
            Box(facade, "Factory_Window_Mid_Rail_" + i,
                new Vector3(x, 4.6f, z),
                new Vector3(0.12f, 0.11f, step - 0.2f), p.Steel, false);
        }

        for (int i = 0; i <= count; i++)
        {
            Box(facade, "Industrial_Pier_" + i,
                new Vector3(x, 4.6f, zStart + i * step),
                new Vector3(0.45f, 4f, 0.45f), p.Concrete);
        }
    }

    private static void Rack(Transform parent, Vector3 center, Palette p)
    {
        Transform rack = Group(parent, "Warehouse_Shelving");
        float[] xOffsets = { -2.3f, 2.3f };
        float[] zOffsets = { -0.9f, 0.9f };

        foreach (float x in xOffsets)
        {
            foreach (float z in zOffsets)
            {
                Box(rack, "Vertical_Post", center + new Vector3(x, 2.35f, z),
                    new Vector3(0.16f, 4.7f, 0.16f), p.Steel);
            }
        }

        for (int i = 0; i < 3; i++)
        {
            float y = 0.48f + i * 1.75f;
            Box(rack, "Shelf_" + i, center + new Vector3(0f, y, 0f),
                new Vector3(4.6f, 0.16f, 2f), p.LightGray);

            if (i < 2)
            {
                Crate(rack, center + new Vector3(-1.05f, y + 0.09f, 0f), 1.1f, p);
                Crate(rack, center + new Vector3(1.05f, y + 0.09f, 0f), 1.1f, p);
            }
        }
    }

    private static void Conveyor(Transform parent, Vector3 center, float length, Palette p)
    {
        Transform conveyor = Group(parent, "Conveyor_Machine");
        Box(conveyor, "Belt_Base", center + new Vector3(0f, 1.05f, 0f),
            new Vector3(2.15f, 0.3f, length), p.Charcoal);
        Box(conveyor, "Belt_Top", center + new Vector3(0f, 1.22f, 0f),
            new Vector3(1.8f, 0.045f, length - 0.2f), p.Steel, false);

        for (int i = 0; i < 4; i++)
        {
            float z = -length * 0.4f + i * length * 0.26f;
            Box(conveyor, "Support_" + i,
                center + new Vector3(0f, 0.5f, z),
                new Vector3(1.5f, 1f, 0.22f), p.LightGray);
        }

        Box(conveyor, "Left_Safety_Rail", center + new Vector3(-1.14f, 1.45f, 0f),
            new Vector3(0.09f, 0.42f, length), p.Steel);
        Box(conveyor, "Right_Safety_Rail", center + new Vector3(1.14f, 1.45f, 0f),
            new Vector3(0.09f, 0.42f, length), p.Steel);
    }

    private static void Machinery(Transform parent, Vector3 center, Palette p)
    {
        Transform machine = Group(parent, "Industrial_Tank_Assembly");
        Cylinder(machine, "Tank", center + new Vector3(0f, 1.9f, 0f),
            1.2f, 3.8f, Quaternion.identity, p.OffWhite);
        Cylinder(machine, "Tank_Top", center + new Vector3(0f, 3.83f, 0f),
            1.22f, 0.12f, Quaternion.identity, p.Steel);
        Box(machine, "Control_Cabinet", center + new Vector3(2.2f, 0.9f, 0f),
            new Vector3(1.1f, 1.8f, 1f), p.LightGray);
        Box(machine, "Control_Display", center + new Vector3(2.2f, 1.25f, -0.52f),
            new Vector3(0.5f, 0.38f, 0.035f), p.Charcoal, false);
        Box(machine, "Control_Light", center + new Vector3(2.2f, 0.85f, -0.52f),
            new Vector3(0.12f, 0.12f, 0.035f), p.Red, false);
    }

    private static void Crate(Transform parent, Vector3 baseCenter, float size, Palette p)
    {
        Transform crate = Group(parent, "Equipment_Crate");
        Box(crate, "Crate_Body", baseCenter + new Vector3(0f, size * 0.5f, 0f),
            new Vector3(size, size, size), p.LightGray);
        Box(crate, "Crate_Center_Strip", baseCenter + new Vector3(0f, size * 0.5f, -size * 0.51f),
            new Vector3(0.12f, size * 0.95f, 0.02f), p.Steel, false);
        Box(crate, "Crate_Top_Trim", baseCenter + new Vector3(0f, size * 0.97f, 0f),
            new Vector3(size * 1.02f, 0.06f, size * 1.02f), p.Steel, false);
    }

    private static void MeetingRoom(Transform parent, Vector3 center, float width, float depth, Palette p)
    {
        Transform meeting = Group(parent, "Glass_Conference_Room");
        float x0 = center.x - width * 0.5f;
        float x1 = center.x + width * 0.5f;
        float z0 = center.z - depth * 0.5f;
        float z1 = center.z + depth * 0.5f;

        FacadeZ(meeting, "Outer_West_Glass", x0, z0, z1, 5.2f, 3.3f, p);
        FacadeX(meeting, "Rear_Glass", x0, x1, z1, 5.2f, 3.5f, p);
        WallX(meeting, "Front_Left_Glass_Door", x0, center.x - 1.4f, z0, 4f, p.LightGray);
        WallX(meeting, "Front_Right_Glass_Door", center.x + 1.4f, x1, z0, 4f, p.LightGray);
        Box(meeting, "Door_Overhead", new Vector3(center.x, 4.45f, z0),
            new Vector3(2.8f, 1.5f, 0.18f), p.OffWhite);

        Box(meeting, "Conference_Table", center + new Vector3(0f, 0.76f, 0f),
            new Vector3(5.4f, 0.13f, 1.7f), p.White);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = -1; i <= 1; i++)
            {
                Chair(meeting, center + new Vector3(i * 1.75f, 0f, side * 1.65f),
                    side == -1 ? 0f : 180f, p);
            }
        }

        Box(meeting, "Presentation_Display", center + new Vector3(0f, 2.3f, 5.9f),
            new Vector3(2.5f, 1.45f, 0.08f), p.Charcoal, false);
    }

    private static void Lounge(Transform parent, Vector3 center, Palette p)
    {
        Transform lounge = Group(parent, "Office_Lounge");
        Box(lounge, "Low_Table", center + new Vector3(0f, 0.4f, 0f),
            new Vector3(1.9f, 0.18f, 1.3f), p.Charcoal);
        Bench(lounge, center + new Vector3(0f, 0f, -2.4f), p);
        Bench(lounge, center + new Vector3(0f, 0f, 2.4f), p);
        Planter(lounge, center + new Vector3(-3f, 0f, -3f), p);
        Cabinet(lounge, center + new Vector3(3.1f, 0f, 1.5f), p);
    }

    private static void Desk(Transform parent, Vector3 center, float yRotation, Palette p)
    {
        Transform desk = Group(parent, "Office_Workstation");
        desk.position = center;
        desk.rotation = Quaternion.Euler(0f, yRotation, 0f);

        BoxLocal(desk, "Desk_Surface", new Vector3(0f, 0.76f, 0f),
            new Vector3(2.3f, 0.11f, 1.15f), p.White);

        foreach (float x in new[] { -1.0f, 1.0f })
        {
            foreach (float z in new[] { -0.43f, 0.43f })
            {
                BoxLocal(desk, "Desk_Leg", new Vector3(x, 0.37f, z),
                    new Vector3(0.09f, 0.74f, 0.09f), p.Steel);
            }
        }

        Monitor(desk, new Vector3(0f, 0.82f, 0.15f), 0f, p);
        BoxLocal(desk, "Keyboard", new Vector3(0f, 0.842f, -0.3f),
            new Vector3(0.62f, 0.024f, 0.2f), p.Charcoal, false);
        ChairLocal(desk, new Vector3(0f, 0f, -1.18f), p);
    }

    private static void Monitor(Transform parent, Vector3 position, float rotation, Palette p)
    {
        Transform monitor = Group(parent, "Computer_Monitor");
        monitor.localPosition = position;
        monitor.localRotation = Quaternion.Euler(0f, rotation, 0f);
        BoxLocal(monitor, "Screen", new Vector3(0f, 0.38f, 0f),
            new Vector3(0.88f, 0.52f, 0.065f), p.Charcoal, false);
        BoxLocal(monitor, "Display_Inner", new Vector3(0f, 0.38f, -0.04f),
            new Vector3(0.76f, 0.41f, 0.006f), p.Black, false);
        BoxLocal(monitor, "Stand", new Vector3(0f, 0.12f, 0f),
            new Vector3(0.07f, 0.24f, 0.07f), p.Steel, false);
        BoxLocal(monitor, "Stand_Foot", new Vector3(0f, 0.025f, -0.04f),
            new Vector3(0.35f, 0.05f, 0.3f), p.Steel, false);
    }

    private static void Chair(Transform parent, Vector3 center, float rotation, Palette p)
    {
        Transform chair = Group(parent, "Office_Chair");
        chair.position = center;
        chair.rotation = Quaternion.Euler(0f, rotation, 0f);
        ChairLocal(chair, Vector3.zero, p);
    }

    private static void ChairLocal(Transform parent, Vector3 center, Palette p)
    {
        BoxLocal(parent, "Chair_Seat", center + new Vector3(0f, 0.47f, 0f),
            new Vector3(0.7f, 0.14f, 0.7f), p.Charcoal);
        BoxLocal(parent, "Chair_Back", center + new Vector3(0f, 0.88f, 0.3f),
            new Vector3(0.7f, 0.78f, 0.12f), p.Charcoal);
        BoxLocal(parent, "Chair_Column", center + new Vector3(0f, 0.22f, 0f),
            new Vector3(0.11f, 0.45f, 0.11f), p.Steel);
        BoxLocal(parent, "Chair_Base", center + new Vector3(0f, 0.07f, 0f),
            new Vector3(0.69f, 0.08f, 0.69f), p.Steel);
    }

    private static void Bench(Transform parent, Vector3 center, Palette p)
    {
        Transform bench = Group(parent, "Waiting_Bench");
        Box(bench, "Seat", center + new Vector3(0f, 0.48f, 0f),
            new Vector3(2.5f, 0.15f, 0.72f), p.LightGray);
        Box(bench, "Back", center + new Vector3(0f, 0.94f, 0.31f),
            new Vector3(2.5f, 0.82f, 0.12f), p.LightGray);
        Box(bench, "Left_Leg", center + new Vector3(-1f, 0.23f, 0f),
            new Vector3(0.12f, 0.46f, 0.55f), p.Steel);
        Box(bench, "Right_Leg", center + new Vector3(1f, 0.23f, 0f),
            new Vector3(0.12f, 0.46f, 0.55f), p.Steel);
    }

    private static void Cabinet(Transform parent, Vector3 center, Palette p)
    {
        Transform cabinet = Group(parent, "Storage_Cabinet");
        Box(cabinet, "Cabinet_Body", center + new Vector3(0f, 1f, 0f),
            new Vector3(1.45f, 2f, 0.5f), p.OffWhite);
        Box(cabinet, "Cabinet_Doors", center + new Vector3(0f, 1f, -0.26f),
            new Vector3(1.35f, 1.88f, 0.025f), p.LightGray, false);
        Box(cabinet, "Cabinet_Center_Seam", center + new Vector3(0f, 1f, -0.281f),
            new Vector3(0.025f, 1.88f, 0.008f), p.Steel, false);
    }

    private static void Planter(Transform parent, Vector3 center, Palette p)
    {
        Transform planter = Group(parent, "Minimal_Planter");
        Cylinder(planter, "Pot", center + new Vector3(0f, 0.36f, 0f),
            0.32f, 0.72f, Quaternion.identity, p.Steel);
        Cylinder(planter, "Plant_Trunk", center + new Vector3(0f, 1.06f, 0f),
            0.04f, 0.85f, Quaternion.identity, p.Charcoal, false);
        Box(planter, "Graphic_Leaves_Left", center + new Vector3(-0.22f, 1.55f, 0f),
            new Vector3(0.5f, 0.45f, 0.5f), p.LightGray, false);
        Box(planter, "Graphic_Leaves_Right", center + new Vector3(0.22f, 1.6f, 0f),
            new Vector3(0.5f, 0.55f, 0.5f), p.OffWhite, false);
    }

    private static void AddCeilingLights(
        Transform parent, float x, float zStart, float zEnd, float height,
        int count, Palette p)
    {
        for (int i = 0; i < count; i++)
        {
            float z = zStart + (i + 0.5f) * (zEnd - zStart) / count;
            Box(parent, "Ceiling_Linear_Light_" + i,
                new Vector3(x, height, z), new Vector3(0.42f, 0.035f, 2.4f),
                p.Lamp, false);
        }
    }

    private static void AddCeilingLightsX(
        Transform parent, float xStart, float xEnd, float z,
        float height, int count, Palette p)
    {
        for (int i = 0; i < count; i++)
        {
            float x = xStart + (i + 0.5f) * (xEnd - xStart) / count;
            Box(parent, "Ceiling_Linear_Light_X_" + i,
                new Vector3(x, height, z), new Vector3(2.4f, 0.035f, 0.42f),
                p.Lamp, false);
        }
    }

    private static void AddFloorJoints(
        Transform parent, float xMin, float xMax, float zMin, float zMax,
        float spacing, Palette p)
    {
        for (float x = xMin + spacing; x < xMax; x += spacing)
        {
            Box(parent, "Floor_Tile_Joint_X", new Vector3(x, 0.008f, (zMin + zMax) * 0.5f),
                new Vector3(0.018f, 0.016f, zMax - zMin), p.LightGray, false);
        }

        for (float z = zMin + spacing; z < zMax; z += spacing)
        {
            Box(parent, "Floor_Tile_Joint_Z", new Vector3((xMin + xMax) * 0.5f, 0.008f, z),
                new Vector3(xMax - xMin, 0.016f, 0.018f), p.LightGray, false);
        }
    }

    private static void Floor(
        Transform parent, string name, float x, float z,
        float width, float depth, Material material)
    {
        Box(parent, name, new Vector3(x, -0.2f, z),
            new Vector3(width, 0.4f, depth), material);
    }

    private static void Ceiling(
        Transform parent, string name, float x, float z,
        float width, float depth, float height, Material material)
    {
        Box(parent, name, new Vector3(x, height + 0.12f, z),
            new Vector3(width, 0.24f, depth), material);
    }

    private static void WallX(
        Transform parent, string name, float xStart, float xEnd,
        float z, float height, Material material, float bottom = 0f)
    {
        if (xEnd <= xStart || height <= bottom)
        {
            return;
        }

        Box(parent, name, new Vector3((xStart + xEnd) * 0.5f,
            (height + bottom) * 0.5f, z),
            new Vector3(xEnd - xStart, height - bottom, 0.28f), material);
    }

    private static void WallZ(
        Transform parent, string name, float x, float zStart,
        float zEnd, float height, Material material)
    {
        if (zEnd <= zStart)
        {
            return;
        }

        Box(parent, name, new Vector3(x, height * 0.5f, (zStart + zEnd) * 0.5f),
            new Vector3(0.28f, height, zEnd - zStart), material);
    }

    private static void PointLight(
        Transform parent, string name, Vector3 position, float range, float intensity)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.transform.position = position;
        Light light = obj.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        light.color = Color.white;
        light.shadows = LightShadows.None;
    }

    private static void CreatePoint(
        Transform parent, string name, Vector3 position, float rotationY)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent);
        obj.transform.position = position;
        obj.transform.rotation = Quaternion.Euler(0f, rotationY, 0f);
    }

    private static Transform Group(Transform parent, string name)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static GameObject Box(
        Transform parent, string name, Vector3 position,
        Vector3 scale, Material material, bool collider = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.position = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        obj.isStatic = true;

        if (!collider)
        {
            Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        return obj;
    }

    private static GameObject BoxLocal(
        Transform parent, string name, Vector3 position,
        Vector3 scale, Material material, bool collider = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material;
        obj.isStatic = true;

        if (!collider)
        {
            Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        return obj;
    }

    private static GameObject Cylinder(
        Transform parent, string name, Vector3 position, float radius,
        float length, Quaternion rotation, Material material, bool collider = true)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        obj.name = name;
        obj.transform.SetParent(parent);
        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.transform.localScale = new Vector3(radius, length * 0.5f, radius);
        obj.GetComponent<Renderer>().sharedMaterial = material;
        obj.isStatic = true;

        if (!collider)
        {
            Object.DestroyImmediate(obj.GetComponent<Collider>());
        }

        return obj;
    }

    private static Palette CreatePalette()
    {
        Palette p = new Palette();
        p.White = MaterialAsset("Architectural_White", new Color(0.94f, 0.95f, 0.96f), 0.12f);
        p.OffWhite = MaterialAsset("Soft_White", new Color(0.84f, 0.87f, 0.89f), 0.16f);
        p.LightGray = MaterialAsset("Detail_LightGray", new Color(0.71f, 0.75f, 0.79f), 0.15f);
        p.Concrete = MaterialAsset("Concrete_Matte", new Color(0.80f, 0.82f, 0.84f), 0.08f);
        p.Charcoal = MaterialAsset("Charcoal", new Color(0.085f, 0.09f, 0.10f), 0.26f);
        p.Black = MaterialAsset("Monitor_Black", new Color(0.018f, 0.02f, 0.028f), 0.25f);
        p.Red = MaterialAsset("SUPERHOT_Red", new Color(0.9f, 0.065f, 0.075f), 0.3f);
        p.Glass = MaterialAsset("Glazing_Transparent", new Color(0.74f, 0.87f, 0.94f, 0.22f),
            0.88f, true);
        p.Steel = MaterialAsset("Satin_Steel", new Color(0.29f, 0.33f, 0.37f), 0.58f);
        p.Lamp = MaterialAsset("Ceiling_Light_Surface", new Color(1f, 0.98f, 0.91f), 0.14f);
        return p;
    }

    private static Material MaterialAsset(
        string name, Color color, float smoothness, bool transparent = false)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            throw new System.InvalidOperationException(
                "The URP/Lit shader is missing. Open this project with URP enabled."
            );
        }

        Material material = new Material(shader);
        material.name = name;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);

        if (transparent)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        if (name == "Ceiling_Light_Surface")
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(1.2f, 1.15f, 1.05f));
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        string[] segments = path.Split('/');
        string current = segments[0];

        for (int i = 1; i < segments.Length; i++)
        {
            string next = current + "/" + segments[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, segments[i]);
            }

            current = next;
        }
    }
}
#endif
