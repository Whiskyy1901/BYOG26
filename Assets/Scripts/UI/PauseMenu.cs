using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject _pausePanel;
    [SerializeField] private UpgradesScreen _upgradesScreen; // optional, found automatically if left empty

    public static bool IsPaused { get; private set; }

    private static int _lastMenuCloseFrame = -10;

    // Gameplay scripts (shooting, aiming, dashing...) should check this before reading input.
    // Also stays true for a frame after a menu closes, so the click that picks an upgrade
    // or hits "Resume" doesn't also fire your gun.
    public static bool GameplayBlocked =>
        IsPaused || UpgradesScreen.IsActive || Time.frameCount <= _lastMenuCloseFrame + 1;

    public static void NotifyMenuClosed() => _lastMenuCloseFrame = Time.frameCount;

    private void Start()
    {
        if (_upgradesScreen == null) _upgradesScreen = FindAnyObjectByType<UpgradesScreen>();
        SetPaused(false);
    }

    private void Update()
    {
        if (!EscapePressed()) return;

        // PauseMenu is the ONLY script that reads Escape.
        // If the upgrade screen is open, Escape closes it and does nothing else.
        if (UpgradesScreen.IsActive && _upgradesScreen != null)
            _upgradesScreen.EnableMenu(false);
        else
            SetPaused(!IsPaused);
    }

    private bool EscapePressed()
    {
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused && !paused) NotifyMenuClosed();
        IsPaused = paused;
        if (_pausePanel != null) _pausePanel.SetActive(paused);
        UpdateTimeScale();
    }

    // Single place that decides the time scale, so the two menus can't fight over it
    public static void UpdateTimeScale()
    {
        Time.timeScale = (IsPaused || UpgradesScreen.IsActive) ? 0f : 1f;
    }

    // Hook these up to your UI buttons' OnClick
    public void Resume() => SetPaused(false);

    public void Restart()
    {
        SetPaused(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void LoadScene(string sceneName)
    {
        SetPaused(false);
        SceneManager.LoadScene(sceneName);
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    private void OnDestroy()
    {
        // Never leave the game frozen if this object gets destroyed while paused
        IsPaused = false;
        Time.timeScale = 1f;
    }
}