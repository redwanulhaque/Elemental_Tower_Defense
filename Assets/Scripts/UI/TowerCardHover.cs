using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Added to each shop card by TowerShopTooltip: reports when the mouse enters or leaves the card.
public class TowerCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public event Action<TowerCardHover> Entered;
    public event Action<TowerCardHover> Exited;

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke(this);

    public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke(this);

    private void OnDisable() => Exited?.Invoke(this);
}
