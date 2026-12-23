using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The pointer on one slot of the <see cref="Inventory"/>. Not a Button: a clicked Button stays selected, and
/// Space (which closes the panel) would then press it again.
/// </summary>
public class InventorySlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Action Entered;
    public Action Exited;
    public Action Clicked;

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
    public void OnPointerExit(PointerEventData eventData) => Exited?.Invoke();
    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
}
