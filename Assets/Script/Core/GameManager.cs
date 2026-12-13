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
    [SerializeField] string currentLevelScene = "";   // the gameplay scene the save refers to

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

        // Static handlers, removed before being added: never registered twice,
        // even when Unity keeps static state between two Play sessions.
        SceneManager.sceneLoaded -= HandleFirstSceneLoaded;
        SceneManager.sceneLoaded += HandleFirstSceneLoaded;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleFirstSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= HandleFirstSceneLoaded;
        Instance.playerLevel = DefaultLevelFor(scene.name);
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null) Instance.OnSceneLoaded(scene, mode);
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

        // Entering a new gameplay scene: its checkpoints start from zero, and we save.
        if (scene.name != currentLevelScene)
        {
            currentLevelScene = scene.name;
            lastCheckpointId = "";
            WriteSave();
        }
        else
        {
            RespawnAtCheckpoint();
        }

        foreach (string prefabName in new[] { "HUD", "GameplayMenus" })
        {
            GameObject prefab = Resources.Load<GameObject>(prefabName);
            if (prefab != null) Instantiate(prefab);
            else Debug.LogWarning(prefabName + " prefab missing from Assets/Resources.");
        }
    }

    // New Game: back to level 1, no checkpoint, old save removed.
    public void StartNewGame(string firstScene)
    {
        playerLevel = 1;
        lastCheckpointId = "";
        currentLevelScene = "";
        SaveSystem.Delete();
        LoadScene(firstScene);
    }

    // Level select: straight into a level, with the player level it expects
    // (the same as when the scene is played from the editor). The save is kept until the level saves.
    public void StartLevel(string sceneName)
    {
        playerLevel = DefaultLevelFor(sceneName);
        lastCheckpointId = "";
        currentLevelScene = "";
        LoadScene(sceneName);
    }

    // Continue: back to the saved scene, level and checkpoint.
    public void ContinueGame()
    {
        if (!SaveSystem.TryLoad(out SaveData data)) return;
        playerLevel = data.level;
        lastCheckpointId = data.checkpointId;
        currentLevelScene = data.scene;
        LoadScene(data.scene);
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
        WriteSave();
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

    void WriteSave()
    {
        if (string.IsNullOrEmpty(currentLevelScene)) return;
        SaveSystem.Save(new SaveData
        {
            scene = currentLevelScene,
            level = playerLevel,
            checkpointId = lastCheckpointId
        });
    }

    // Same scene reloaded (Retry or Continue): put the player back on the last checkpoint.
    void RespawnAtCheckpoint()
    {
        if (string.IsNullOrEmpty(lastCheckpointId)) return;

        Checkpoint target = null;
        foreach (Checkpoint cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            if (cp.checkpointId == lastCheckpointId) target = cp;
        if (target == null) return;

               // Two objects carry the Player tag (root and model): find the movement script instead.
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        if (movement == null) return;
        GameObject player = movement.gameObject;
        // The CharacterController must be off to move the player by hand.
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(target.transform.position, target.transform.rotation);
        if (cc != null) cc.enabled = true;
    }
}