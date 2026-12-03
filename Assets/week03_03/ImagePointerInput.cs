
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Graphic))]
public class ImagePointerInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public void OnPointerDown(PointerEventData eventData)
        => Debug.Log($"[W3] Image Down {name}  button={eventData.button}", this);

    public void OnPointerUp(PointerEventData eventData)
        => Debug.Log($"[W3] Image Up {name}  button={eventData.button}", this);

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"[W3] Image Click {name}  button={eventData.button} (右键也会进这里, Button.onClick 不会）", this);
        var g = GetComponent<Graphic>();
        if (g != null)
            g.color = eventData.button == PointerEventData.InputButton.Left ? Color.cyan : Color.yellow;
    }
}
