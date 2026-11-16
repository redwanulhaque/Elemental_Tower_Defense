using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Toggles the game between paused and running. While paused, time is frozen, a "PAUSED"
// overlay covers the play area and the button shows a play icon. Resuming restores the
// speed chosen on the GameSpeedButton (1x/2x/3x).
[RequireComponent(typeof(Button))]
public class PauseButton : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Sprite pauseSprite;
    [SerializeField] private Sprite resumeSprite;
    [SerializeField] private GameObject pausedOverlay;
    [SerializeField] private Button overlayResumeButton;
    [SerializeField] private GameSpeedButton speedButton;

    public static bool IsPaused { get; private set; }

    private void Awake()
    {
        if (icon == null || pauseSprite == null || resumeSprite == null || pausedOverlay == null)
        {
            Debug.LogError("PauseButton requires an icon, both sprites and a paused overlay.", this);
            enabled = false;
            return;
        }

        IsPaused = false;
        GetComponent<Button>().onClick.AddListener(TogglePause);
        if (overlayResumeButton != null)
            overlayResumeButton.onClick.AddListener(Resume);
        Apply();
    }

    private void Update()
    {
        // The How to Play menu owns Esc while it's open (it closes the menu instead of pausing).
        if (HowToPlayMenu.BlocksKeys)
            return;
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.pKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            TogglePause();
#else
        if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape))
            TogglePause();
#endif
    }

    private void OnDestroy()
    {
        IsPaused = false;
        Time.timeScale = 1f;
    }

    public void TogglePause()
    {
        // The game over screen keeps the game frozen; nothing may unpause it.
        if (GameOverScreen.IsShown || HowToPlayMenu.IsOpen)
            return;
        Sfx.Play("ui_click", 0.5f);
        if (IsPaused) Resume(); else Pause();
    }

    public void Pause()
    {
        IsPaused = true;
        Apply();
    }

    public void Resume()
    {
        IsPaused = false;
        Apply();
    }

    private void Apply()
    {
        Time.timeScale = IsPaused ? 0f : (speedButton != null ? speedButton.CurrentSpeed : 1f);
        icon.sprite = IsPaused ? resumeSprite : pauseSprite;
        pausedOverlay.SetActive(IsPaused);
    }
}
