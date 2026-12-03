using System;
using UnityEngine;

public sealed class SuperhotHealth : MonoBehaviour
{
    public bool IsPlayer { get; private set; }
    public int HitPoints { get; private set; }
    public bool IsDead => HitPoints <= 0;
    public event Action Died;
    public event Action Damaged;
    private float invulnerableUntil;
    public Vector3 LastHitPoint { get; private set; }
    public Vector3 LastHitDirection { get; private set; }

    public void Initialize(bool player, int hitPoints)
    {
        IsPlayer = player;
        HitPoints = Mathf.Max(1, hitPoints);
    }

    public bool ApplyDamage(int amount, SuperhotHealth attacker)
        => ApplyDamage(amount, attacker, transform.position + Vector3.up,
            attacker != null ? transform.position - attacker.transform.position : transform.forward);

    public bool ApplyDamage(int amount, SuperhotHealth attacker, Vector3 point, Vector3 direction)
    {
        if (IsDead || amount <= 0 || Time.time < invulnerableUntil ||
            (attacker != null && attacker.IsPlayer == IsPlayer)) return false;
        LastHitPoint = point;
        LastHitDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
        HitPoints = Mathf.Max(0, HitPoints - amount);
        if (IsPlayer) invulnerableUntil = Time.time + 0.35f;
        Damaged?.Invoke();
        if (IsDead) Died?.Invoke();
        return true;
    }
}
