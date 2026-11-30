using System;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [Header("Health Bar")]
    public float max = 100f;
    public float minDamage = 0f; // coups plus faibles ignorés (murs épais : seul le coup chargé les entame)

    public float Current { get; private set; }
    public bool IsAlive => Current > 0f;

    // Vrai pendant une invulnérabilité (joueur juste touché…) : TakeDamage n'a aucun effet
    public bool Invulnerable { get; set; }

    public event Action<DamageInfo> Damaged;
    public event Action Died;
    public event Action<float, float> Changed;   // current, max: after damage or heal

    void Awake()
    {
        Current = max;
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive || Invulnerable || info.amount < minDamage) return;
        Current = Mathf.Max(0f, Current - info.amount);
        Damaged?.Invoke(info);
        Changed?.Invoke(Current, max);
        if (Current <= 0f) Died?.Invoke();
    }

    public void Heal(float amount)
    {
        if (!IsAlive) return;
        Current = Mathf.Min(max, Current + amount);
        Changed?.Invoke(Current, max);
    }
}