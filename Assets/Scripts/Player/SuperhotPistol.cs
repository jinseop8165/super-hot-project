using UnityEngine;

/// <summary>Prototype semi-automatic pistol with a camera-mounted model and physical travel time.</summary>
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
[RequireComponent(typeof(SuperhotPlayerIntro))]
public sealed class SuperhotPistol : MonoBehaviour
{
    [SerializeField, Min(1f)] private float bulletSpeed = 14f;
    [SerializeField, Min(0.05f)] private float shotInterval = 0.25f;
    [SerializeField, Min(0.01f)] private float shotActivityDuration = 0.12f;
    private SuperhotPlayerIntro player;
    private Transform weapon;
    private Transform muzzle;
    private GameObject flash;
    private Material gunMaterial;
    private Material flashMaterial;
    [SerializeField] private Vector3 restingPosition = new Vector3(0.12f, -0.025f, 0.35f);
    [SerializeField] private Vector3 rightGripPosition = new Vector3(0f, -0.105f, -0.065f);
    [SerializeField] private Vector3 leftGripPosition = new Vector3(-0.045f, -0.1f, -0.025f);
    // [Model] Optional pistol prefab. It needs child objects named RightGrip,
    // LeftGrip and Muzzle; their positions replace the grip values above.
    [Header("Model (optional)")]
    [Tooltip("Pistol prefab with children named RightGrip, LeftGrip and Muzzle. Leave empty to use the built-in box pistol.")]
    [SerializeField] private GameObject weaponPrefab;
    [Tooltip("Paint the model flat SUPERHOT black instead of using its own materials.")]
    [SerializeField] private bool flatGunColor = true;
    private SuperhotWeaponGrip handGrip;
    private float nextShotTime;
    private float activeUntil;
    private float flashUntil;
    private float recoil;
    private bool fireRequested;

    private void Awake()
    {
        player = GetComponent<SuperhotPlayerIntro>();
        // Unity can retain the old serialized pose across script reloads.
        if ((restingPosition - new Vector3(0.14f, -0.24f, 0.25f)).sqrMagnitude < 0.00001f ||
            (restingPosition - new Vector3(0.22f, -0.19f, 0.36f)).sqrMagnitude < 0.00001f)
            restingPosition = new Vector3(0.12f, -0.025f, 0.35f);
    }

    public void RequestFire()
    {
        if (isActiveAndEnabled && player.IsCameraReady && Time.unscaledTime >= nextShotTime)
            fireRequested = true;
    }

    private void Update()
    {
        if (Time.unscaledTime < activeUntil)
            SuperhotTimeController.Instance?.ReportPlayerActivity(1f);
    }

