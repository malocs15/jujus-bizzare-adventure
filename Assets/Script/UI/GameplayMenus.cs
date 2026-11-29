using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Pause menu and game over screen, spawned by the GameManager in every gameplay scene.
// Pausing uses Time.timeScale (everything stops, the player too), unlike the time stop.
public class GameplayMenus : MonoBehaviour
{
    static GameplayMenus instance;   // only one menu at a time

    public static bool IsOpen { get; private set; }

    [Header("Panels")]
    [SerializeField] GameObject pausePanel;
    [SerializeField] GameObject gameOverPanel;

    [Header("Buttons")]
    [SerializeField] Button resumeButton;
    [SerializeField] Button pauseMenuButton;
    [SerializeField] Button retryButton;
    [SerializeField] Button gameOverMenuButton;

    [Header("Game over")]
    [SerializeField] float gameOverDelay = 1.5f;     // lets the death animation play
    [SerializeField] string mainMenuScene = "MainMenu";

    InputAction pauseAction;
    float gameOverTimer = -1f;
    bool gameOver;

    void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);       // a menu already exists in this scene
            return;
        }
        instance = this;
        pauseAction = InputSystem.actions.FindAction("Player/Pause", true);

        resumeButton.onClick.AddListener(Resume);
        retryButton.onClick.AddListener(Retry);
        pauseMenuButton.onClick.AddListener(BackToMenu);
        gameOverMenuButton.onClick.AddListener(BackToMenu);

        // Buttons need an EventSystem; the level scenes may not have one.
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        pausePanel.SetActive(false);
        gameOverPanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void OnEnable()
    {
        if (GameManager.Instance != null) GameManager.Instance.PlayerDied += OnPlayerDied;
    }

    void OnDisable()
    {
        if (GameManager.Instance != null) GameManager.Instance.PlayerDied -= OnPlayerDied;
        Close();                                   // never leave the game frozen
    }

    void Update()
    {
        if (instance != this) return;   // duplicate waiting to be destroyed
        // Real time: this must keep running while the game is paused.
        if (gameOverTimer > 0f)
        {
            gameOverTimer -= Time.unscaledDeltaTime;
            if (gameOverTimer <= 0f) Open(gameOverPanel);
            return;
        }

        if (gameOver || !pauseAction.WasPressedThisFrame()) return;
        if (pausePanel.activeSelf) Resume();
        else Open(pausePanel);
    }

    void OnPlayerDied()
    {
        gameOver = true;
        gameOverTimer = gameOverDelay;
    }

    void Open(GameObject panel)
    {
        panel.SetActive(true);
        IsOpen = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Close()
    {
        pausePanel.SetActive(false);
        gameOverPanel.SetActive(false);
        IsOpen = false;
        Time.timeScale = 1f;
    }

    void Resume()
    {
        Close();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Retry()
    {
        Close();
        GameManager.Instance.ReloadCurrentScene();   // checkpoints come with S1-J7
    }

    void BackToMenu()
    {
        Close();
        GameManager.Instance.LoadScene(mainMenuScene);
    }
}