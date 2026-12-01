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

    public void Initialize(bool player, int hitPoints)
    {
        IsPlayer = player;
        HitPoints = Mathf.Max(1, hitPoints);
    }

    public bool ApplyDamage(int amount, SuperhotHealth attacker)
    {
        if (IsDead || amount <= 0 || Time.time < invulnerableUntil ||
            (attacker != null && attacker.IsPlayer == IsPlayer)) return false;
        HitPoints = Mathf.Max(0, HitPoints - amount);
        if (IsPlayer) invulnerableUntil = Time.time + 0.35f;
        Damaged?.Invoke();
        if (IsDead) Died?.Invoke();
        return true;
    }
}
