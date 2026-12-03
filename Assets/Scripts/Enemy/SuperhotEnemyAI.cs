using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(SuperhotHealth))]
public sealed class SuperhotEnemyAI : MonoBehaviour
{
    private SuperhotPlayerIntro player;
    private SuperhotHealth health;
    private NavMeshAgent agent;
    private Animator animator;
    private float nextShot;
    private float sightTime;
    private float nextPath;
    private float nextStrafe;
    private bool walking;
    private Transform weapon;
    private Transform muzzle;
    private SuperhotWeaponGrip handGrip;
    private bool fireRequested;
    private float recoil;
    private static readonly Vector3 RightGrip = new Vector3(0f, -0.105f, -0.065f);
    private static readonly Vector3 LeftGrip = new Vector3(-0.045f, -0.1f, -0.025f);
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");

    public void Initialize(SuperhotPlayerIntro target, Transform handgun)
    {
        player = target;
        weapon = handgun;
        muzzle = weapon.Find("Muzzle");
        health = GetComponent<SuperhotHealth>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        agent.speed = 1.8f;
        agent.acceleration = 7f;
        agent.angularSpeed = 300f;
        agent.stoppingDistance = 7f;
        agent.updateRotation = false;
        nextShot = Time.time + Random.Range(0.7f, 1.1f);
        nextStrafe = Time.time + 1.2f;
        health.Died += Die;
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play(Idle, 0, 0f);
            animator.Update(0f);
            handGrip = new SuperhotWeaponGrip(animator);
            UpdateWeaponPose(0.125f);

        }
    }

    private void Update()
    {
        fireRequested = false;
        if (player == null || health == null || health.IsDead || !agent.isOnNavMesh) return;
        if (!player.IsCameraReady)
        {
            agent.isStopped = true;
            return;
        }
        agent.isStopped = false;
        Vector3 aimPoint = player.PlayerCamera.transform.position;
        Vector3 origin = transform.position + Vector3.up * 1.4f;
        Vector3 toPlayer = aimPoint - origin;
        bool visible = toPlayer.magnitude <= 26f && HasLineOfSight(origin, aimPoint);
        sightTime = visible ? sightTime + Time.deltaTime : 0f;

        if (Time.time >= nextPath)
        {
            nextPath = Time.time + 0.2f;
            if (!visible || toPlayer.magnitude > 9f)
            {
                agent.stoppingDistance = visible ? 7f : 0.6f;
                agent.SetDestination(player.transform.position);
            }
            else if (Time.time >= nextStrafe)
            {
                nextStrafe = Time.time + Random.Range(1.2f, 2f);
                Vector3 side = Vector3.Cross(Vector3.up, toPlayer.normalized) * (Random.value > 0.5f ? 2f : -2f);
                if (NavMesh.SamplePosition(transform.position + side, out NavMeshHit spot, 1.5f, NavMesh.AllAreas))
                {
                    agent.stoppingDistance = 0.1f;
                    agent.SetDestination(spot.position);
                }
            }
        }
        Vector3 facing = visible ? toPlayer : agent.desiredVelocity;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(facing), 300f * Time.deltaTime);

        bool moving = agent.velocity.sqrMagnitude > 0.04f;
        if (animator != null)
        {
            animator.SetFloat("WalkPlaybackSpeed", Mathf.Clamp(agent.velocity.magnitude / 1.3f, 0.2f, 1.5f));
            if (moving != walking)
            {
                walking = moving;
                animator.CrossFadeInFixedTime(moving ? Walk : Idle, 0.15f);
            }
        }
        if (visible && sightTime >= 0.55f && Time.time >= nextShot &&
            Vector3.Angle(transform.forward, facing) < 15f)
        {
            fireRequested = true;
        }
    }

    private void LateUpdate()
    {
        if (player == null || health == null || health.IsDead || weapon == null) return;
        UpdateWeaponPose(Time.deltaTime);
        if (!fireRequested || !player.IsCameraReady) return;
        fireRequested = false;
        Vector3 aimPoint = player.PlayerCamera.transform.position;
        // Check the barrel as well as the eyes so a gun cannot shoot through cover.
        Vector3 shoulder = transform.position + Vector3.up * 1.4f;
        if (!HasLineOfSight(shoulder, muzzle.position) || !HasLineOfSight(muzzle.position, aimPoint)) return;
        Fire(muzzle.position, aimPoint);
        recoil = 1f;
        nextShot = Time.time + Random.Range(0.95f, 1.35f);
    }

    private void UpdateWeaponPose(float deltaTime)
    {
        recoil = Mathf.MoveTowards(recoil, 0f, deltaTime * 7f);
        weapon.localPosition = new Vector3(0.14f, 1.35f, 0.35f - recoil * 0.045f);
        Vector3 toTarget = player.PlayerCamera.transform.position - weapon.position;
        float pitch = -Mathf.Atan2(toTarget.y, new Vector2(toTarget.x, toTarget.z).magnitude) * Mathf.Rad2Deg;
        weapon.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f) - recoil * 8f, 0f, 0f);
        handGrip?.Apply(weapon, RightGrip, LeftGrip, true, deltaTime);
    }

    private bool HasLineOfSight(Vector3 origin, Vector3 destination)
    {
        Vector3 delta = destination - origin;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.transform == transform ||
                hit.transform.IsChildOf(player.transform) || hit.transform == player.transform) continue;
            return false;
        }
        return true;
    }

    private void Fire(Vector3 origin, Vector3 aimPoint)
    {
        Vector3 direction = (aimPoint - origin).normalized;
        direction = Quaternion.Euler(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0f) * direction;
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "Enemy Bullet";
        bullet.transform.position = origin;
        bullet.transform.localScale = Vector3.one * 0.065f;
        Collider collider = bullet.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        Material material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        material.color = Color.red;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.red);
        bullet.GetComponent<Renderer>().sharedMaterial = material;
        bullet.AddComponent<SuperhotProjectile>().Initialize(transform, direction, 11f, material);
    }

    private void Die()
    {
        if (agent.isOnNavMesh) agent.isStopped = true;
        foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        if (animator != null) animator.enabled = false;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        Destroy(gameObject, 1.5f);
        enabled = false;
    }
}
