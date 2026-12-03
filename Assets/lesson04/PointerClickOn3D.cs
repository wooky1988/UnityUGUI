using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class PointerClickOn3D : MonoBehaviour,
IPointerClickHandler,IPointerDownHandler,IPointerUpHandler,
IPointerEnterHandler,IPointerExitHandler
{
    public void OnPointerDown(PointerEventData eventData)
        => Debug.Log($"[EventSystem] Down → {name}");

    public void OnPointerUp(PointerEventData eventData)
        => Debug.Log($"[EventSystem] Up → {name}");

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"[EventSystem] Click → {name}  屏幕点={eventData.position}");
        var r = GetComponent<Renderer>();
        if (r != null) r.material.color = Color.magenta;
    }

    public void OnPointerEnter(PointerEventData eventData)
        => Debug.Log($"[EventSystem] Enter {name}");

    public void OnPointerExit(PointerEventData eventData)
        => Debug.Log($"[EventSystem] Exit {name}");
}
