using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EtClickOnly : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
{
    public void OnPointerDown(PointerEventData e)
        => Debug.Log($"[ClickOnly] Down {name}", this);

    public void OnPointerUp(PointerEventData e)
        => Debug.Log($"[ClickOnly] Up {name}  eligibleForClick={e.eligibleForClick}", this);

    public void OnPointerClick(PointerEventData e)
        => Debug.Log($"[ClickOnly] Click {name}  button={e.button}", this);
}