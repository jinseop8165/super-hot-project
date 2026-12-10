using UnityEngine;
using UnityEngine.InputSystem;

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
    // [Model] Grip sockets from the prefab, re-read every frame so they can be moved during Play.
    private Transform rightSocket;
    private Transform leftSocket;
    private float nextShotTime;
    private float activeUntil;
    private float flashUntil;
    // [Recoil] Spring recoil: kick on each shot, then bounce back to rest.
    [Header("Recoil")]
    [Tooltip("How far the pistol jumps back toward the camera (metres).")]
    [SerializeField, Min(0f)] private float recoilKickBack = 0.06f;
    [Tooltip("How far the pistol jumps up (metres).")]
    [SerializeField, Min(0f)] private float recoilKickUp = 0.015f;
    [Tooltip("How far the muzzle flips up (degrees).")]
    [SerializeField, Min(0f)] private float recoilKickPitch = 14f;
    [Tooltip("Random sideways twist per shot (degrees).")]
    [SerializeField, Min(0f)] private float recoilKickYaw = 1.5f;
    [Tooltip("Random roll per shot (degrees).")]
    [SerializeField, Min(0f)] private float recoilKickRoll = 4f;
    [Tooltip("Higher = snaps back faster.")]
    [SerializeField, Min(1f)] private float recoilStiffness = 220f;
    [Tooltip("Lower = more wobble before settling.")]
    [SerializeField, Min(0f)] private float recoilDamping = 20f;
    private Vector3 recoilPosition, recoilPositionVelocity;
    private Vector3 recoilRotation, recoilRotationVelocity; // x pitch, y yaw, z roll (degrees)
    private bool fireRequested;
    // [Throw] Magazine, throwing the empty pistol, and picking up dropped guns.
    [Header("Ammo / Throw")]
    [Tooltip("Rounds in a full magazine.")]
    [SerializeField, Min(1)] private int magazineSize = 6;
    [Tooltip("Speed of the thrown pistol (metres per second, world time).")]
    [SerializeField, Min(1f)] private float throwSpeed = 16f;
    [Tooltip("Length of the throwing motion in seconds.")]
    [SerializeField, Min(0.1f)] private float throwDuration = 0.45f;
    [Tooltip("How far from the camera a dropped gun can be picked up (look at it, then E or click).")]
    [SerializeField, Min(0.5f)] private float pickupRange = 3f;
    private const float PickupAimRadius = 0.35f;
    private const float ThrowWindupEnd = 0.6f;   // fraction of the throw spent winding up
    private const float ThrowRelease = 0.85f;    // fraction at which the pistol leaves the hand
    private int ammo;
    private bool hasWeapon = true;
    private float throwElapsed = -1f;
    private GUIStyle hudStyle;
    public bool HasWeapon => hasWeapon;
    public bool IsThrowing => throwElapsed >= 0f;
    public int Ammo => ammo;
    public event System.Action MagazineEmptied;

    private void Awake()
    {
        player = GetComponent<SuperhotPlayerIntro>();
        ammo = magazineSize;
        // Unity can retain the old serialized pose across script reloads.
        if ((restingPosition - new Vector3(0.14f, -0.24f, 0.25f)).sqrMagnitude < 0.00001f ||
            (restingPosition - new Vector3(0.22f, -0.19f, 0.36f)).sqrMagnitude < 0.00001f)
            restingPosition = new Vector3(0.12f, -0.025f, 0.35f);
    }

    public void RequestFire()
    {
        if (!isActiveAndEnabled || !player.IsCameraReady || !hasWeapon || IsThrowing) return;
        // [Throw] An empty pistol is thrown instead of fired.
        if (ammo > 0)
        {
            if (Time.unscaledTime >= nextShotTime) fireRequested = true;
        }
        else
        {
            throwElapsed = 0f;
            activeUntil = Time.unscaledTime + throwDuration;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < activeUntil)
            SuperhotTimeController.Instance?.ReportPlayerActivity(1f);
        // [Throw] Pick up the gun you are looking at with E (armed or not).
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) TryPickup();
    }

    /// <summary>
    /// Pick up the dropped gun under the crosshair (also while armed: swaps for a full magazine).
    /// Returns true if one was picked up.
    /// </summary>
    public bool TryPickup()
    {
        if (IsThrowing || !player.IsCameraReady || Cursor.lockState != CursorLockMode.Locked) return false;
        SuperhotWeaponPickup pickup = LookedAtPickup();
        if (pickup == null) return false;
        pickup.Collect();
        Equip();
        return true;
    }

    private SuperhotWeaponPickup LookedAtPickup() =>
        SuperhotWeaponPickup.FindLookedAt(player.PlayerCamera.transform, pickupRange, PickupAimRadius);

    private void Equip()
    {
        hasWeapon = true;
        ammo = magazineSize;
        throwElapsed = -1f;
        recoilPosition = recoilPositionVelocity = Vector3.zero;
        recoilRotation = recoilRotationVelocity = Vector3.zero;
        nextShotTime = Time.unscaledTime + 0.2f;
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
        UpdateRecoil(Time.unscaledDeltaTime);
        bool willFire = hasWeapon && ammo > 0 && !IsThrowing && fireRequested && !player.IsMeleeAttacking &&
            Cursor.lockState == CursorLockMode.Locked && Time.unscaledTime >= nextShotTime;
        if (willFire) KickRecoil();
        Vector3 pose = restingPosition + recoilPosition + new Vector3(0f, -holster * 0.45f, 0f);
        Quaternion poseRotation = Quaternion.Euler(-recoilRotation.x + holster * 45f, recoilRotation.y, recoilRotation.z);
        // [Throw] Wind up, swing forward, and let go part-way through the swing.
        if (IsThrowing)
        {
            throwElapsed += Time.unscaledDeltaTime;
            ApplyThrowPose(Mathf.Clamp01(throwElapsed / throwDuration), ref pose, ref poseRotation);
        }
        weapon.localPosition = pose;
        weapon.localRotation = poseRotation;
        if (IsThrowing && throwElapsed / throwDuration >= ThrowRelease) ReleaseThrow();
        weapon.gameObject.SetActive(hasWeapon && holster < 0.995f);
        SyncSockets();
        // [Punch] With the animated punch, let go of the pistol so the animation drives the arms.
        bool animatedPunch = player.IsMeleeAttacking && player.UsesAnimatedPunch;
        bool holding = hasWeapon && !animatedPunch;
        handGrip?.Apply(weapon, rightGripPosition, leftGripPosition, holding, Time.unscaledDeltaTime,
            player.PlayerCamera.transform, holster < 0.01f && !IsThrowing);
        if (player.IsMeleeAttacking && !player.UsesAnimatedPunch)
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
        ammo = Mathf.Max(0, ammo - 1);
        if (ammo == 0) MagazineEmptied?.Invoke();
        flashUntil = Time.unscaledTime + 0.045f;
        SuperhotTimeController.Instance?.ReportPlayerActivity(1f);
    }

    // [Throw] Throwing motion, relative to the resting pose.
    private static readonly Vector3 ThrowWindupOffset = new Vector3(0.08f, 0.1f, -0.2f);
    private static readonly Vector3 ThrowWindupAngles = new Vector3(-55f, 15f, -40f);
    private static readonly Vector3 ThrowStrikeOffset = new Vector3(-0.05f, 0.05f, 0.25f);
    private static readonly Vector3 ThrowStrikeAngles = new Vector3(10f, -10f, 0f);

    private void ApplyThrowPose(float t, ref Vector3 pose, ref Quaternion rotation)
    {
        Vector3 windup = restingPosition + ThrowWindupOffset;
        Quaternion windupRotation = Quaternion.Euler(ThrowWindupAngles);
        if (t < ThrowWindupEnd)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / ThrowWindupEnd);
            pose = Vector3.Lerp(pose, windup, k);
            rotation = Quaternion.Slerp(rotation, windupRotation, k);
        }
        else
        {
            float k = Mathf.Clamp01((t - ThrowWindupEnd) / (ThrowRelease - ThrowWindupEnd));
            k *= k; // accelerate into the release
            pose = Vector3.Lerp(windup, restingPosition + ThrowStrikeOffset, k);
            rotation = Quaternion.Slerp(windupRotation, Quaternion.Euler(ThrowStrikeAngles), k);
        }
    }

    private void ReleaseThrow()
    {
        throwElapsed = -1f;
        hasWeapon = false;
        Camera camera = player.PlayerCamera;
        Ray aim = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 target = aim.origin + aim.direction * 40f;
        if (FindHit(aim.origin, aim.direction, 40f, out RaycastHit aimHit)) target = aimHit.point;
        Vector3 direction = (target - weapon.position).normalized + camera.transform.up * 0.05f;
        GameObject thrown = Instantiate(weapon.gameObject, weapon.position, weapon.rotation);
        thrown.name = "Thrown Pistol";
        thrown.SetActive(true);
        thrown.AddComponent<SuperhotThrownWeapon>().Initialize(transform, GetComponent<SuperhotHealth>(),
            GetComponent<CharacterController>(), direction.normalized * throwSpeed,
            camera.transform.right * -20f);
        SuperhotTimeController.Instance?.ReportPlayerActivity(1f);
    }

    // [Recoil] Snap the pistol to its kicked pose; the spring brings it back.
    private void KickRecoil()
    {
        recoilPosition += new Vector3(0f, recoilKickUp, -recoilKickBack);
        recoilRotation += new Vector3(recoilKickPitch,
            Random.Range(-1f, 1f) * recoilKickYaw,
            Random.Range(-1f, 1f) * recoilKickRoll);
    }

    private void UpdateRecoil(float deltaTime)
    {
        // Two sub-steps keep the spring stable on slow frames.
        float step = Mathf.Min(deltaTime, 0.05f) * 0.5f;
        for (int i = 0; i < 2; i++)
        {
            Spring(ref recoilPosition, ref recoilPositionVelocity, step);
            Spring(ref recoilRotation, ref recoilRotationVelocity, step);
        }
    }

    private void Spring(ref Vector3 value, ref Vector3 velocity, float deltaTime)
    {
        velocity += (-recoilStiffness * value - recoilDamping * velocity) * deltaTime;
        value += velocity * deltaTime;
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
        rightSocket = FindChild(weapon, "RightGrip");
        leftSocket = FindChild(weapon, "LeftGrip");
        muzzle = FindChild(weapon, "Muzzle");
        SyncSockets();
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

    // [Model] Read the socket positions in the pistol's own space (unaffected by recoil).
    private void SyncSockets()
    {
        if (weapon == null) return;
        if (rightSocket != null) rightGripPosition = weapon.InverseTransformPoint(rightSocket.position);
        if (leftSocket != null) leftGripPosition = weapon.InverseTransformPoint(leftSocket.position);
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
        // [Throw] Ammo counter and pick-up prompt.
        if (hudStyle == null)
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
        GUI.color = Color.white;
        string ammoText = hasWeapon ? $"AMMO  {new string('|', ammo)}{new string('.', Mathf.Max(0, magazineSize - ammo))}  {ammo}/{magazineSize}"
            : "UNARMED";
        GUI.Label(new Rect(Screen.width - 420f, Screen.height - 60f, 400f, 40f), ammoText, hudStyle);
        string prompt = null;
        if (!IsThrowing && LookedAtPickup() != null) prompt = hasWeapon ? "[E] PICK UP" : "[E / CLICK] PICK UP";
        else if (hasWeapon && ammo == 0 && !IsThrowing) prompt = "CLICK TO THROW";
        if (prompt != null)
        {
            hudStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(Screen.width * 0.5f - 200f, Screen.height * 0.5f + 30f, 400f, 30f), prompt, hudStyle);
            hudStyle.alignment = TextAnchor.LowerRight;
        }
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
