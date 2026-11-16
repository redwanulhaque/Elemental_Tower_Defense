using UnityEngine;
using UnityEngine.UI;

public class PlayerCurrency : MonoBehaviour
{
    public const int BalloonPopReward = 5;

    [SerializeField] private int startingMoney;
    [SerializeField] private Text currencyCountText;

    public static PlayerCurrency Instance { get; private set; }

    public int Balance { get; private set; }

    private void Awake()
    {
        if (currencyCountText == null)
        {
            Debug.LogError("PlayerCurrency requires a currency count text reference.", this);
            enabled = false;
            return;
        }

        if (Instance != null && Instance != this)
        {
            Debug.LogError("Only one PlayerCurrency component can be active.", this);
            enabled = false;
            return;
        }

        Instance = this;
        Balance = Mathf.Max(0, startingMoney);
        UpdateCurrencyText();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool AddMoney(int amount)
    {
        if (amount <= 0)
        {
            Debug.LogError("Currency rewards must be greater than zero.", this);
            return false;
        }

        if (amount > int.MaxValue - Balance)
        {
            Debug.LogError("Currency balance cannot exceed the supported maximum.", this);
            return false;
        }

        Balance += amount;
        UpdateCurrencyText();
        return true;
    }

    public bool CanAfford(int amount) => amount >= 0 && Balance >= amount;

    // Takes the money only if the player has enough. Returns false (and changes nothing) otherwise.
    public bool TrySpend(int amount)
    {
        if (amount < 0)
        {
            Debug.LogError("Cannot spend a negative amount.", this);
            return false;
        }

        if (Balance < amount)
            return false;

        Balance -= amount;
        UpdateCurrencyText();
        return true;
    }

    private void UpdateCurrencyText()
    {
        currencyCountText.text = "$" + Balance.ToString();
    }
}
