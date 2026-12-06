using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(SuperhotPlayerIntro))]
public sealed class SuperhotCombatEncounter : MonoBehaviour
{
    [SerializeField] private GameObject enemyModel;
    [SerializeField] private RuntimeAnimatorController enemyAnimator;
    [SerializeField, Range(1, 8)] private int enemyCount = 3;
    [Header("Stage Progression")]
    [Tooltip("Build Settings scene path to load after a victory. Empty means the final stage.")]
    [SerializeField] private string nextStageScene;
    [SerializeField, Min(0.5f)] private float stageTransitionDelay = 3f;
    private bool nextStagePending;
    private bool loadingScene;
    private float nextStageAt;
    private SuperhotPlayerIntro player;
    private SuperhotHealth playerHealth;
    private NavMeshData navData;
    private NavMeshDataInstance navInstance;
    private Material red;
    private Material black;
    private int remaining;
    private bool ended;
    private bool failed;
    private string result;
    private float damageFlashUntil;
    private GUIStyle hud;

    private void Start()
    {
        player = GetComponent<SuperhotPlayerIntro>();
        playerHealth = gameObject.AddComponent<SuperhotHealth>();
        playerHealth.Initialize(true, 3);
        playerHealth.Damaged += () => damageFlashUntil = Time.unscaledTime + 0.25f;
        playerHealth.Died += () => Finish(false);
        if (enemyModel == null || enemyAnimator == null || !BuildNavigation())
        {
            failed = true;
            Debug.LogError("Combat setup failed: check model, animator, and walkable map colliders.", this);
            return;
        }
        red = MaterialFor(new Color(0.85f, 0.025f, 0.035f));
        black = MaterialFor(new Color(0.04f, 0.045f, 0.05f));
        var spots = new List<Vector3>();
        for (int i = 0; i < 120 && spots.Count < enemyCount; i++)
        {
            float angle = (i % 24) * 15f - 60f;
            float distance = 8f + (i / 24) * 2f;
            Vector3 candidate = transform.position + Quaternion.Euler(0f, angle, 0f) * transform.forward * distance;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
            if (Vector3.Distance(hit.position, transform.position) < 6f || Mathf.Abs(hit.position.y - transform.position.y) > 1.2f) continue;
            bool nearOther = spots.Exists(p => Vector3.Distance(p, hit.position) < 3f);
            if (nearOther) continue;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(hit.position, transform.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) continue;
            spots.Add(hit.position);
        }
        foreach (Vector3 spot in spots) SpawnEnemy(spot);
        if (remaining == 0)
        {
            failed = true;
            Debug.LogError("No reachable enemy spawn positions were found on this map.", this);
        }
    }