    private void LateUpdate()
    {
        // Player LateUpdate places the camera first, so shots use this frame's aim.
        if (!player.IsCameraReady)
        {
            fireRequested = false;
            if (weapon != null) weapon.gameObject.SetActive(false);
            return;
        }
        if (weapon == null) CreateWeapon();
        float progress = player.MeleeProgress;
        float holster = player.IsMeleeAttacking
            ? Mathf.SmoothStep(0f, 1f, progress / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (progress - 0.78f) / 0.22f)) : 0f;
        weapon.gameObject.SetActive(holster < 0.995f);
        recoil = Mathf.MoveTowards(recoil, 0f, Time.unscaledDeltaTime * 6f);
        bool willFire = fireRequested && !player.IsMeleeAttacking &&
            Cursor.lockState == CursorLockMode.Locked && Time.unscaledTime >= nextShotTime;
        if (willFire) recoil = 1f;
        weapon.localPosition = restingPosition + new Vector3(0f, recoil * 0.025f - holster * 0.45f, -recoil * 0.055f);
        weapon.localRotation = Quaternion.Euler(-recoil * 12f + holster * 45f, 0f, 0f);
        handGrip?.Apply(weapon, rightGripPosition, leftGripPosition, true, Time.unscaledDeltaTime, player.PlayerCamera.transform, holster < 0.01f);
        if (player.IsMeleeAttacking)
            handGrip?.ApplyPunch(player.PlayerCamera.transform, progress, holster);
        if (willFire) Fire();
        fireRequested = false;
        flash.SetActive(Time.unscaledTime < flashUntil);
    }

    private void Fire()
    {
        Camera camera = player.PlayerCamera;
        Ray aim = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = aim.origin + aim.direction * 150f;
        if (FindHit(aim.origin, aim.direction, 150f, out RaycastHit aimHit)) target = aimHit.point;
        Vector3 origin = muzzle.position;
        Vector3 toMuzzle = origin - camera.transform.position;
        // Check the entire camera-to-muzzle segment to prevent firing through a nearby wall.
        if (FindHit(camera.transform.position, toMuzzle.normalized, toMuzzle.magnitude, out RaycastHit obstruction))
        {
            origin = obstruction.point - toMuzzle.normalized * 0.035f;
            target = obstruction.point;
        }
        Vector3 direction = target - origin;
        if (direction.sqrMagnitude < 0.000001f) direction = aim.direction;
        GameObject bullet = Primitive("Pistol Bullet", PrimitiveType.Sphere, null,
            origin, Vector3.one * 0.05f, CreateMaterial(new Color(1f, 0.19f, 0.04f)));
        bullet.AddComponent<SuperhotProjectile>().Initialize(transform, direction, bulletSpeed,
            bullet.GetComponent<Renderer>().sharedMaterial);
        nextShotTime = Time.unscaledTime + shotInterval;
        activeUntil = Time.unscaledTime + shotActivityDuration;
        flashUntil = Time.unscaledTime + 0.045f;
        recoil = 1f;
        SuperhotTimeController.Instance?.ReportPlayerActivity(1f);
    }

    private bool FindHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit closest)
    {
        closest = default;
        bool found = false;
        foreach (RaycastHit candidate in Physics.RaycastAll(origin, direction, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (candidate.transform == transform || candidate.transform.IsChildOf(transform)) continue;
            if (found && candidate.distance >= closest.distance) continue;
            closest = candidate;
            found = true;
        }
        return found;
    }

    private void CreateWeapon()
    {
        handGrip = player.FirstPersonArms;
        gunMaterial = CreateMaterial(new Color(0.06f, 0.065f, 0.075f));
        flashMaterial = CreateMaterial(new Color(1f, 0.72f, 0.2f));
        if (weaponPrefab != null) CreateWeaponFromPrefab();
        else CreateBoxWeapon();
        flash = Primitive("Muzzle Flash", PrimitiveType.Sphere, muzzle, Vector3.zero,
            new Vector3(0.07f, 0.07f, 0.13f), flashMaterial);
        flash.SetActive(false);
    }

    // [Model] Spawn the pistol prefab and read the hand and muzzle sockets from it.
    private void CreateWeaponFromPrefab()
    {
        GameObject instance = Instantiate(weaponPrefab, player.PlayerCamera.transform, false);
        instance.name = "Pistol";
        weapon = instance.transform;
        weapon.localPosition = restingPosition;
        weapon.localRotation = Quaternion.identity;
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
            Destroy(collider);
        }
        Transform rightSocket = FindChild(weapon, "RightGrip");
        Transform leftSocket = FindChild(weapon, "LeftGrip");
        muzzle = FindChild(weapon, "Muzzle");
        if (rightSocket != null) rightGripPosition = weapon.InverseTransformPoint(rightSocket.position);
        if (leftSocket != null) leftGripPosition = weapon.InverseTransformPoint(leftSocket.position);
        if (rightSocket == null || leftSocket == null)
            Debug.LogWarning("Pistol prefab is missing RightGrip or LeftGrip; using the Inspector grip values.", this);
        if (muzzle == null)
        {
            Debug.LogWarning("Pistol prefab is missing Muzzle; using a default muzzle position.", this);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(weapon, false);
            muzzle.localPosition = new Vector3(0f, 0.03f, 0.25f);
        }
        if (!flatGunColor) return;
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            var materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = gunMaterial;
            renderer.sharedMaterials = materials;
        }
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }

    // Original box pistol, used when no prefab is assigned.
    private void CreateBoxWeapon()
    {
        weapon = new GameObject("Pistol").transform;
        weapon.SetParent(player.PlayerCamera.transform, false);
        weapon.localPosition = restingPosition;
        Primitive("Slide", PrimitiveType.Cube, weapon, new Vector3(0f, 0.03f, 0.1f),
            new Vector3(0.075f, 0.085f, 0.28f), gunMaterial);
        GameObject grip = Primitive("Grip", PrimitiveType.Cube, weapon, new Vector3(0f, -0.065f, 0.01f),
            new Vector3(0.065f, 0.16f, 0.08f), gunMaterial);
        grip.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        Primitive("Front Sight", PrimitiveType.Cube, weapon, new Vector3(0f, 0.08f, 0.2f),
            new Vector3(0.012f, 0.02f, 0.022f), gunMaterial);
        Primitive("Trigger Guard", PrimitiveType.Cube, weapon, new Vector3(0f, -0.06f, 0.09f),
            new Vector3(0.05f, 0.018f, 0.09f), gunMaterial);
        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(weapon, false);
        muzzle.localPosition = new Vector3(0f, 0.03f, 0.25f);
    }

    private static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ??
            Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        return material;
    }

    private static GameObject Primitive(string name, PrimitiveType type, Transform parent,
        Vector3 position, Vector3 scale, Material material)
    {
        GameObject result = GameObject.CreatePrimitive(type);
        result.name = name;
        result.transform.SetParent(parent, false);
        result.transform.localPosition = position;
        result.transform.localScale = scale;
        Collider collider = result.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        result.GetComponent<Renderer>().sharedMaterial = material;
        return result;
    }

    private void OnGUI()
    {
        if (!player.IsCameraReady || Cursor.lockState != CursorLockMode.Locked) return;
        Color previous = GUI.color;
        GUI.color = Color.red;
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 2f, Screen.height * 0.5f - 2f, 4f, 4f), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void OnDisable()
    {
        fireRequested = false;
        if (weapon != null) weapon.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (weapon != null) Destroy(weapon.gameObject);
        if (gunMaterial != null) Destroy(gunMaterial);
        if (flashMaterial != null) Destroy(flashMaterial);
    }
}
