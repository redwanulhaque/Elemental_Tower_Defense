using UnityEngine;
using UnityEngine.UI;

public class PlayerLives : MonoBehaviour
{
    [SerializeField] private int startingLives = 20;
    [SerializeField] private Text livesCountText;
    [Tooltip("At or below this many lives, a lost life plays a warning sound instead of the normal one.")]
    [SerializeField, Min(0)] private int lowLivesWarning = 5;

    public static PlayerLives Instance { get; private set; }

    public int CurrentLives { get; private set; }

    private void Awake()
    {
        if (livesCountText == null)
        {
            Debug.LogError("PlayerLives requires a lives count text reference.", this);
            enabled = false;
            return;
        }

        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one PlayerLives component can be active.", this);
            enabled = false;
            return;
        }

        Instance = this;
        CurrentLives = Mathf.Max(0, startingLives);
        UpdateLivesText();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool LoseLife()
    {
        return LoseLives(1);
    }

    public bool LoseLives(int amount)
    {
        if (amount <= 0)
        {
            Debug.LogError("Lives lost must be greater than zero.", this);
            return false;
        }

        if (CurrentLives <= 0)
            return false;

        CurrentLives = Mathf.Max(0, CurrentLives - amount);
        UpdateLivesText();

        if (CurrentLives == 0)
            Debug.Log("All lives have been lost.", this);
        else if (CurrentLives <= lowLivesWarning)
            Sfx.Play("low_lives", 0.8f, 0f);
        else
            Sfx.Play("life_lost", 0.7f);

        return true;
    }

    private void UpdateLivesText()
    {
        livesCountText.text = CurrentLives.ToString();
    }

#if UNITY_EDITOR
    // Outside Play mode, show the starting lives instead of whatever number was saved in the scene's text.
    // Deferred because UI text can't be changed safely from inside OnValidate.
    private void OnValidate()
    {
        if (Application.isPlaying)
            return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || livesCountText == null || Application.isPlaying)
                return;
            string shown = Mathf.Max(0, startingLives).ToString();
            if (livesCountText.text != shown)
                livesCountText.text = shown;
        };
    }
#endif
}
