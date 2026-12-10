using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(SuperhotHealth))]
public sealed class SuperhotEnemyAI : MonoBehaviour
{
    // [Bullet] Enemy bullet speed (metres per second, world time). Originally 11.
    private const float BulletSpeed = 16f;
    private SuperhotPlayerIntro player;
    private SuperhotHealth health;
    private NavMeshAgent agent;
    private Animator animator;
    private float nextShot;
    private float sightTime;
    private float nextPath;
    private float nextStrafe;
    private int locomotionState;
    private SuperhotDirectionalPose directionalPose;
    private CharacterController targetBody;
    private float nextThreatCheck, nextDodge, dodgeUntil, jumpElapsed = -1f, sprintBlend;
    private float normalBaseOffset;
    private const float JumpDuration = 0.75f;
    private static readonly int BackwardWalk = Animator.StringToHash("Base Layer.BackwardWalk");
    private static readonly int Jump = Animator.StringToHash("Base Layer.Jump");
    private Transform weapon;
    private Transform muzzle;
    private SuperhotWeaponGrip handGrip;
    private bool fireRequested;
    private bool awaitingPlayer;
    private float recoil;
    private static readonly Vector3 RightGrip = new Vector3(0f, -0.105f, -0.065f);
    private static readonly Vector3 LeftGrip = new Vector3(-0.045f, -0.1f, -0.025f);
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");

