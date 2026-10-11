using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class MainMenu : MonoBehaviour
{
   #if UNITY_EDITOR
    // SceneAsset only exists inside the editor, so these are compiled out of builds.
    // Drag your scenes here; the names below get filled in automatically.
    [SerializeField] private SceneAsset gameScene;
    [SerializeField] private SceneAsset creditsScene;
#endif
 
    [Header("Scene names (auto-filled from the scenes above)")]
    [SerializeField] private string _gameSceneName;
    [SerializeField] private string _creditsSceneName;
 
    [SerializeField] private string _Ishanturl = "https://";
    [SerializeField] private string _Altaafurl = "https://";

    public Animator transition;
   public float transitionTime = 1f;

   #if UNITY_EDITOR
      private void OnValidate()
    {
        if (gameScene != null) _gameSceneName = gameScene.name;
        if (creditsScene != null) _creditsSceneName = creditsScene.name;
    }
   #endif
    public void LoadNextLevel()
    {
        StartCoroutine(LoadLevel());
    }

    IEnumerator LoadLevel()
    {
        if (transition != null)
            transition.SetTrigger("Start");
 
        yield return new WaitForSeconds(transitionTime);
 
        LoadScene(_gameSceneName);
    }

    public void Ishant()
    {
        if (!string.IsNullOrWhiteSpace(_Ishanturl))
            Application.OpenURL(_Ishanturl);
    }
    public void Altaaf()
    {
        if (!string.IsNullOrWhiteSpace(_Altaafurl))
            Application.OpenURL(_Altaafurl);
    }

    public void OnStart()
    {
        LoadScene(_gameSceneName);
    }
    public void OnCredits()
    {
        LoadScene(_creditsSceneName);
    }
    public void OnQuit()
    {
        Application.Quit();
    }
    private void LoadScene(string sceneName)
   {
      if(string.IsNullOrEmpty(sceneName))
      {
          Debug.LogError("MainMenu: scene name is empty. Assign the scene in the inspector.", this);
            return;
      }
      SceneManager.LoadScene(sceneName);
   }
}