    private bool BuildNavigation()
    {
        var markups = new List<NavMeshBuildMarkup> {
            new NavMeshBuildMarkup { root = transform, ignoreFromBuild = true }
        };
        Bounds bounds = new Bounds(transform.position, Vector3.one * 2f);
        foreach (Collider collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!collider.enabled || collider.isTrigger || collider.transform.IsChildOf(transform)) continue;
            if (collider.attachedRigidbody != null)
            {
                markups.Add(new NavMeshBuildMarkup { root = collider.attachedRigidbody.transform, ignoreFromBuild = true });
                continue;
            }
            bounds.Encapsulate(collider.bounds);
        }
        bounds.Expand(2f);
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, Physics.DefaultRaycastLayers,
            NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
        if (sources.Count == 0 || NavMesh.GetSettingsCount() == 0) return false;
        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = 0.35f;
        settings.agentHeight = 1.8f;
        settings.agentClimb = 0.35f;
        navData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        if (navData == null) return false;
        navInstance = NavMesh.AddNavMeshData(navData);
        return navInstance.valid;
    }

    private void SpawnEnemy(Vector3 position)
    {
        var root = new GameObject("Enemy_Normal_" + (remaining + 1));
        // Keep runtime enemies with the gameplay scene during additive intro loading.
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.transform.position = position;
        GameObject model = Instantiate(enemyModel, root.transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        foreach (Collider collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = red;
            renderer.sharedMaterials = materials;
        }
        Animator animator = model.GetComponentInChildren<Animator>();
        if (animator != null) animator.runtimeAnimatorController = enemyAnimator;
        var colliderRoot = root.AddComponent<CapsuleCollider>();
        colliderRoot.center = Vector3.up * 0.9f;
        colliderRoot.height = 1.8f;
        colliderRoot.radius = 0.35f;
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID;
        agent.radius = 0.35f;
        agent.height = 1.8f;
        agent.Warp(position);
        SuperhotHealth health = root.AddComponent<SuperhotHealth>();
        health.Initialize(false, 2);
        root.AddComponent<SuperhotEnemyShatter>().Initialize(health);
        health.Died += EnemyDied;
        Transform gun = new GameObject("Enemy Pistol").transform;
        gun.SetParent(root.transform, false);
        GunPart(gun, "Slide", new Vector3(0f, 0.03f, 0.1f), new Vector3(0.075f, 0.085f, 0.28f));
        Transform grip = GunPart(gun, "Grip", new Vector3(0f, -0.065f, 0.01f), new Vector3(0.065f, 0.16f, 0.08f));
        grip.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        GunPart(gun, "Trigger Guard", new Vector3(0f, -0.06f, 0.09f), new Vector3(0.05f, 0.018f, 0.09f));
        Transform muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(gun, false);
        muzzle.localPosition = new Vector3(0f, 0.03f, 0.25f);
        root.AddComponent<SuperhotEnemyAI>().Initialize(player, gun);
        remaining++;
    }

    private Transform GunPart(Transform parent, string partName, Vector3 position, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.GetComponent<Renderer>().sharedMaterial = black;
        return part.transform;
    }

    private void EnemyDied()
    {
        remaining--;
        if (remaining == 0 && !playerHealth.IsDead) Finish(true);
    }

    private void Finish(bool won)
    {
        if (ended) return;
        ended = true;
        result = won ? "STAGE CLEAR" : "YOU DIED";
        player.EndCombat();
        SuperhotTimeController.Instance?.SetGameplayPaused(true);
        if (won && !string.IsNullOrWhiteSpace(nextStageScene))
        {
            nextStagePending = Application.CanStreamedLevelBeLoaded(nextStageScene);
            if (nextStagePending) nextStageAt = Time.unscaledTime + stageTransitionDelay;
            else Debug.LogError("Next stage is missing from Build Settings: " + nextStageScene, this);
        }
    }

    private void Update()
    {
        if (!ended || loadingScene) return;
        // The world is frozen on victory: progression must use real time.
        if (nextStagePending && Time.unscaledTime >= nextStageAt)
        {
            LoadStage(nextStageScene);
            return;
        }
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            LoadStage(gameObject.scene.path);
    }

    private void LoadStage(string scenePath)
    {
        if (loadingScene || !Application.CanStreamedLevelBeLoaded(scenePath)) return;
        loadingScene = true;
        nextStagePending = false;
        // Release the old clock before the next scene creates its own singleton.
        // OnDisable also restores the original fixed timestep.
        SuperhotTimeController clock = SuperhotTimeController.Instance;
        if (clock != null) clock.enabled = false;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
    }

    private void OnGUI()
    {
        if (playerHealth == null) return;
        if (hud == null) hud = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        GUI.Label(new Rect(16f, Screen.height - 45f, 500f, 40f),
            failed ? "Enemy setup failed - check Console" : "HP " + playerHealth.HitPoints + "/3    ENEMIES " + remaining, hud);
        if (Time.unscaledTime < damageFlashUntil)
        {
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0f, 0f, 0.16f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
        if (ended)
        {
            var centered = new GUIStyle(hud) { alignment = TextAnchor.MiddleCenter, fontSize = 38 };
            GUI.Label(new Rect(0f, Screen.height * 0.4f, Screen.width, 120f), result + (loadingScene ? "\nLOADING..." : nextStagePending
                    ? "\nNEXT STAGE IN " + Mathf.CeilToInt(Mathf.Max(0f, nextStageAt - Time.unscaledTime)) + "   |   R : RESTART"
                    : "\nR : RESTART"), centered);
        }
    }

    private static Material MaterialFor(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        return material;
    }

    private void OnDestroy()
    {
        if (navInstance.valid) navInstance.Remove();
        if (navData != null) Destroy(navData);
        if (red != null) Destroy(red);
        if (black != null) Destroy(black);
    }
}
