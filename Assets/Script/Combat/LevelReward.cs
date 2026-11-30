using UnityEngine;

[RequireComponent(typeof(Health))]
public class LevelReward : MonoBehaviour
{
    Health health;
    bool granted;

    void Awake()
    {
        health = GetComponent<Health>();
        health.Died += OnDied;
    }

    void OnDestroy()
    {
        health.Died -= OnDied;
    }

    void OnDied()
    {
        if (granted || GameManager.Instance == null) return;
        granted = true;
        GameManager.Instance.GrantLevel();
    }
}