using UnityEngine;
using UnityEngine.UI;

// Put on a UI Button: loads a scene, starts a new game or a level (level select), or quits.
[RequireComponent(typeof(Button))]
public class SceneLink : MonoBehaviour
{
    public enum Mode { LoadScene, NewGame, Continue, Quit, StartLevel }

    [Header("Action")]
    [SerializeField] Mode mode = Mode.LoadScene;
    [SerializeField] string sceneName;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Go);
        if (mode == Mode.Continue) GetComponent<Button>().interactable = SaveSystem.HasSave;
    }

    void Go()
    {
        switch (mode)
        {
            case Mode.Continue: GameManager.Instance.ContinueGame(); break;
            case Mode.NewGame: GameManager.Instance.StartNewGame(sceneName); break;
            case Mode.StartLevel: GameManager.Instance.StartLevel(sceneName); break;
            case Mode.Quit: Application.Quit(); break;
            default: GameManager.Instance.LoadScene(sceneName); break;
        }
    }
}