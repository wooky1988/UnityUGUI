using UnityEngine;
using UnityEngine.EventSystems;

public class EventProbe : MonoBehaviour,
IPointerEnterHandler, IPointerExitHandler,
IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
IBeginDragHandler, IDragHandler, IEndDragHandler, 
ISelectHandler, IDeselectHandler,
ISubmitHandler, ICancelHandler, IMoveHandler
{
    public bool logDrag = false;

    static string Tag(string evt, string name) =>
        $"[W3][f{Time.frameCount}] {evt,-10} {name}";
    
     public void OnPointerEnter(PointerEventData e)
        => Debug.Log(Tag("Enter", name), this);

    public void OnPointerExit(PointerEventData e)
        => Debug.Log(Tag("Exit", name), this);

    public void OnPointerDown(PointerEventData e)
        => Debug.Log(Tag("Down", name) + $"  button={e.button}", this);

    public void OnPointerUp(PointerEventData e)
        => Debug.Log(Tag("Up", name) + $"  button={e.button}  eligibleForClick={e.eligibleForClick}", this);

    public void OnPointerClick(PointerEventData e)
        => Debug.Log(Tag("Click", name) + $"  button={e.button}  clickCount={e.clickCount}  pos={e.position}", this);

    public void OnBeginDrag(PointerEventData e)
    {
        if (logDrag) Debug.Log(Tag("BeginDrag", name), this);
    }

    public void OnDrag(PointerEventData e)
    {
        if (logDrag) Debug.Log(Tag("Drag", name), this);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (logDrag) Debug.Log(Tag("EndDrag", name), this);
    }

    public void OnSelect(BaseEventData e)
        => Debug.Log(Tag("Select", name), this);

    public void OnDeselect(BaseEventData e)
        => Debug.Log(Tag("Deselect", name), this);

    public void OnSubmit(BaseEventData e)
        => Debug.Log(Tag("Submit", name), this);

    public void OnCancel(BaseEventData e)
        => Debug.Log(Tag("Cancel", name), this);

    public void OnMove(AxisEventData e)
        => Debug.Log(Tag("Move", name) + $"  dir={e.moveDir}", this);
}
