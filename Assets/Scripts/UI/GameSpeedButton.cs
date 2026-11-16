using UnityEngine;
using UnityEngine.UI;

// Cycles the game speed each time the button is pressed: 1x -> 2x -> 3x -> 4x -> back to 1x.
[RequireComponent(typeof(Button))]
public class GameSpeedButton : MonoBehaviour
{
    [SerializeField] private float[] speeds = { 1f, 2f, 3f, 4f };
    [SerializeField] private Text speedLabel;
    [SerializeField] private Image buttonImage;
    [SerializeField] private Color[] speedColors =
    {
        new Color(0.27f, 0.73f, 0.35f), // 1x green
        new Color(0.95f, 0.65f, 0.15f), // 2x orange
        new Color(0.90f, 0.30f, 0.25f), // 3x red
        new Color(0.60f, 0.25f, 0.80f), // 4x purple
    };

    private int index;

    public float CurrentSpeed => speeds[index];

    private void Awake()
    {
        if (speeds == null || speeds.Length == 0 || speedLabel == null)
        {
            Debug.LogError("GameSpeedButton requires at least one speed and a speed label reference.", this);
            enabled = false;
            return;
        }

        GetComponent<Button>().onClick.AddListener(CycleSpeed);
        Apply();
    }

    private void OnDestroy()
    {
        // Never leave the game stuck fast-forwarded when this button goes away (e.g. leaving Play mode).
        Time.timeScale = 1f;
    }

    public void CycleSpeed()
    {
        Sfx.Play("ui_click", 0.5f);
        index = (index + 1) % speeds.Length;
        Apply();
    }

    private void Apply()
    {
        // Changing speed while paused only takes effect once the game is resumed.
        if (!PauseButton.IsPaused && !GameOverScreen.IsShown)
            Time.timeScale = speeds[index];
        speedLabel.text = "SPEED " + speeds[index] + "x";
        if (buttonImage != null && speedColors != null && speedColors.Length > 0)
            buttonImage.color = speedColors[Mathf.Min(index, speedColors.Length - 1)];
    }
}