    public void Initialize(SuperhotPlayerIntro target, Transform handgun, bool waitForPlayer = false)
    {
        player = target;
        targetBody = player.GetComponent<CharacterController>();
        weapon = handgun;
        muzzle = weapon.Find("Muzzle");
        health = GetComponent<SuperhotHealth>();
        awaitingPlayer = waitForPlayer;
        if (awaitingPlayer) health.Damaged += Alert;
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        agent.speed = 1.8f;
        agent.acceleration = 7f;
        agent.angularSpeed = 300f;
        agent.stoppingDistance = 7f;
        agent.updateRotation = false;
        normalBaseOffset = agent.baseOffset;
        nextDodge = Time.time + 1f;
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
            directionalPose = new SuperhotDirectionalPose(animator, transform);
            locomotionState = Idle;
            UpdateWeaponPose(0.125f);

        }
    }

    private void Alert()
    {
        awaitingPlayer = false;
        health.Damaged -= Alert;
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
        Vector3 aimPoint = TargetPoint();
        Vector3 origin = transform.position + Vector3.up * 1.4f;
        Vector3 toPlayer = aimPoint - origin;
        bool visible = toPlayer.magnitude <= 26f && HasLineOfSight(origin, aimPoint);
        if (awaitingPlayer)
        {
            if (!visible || toPlayer.sqrMagnitude > 144f || Mathf.Abs(toPlayer.y) > 2.5f)
            {
                agent.isStopped = true;
                return;
            }
            Alert();
        }
        sightTime = visible ? sightTime + Time.deltaTime : 0f;

        UpdateJump();
        if (visible) CheckDodge();
        bool dodging = Time.time < dodgeUntil;
        float desiredSpeed = dodging ? 3.4f : toPlayer.magnitude > 9f ? 2.84f : 1.8f;
        agent.speed = Mathf.MoveTowards(agent.speed, desiredSpeed, Time.deltaTime * 3.5f);
        if (!dodging && Time.time >= nextPath)
        {
            nextPath = Time.time + 0.2f;
            if (!visible || toPlayer.magnitude > 9f)
            {
                agent.stoppingDistance = visible ? 7f : 0.6f;
                agent.SetDestination(player.transform.position);
            }
            else if (toPlayer.magnitude < 3f)
            {
                TryDestination(transform.position - Vector3.ProjectOnPlane(toPlayer, Vector3.up).normalized * 2f);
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

        float speed = agent.velocity.magnitude;
        directionalPose?.UpdateDirection(agent.velocity, Time.deltaTime);
        if (animator != null)
        {
            sprintBlend = Mathf.MoveTowards(sprintBlend, Mathf.InverseLerp(1.5f, 2.8f, speed), Time.deltaTime * 3f);
            animator.SetFloat("SprintBlend", sprintBlend);
            animator.SetFloat("WalkPlaybackSpeed", Mathf.Clamp(speed / Mathf.Lerp(1.31f, 2.84f, sprintBlend), 0.05f, 1.6f));
            animator.SetFloat("JumpPlaybackSpeed", 1.2f / JumpDuration);
            int desired = jumpElapsed >= 0f ? Jump : speed > 0.1f ? (directionalPose.Backwards ? BackwardWalk : Walk) : Idle;
            if (desired != locomotionState)
            {
                locomotionState = desired;
                animator.CrossFadeInFixedTime(desired, 0.12f);
            }
        }
        if (visible && sightTime >= 0.55f && Time.time >= nextShot &&
            jumpElapsed < 0f && Vector3.Angle(transform.forward, facing) < (toPlayer.magnitude < 3f ? 35f : 15f))
        {
            fireRequested = true;
        }
    }

    private void LateUpdate()
    {
        if (player == null || health == null || health.IsDead || weapon == null) return;
        directionalPose?.Apply(jumpElapsed >= 0f ? 0.3f : 1f);
        UpdateWeaponPose(Time.deltaTime);
        if (!fireRequested || !player.IsCameraReady) return;
        fireRequested = false;
        Vector3 aimPoint = TargetPoint();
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
        float distance = Vector3.Distance(transform.position, player.transform.position);
        weapon.localPosition = new Vector3(0.14f, 1.25f, Mathf.Lerp(0.06f, 0.35f, Mathf.InverseLerp(0.5f, 2f, distance)) - recoil * 0.045f);
        Vector3 toTarget = TargetPoint() - weapon.position;
        if (toTarget.sqrMagnitude > 0.001f)
            weapon.rotation = Quaternion.LookRotation(toTarget) * Quaternion.Euler(-recoil * 8f, 0f, 0f);
        handGrip?.Apply(weapon, RightGrip, LeftGrip, true, deltaTime);
    }

    private Vector3 TargetPoint()
    {
        if (targetBody == null) targetBody = player.GetComponent<CharacterController>();
        // Aim inside the actual damage collider, including while the player jumps.
        return targetBody != null ? targetBody.bounds.center + Vector3.up * targetBody.height * 0.12f
            : player.transform.position + Vector3.up;
    }

    private bool TryDestination(Vector3 candidate)
    {
        if (!NavMesh.SamplePosition(candidate, out NavMeshHit spot, 0.8f, NavMesh.AllAreas) ||
            Mathf.Abs(spot.position.y - agent.nextPosition.y) > 0.5f) return false;
        var path = new NavMeshPath();
        if (!agent.CalculatePath(spot.position, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        agent.stoppingDistance = 0.1f;
        return agent.SetPath(path);
    }

    private void CheckDodge()
    {
        if (Time.time < nextDodge || Time.time < nextThreatCheck || jumpElapsed >= 0f) return;
        nextThreatCheck = Time.time + 0.15f;
        foreach (SuperhotProjectile bullet in SuperhotProjectile.Active)
        {
            if (bullet == null || bullet.Owner == null || !bullet.Owner.IsChildOf(player.transform)) continue;
            Vector3 velocity = bullet.Velocity;
            if (velocity.sqrMagnitude < 0.01f) continue;
            Vector3 offset = transform.position + Vector3.up - bullet.transform.position;
            float arrival = Vector3.Dot(offset, velocity) / velocity.sqrMagnitude;
            if (arrival < 0.18f || arrival > 0.9f || (offset - velocity * arrival).sqrMagnitude > 0.85f * 0.85f) continue;
            Vector3 side = Vector3.Cross(Vector3.up, velocity).normalized * (Random.value < 0.5f ? -1f : 1f);
            if (!TryDestination(transform.position + side * 2.2f) && !TryDestination(transform.position - side * 2.2f)) continue;
            dodgeUntil = Time.time + 0.85f;
            nextDodge = Time.time + Random.Range(2.5f, 4f);
            // Jump only with room overhead. Most evasions remain short side runs.
            if (Random.value < 0.4f && HasJumpClearance()) jumpElapsed = 0f;
            break;
        }
    }

    private bool HasJumpClearance()
    {
        Vector3 center = transform.position + Vector3.up;
        foreach (Collider obstacle in Physics.OverlapCapsule(center, center + Vector3.up * 1.4f,
                     0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (!obstacle.transform.IsChildOf(transform)) return false;
        return true;
    }

    private void UpdateJump()
    {
        if (jumpElapsed < 0f) return;
        jumpElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(jumpElapsed / JumpDuration);
        agent.baseOffset = normalBaseOffset + 4f * 0.75f * t * (1f - t);
        if (t >= 1f)
        {
            jumpElapsed = -1f;
            agent.baseOffset = normalBaseOffset;
        }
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
        bullet.AddComponent<SuperhotProjectile>().Initialize(transform, direction, BulletSpeed, material);
    }

    private void Die()
    {
        // [Throw] Drop the gun so the player can pick it up.
        if (weapon != null)
        {
            Transform dropped = weapon;
            weapon = null;
            SuperhotWeaponPickup.Drop(dropped, agent != null ? agent.velocity : Vector3.zero);
        }
        if (agent.isOnNavMesh) agent.isStopped = true;
        foreach (Collider collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
        if (animator != null) animator.enabled = false;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        Destroy(gameObject, 1.5f);
        enabled = false;
    }
}
