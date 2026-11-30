using UnityEngine;
using UnityEngine.UI;

// Put on a UI Button: loads a scene, starts a new game, or quits.
[RequireComponent(typeof(Button))]
public class SceneLink : MonoBehaviour
{
    public enum Mode { LoadScene, NewGame, Quit }

    [Header("Action")]
    [SerializeField] Mode mode = Mode.LoadScene;
    [SerializeField] string sceneName;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Go);
    }

    void Go()
    {
        switch (mode)
        {
            case Mode.NewGame: GameManager.Instance.StartNewGame(sceneName); break;
            case Mode.Quit: Application.Quit(); break;
            default: GameManager.Instance.LoadScene(sceneName); break;
        }
    }
}