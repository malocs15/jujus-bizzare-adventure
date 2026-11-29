using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public const int MaxLevel = 5;

    [Header("Player state (visible for debugging)")]
    [SerializeField] int playerLevel = 1;
    [SerializeField] string lastCheckpointId = "";
    SceneFlow sceneFlow;

    public int PlayerLevel => playerLevel;
    public string LastCheckpointId => lastCheckpointId;

    public event Action<int> LevelUp;
    public event Action PlayerDied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("GameManager");
        Instance = go.AddComponent<GameManager>();
        DontDestroyOnLoad(go);
        Instance.sceneFlow = go.AddComponent<SceneFlow>();
        go.AddComponent<AudioManager>();
        SceneManager.sceneLoaded += Instance.OnFirstSceneLoaded;
        SceneManager.sceneLoaded += Instance.OnSceneLoaded;
    }

    void OnFirstSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnFirstSceneLoaded;
        playerLevel = DefaultLevelFor(scene.name);
    }

    static int DefaultLevelFor(string sceneName)
    {
        switch (sceneName)
        {
            case "Level1_Desert": return 2;
            case "Level2_Mansion": return 4;
            case "Sandbox": return MaxLevel;
            default: return 1;
        }
    }

        // Every scene: unfreeze the game, and add the menus where the player is.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Time.timeScale = 1f;
        if (GameObject.FindWithTag("Player") == null) return;

        GameObject menus = Resources.Load<GameObject>("GameplayMenus");
        if (menus != null) Instantiate(menus);
        else Debug.LogWarning("GameplayMenus prefab missing from a Resources folder.");
    }

    // New Game: back to level 1, no checkpoint.
    public void StartNewGame(string firstScene)
    {
        playerLevel = 1;
        lastCheckpointId = "";
        LoadScene(firstScene);
    }

    [ContextMenu("Grant level")]
    public void GrantLevel()
    {
        if (playerLevel >= MaxLevel) return;
        playerLevel++;
        LevelUp?.Invoke(playerLevel);
    }

    public void SetCheckpoint(string id)
    {
        lastCheckpointId = id;
    }

    public void NotifyPlayerDied()
    {
        PlayerDied?.Invoke();
    }

    public void LoadScene(string sceneName)
    {
        sceneFlow.Load(sceneName);
    }

    [ContextMenu("Reload current scene")]
    public void ReloadCurrentScene()
    {
        LoadScene(SceneManager.GetActiveScene().name);
    }
}