using System;
using UnityEngine;
using UnityEngine.UI;

public class TowerShopPanel : MonoBehaviour
{
    [Serializable]
    public class TowerCard
    {
        public string displayName;
        public int price;
        public Button button;
        public Image selectionFrame;
        [Tooltip("The tower placed when this card is bought. Leave empty for towers that aren't built yet.")]
        public GameObject towerPrefab;
    }

    [SerializeField] private TowerCard[] cards;
    [SerializeField] private Text selectedNameText;
    [SerializeField] private int initialSelection;

    public TowerCard[] Cards => cards;

    public int SelectedIndex { get; private set; } = -1;

    public TowerCard SelectedCard => SelectedIndex >= 0 ? cards[SelectedIndex] : null;

    public event Action<TowerCard> SelectionChanged;

    // Raised only when the player clicks a card (not for the initial selection).
    public event Action<TowerCard> CardClicked;

    private void Awake()
    {
        if (cards == null || cards.Length == 0)
        {
            Debug.LogError("TowerShopPanel requires tower cards.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < cards.Length; i++)
        {
            int index = i;
            cards[i].button.onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", 0.5f);
                Select(index);
                CardClicked?.Invoke(cards[index]);
            });
        }

        Select(Mathf.Clamp(initialSelection, 0, cards.Length - 1));
    }

    public void Select(int index)
    {
        if (index < 0 || index >= cards.Length)
        {
            Debug.LogError("Tower card index is out of range.", this);
            return;
        }

        SelectedIndex = index;
        // Optional highlight: only shown when a card has a selection frame assigned.
        for (int i = 0; i < cards.Length; i++)
            if (cards[i].selectionFrame != null)
                cards[i].selectionFrame.enabled = i == index;

        // Optional: only shown when a label is assigned.
        if (selectedNameText != null)
            selectedNameText.text = cards[index].displayName;
        SelectionChanged?.Invoke(cards[index]);
    }
}
