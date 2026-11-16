using UnityEngine;

// Added by TowerPlacer to every tower the player buys. Remembers what was paid so it can be sold back.
public class PlacedTower : MonoBehaviour
{
    // Fraction of the purchase price returned when the tower is sold.
    public const float SellRefundFraction = 0.5f;

    public string DisplayName { get; private set; }
    public int Price { get; private set; }

    public int SellValue => Mathf.FloorToInt(Price * SellRefundFraction);

    public void Init(string displayName, int price)
    {
        DisplayName = displayName;
        Price = Mathf.Max(0, price);
    }
}
