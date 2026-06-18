using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSceneManager : MonoBehaviour
{
    [Header("场景名称")]
    public string multiplayerSceneName = "Multiplayer";
    public string tutorialSceneName    = "Tutorial";

    public void ReloadCurrentScene()
    {
        string current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        UnityEngine.SceneManagement.SceneManager.LoadScene(current);
    }

    public void LoadMultiplayerScene()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(multiplayerSceneName);
    }

    public void LoadTutorialScene()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(tutorialSceneName);
    }
    
    public void LoadCustomScene(string sceneName)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
    }
}
