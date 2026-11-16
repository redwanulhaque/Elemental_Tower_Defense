using UnityEngine;
using UnityEngine.UI;

public class RoundDisplay : MonoBehaviour
{
    [SerializeField] private Text roundText;

    public static RoundDisplay Instance { get; private set; }

    public int CurrentRound { get; private set; } = 1;

    private void Awake()
    {
        if (roundText == null)
        {
            Debug.LogError("RoundDisplay requires a round text reference.", this);
            enabled = false;
            return;
        }

        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one RoundDisplay component can be active.", this);
            enabled = false;
            return;
        }

        Instance = this;
        UpdateRoundText();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void SetRound(int round)
    {
        // Endless: there is no last round.
        CurrentRound = Mathf.Max(1, round);
        UpdateRoundText();
    }

    private void UpdateRoundText()
    {
        roundText.text = CurrentRound.ToString();
    }

#if UNITY_EDITOR
    // Outside Play mode, show what the game will show at the start ("1") instead of whatever text was saved in the scene.
    // Deferred because UI text can't be changed safely from inside OnValidate.
    private void OnValidate()
    {
        if (Application.isPlaying)
            return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || roundText == null || Application.isPlaying)
                return;
            if (roundText.text != "1")
                roundText.text = "1";
        };
    }
#endif
}
