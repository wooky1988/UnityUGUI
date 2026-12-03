using UnityEngine;
using UnityEngine.EventSystems;

public class EtSpy : EventTrigger
{
    static string Tag(string evt, string name) =>
        $"[ET-Spy][f{Time.frameCount}] {evt,-18} {name}";

    public override void OnPointerEnter(PointerEventData e)
    {
        Debug.Log(Tag("Enter", name), this);
        base.OnPointerEnter(e);
    }

    public override void OnPointerExit(PointerEventData e)
    {
        Debug.Log(Tag("Exit", name), this);
        base.OnPointerExit(e);
    }

    public override void OnPointerDown(PointerEventData e)
    {
        Debug.Log(Tag("Down", name) + $"  button={e.button}", this);
        base.OnPointerDown(e);
    }

    public override void OnPointerUp(PointerEventData e)
    {
        Debug.Log(Tag("Up", name) + $"  eligibleForClick={e.eligibleForClick}  dragging={e.dragging}", this);
        base.OnPointerUp(e);
    }

    public override void OnPointerClick(PointerEventData e)
    {
        Debug.Log(Tag("Click", name) + $"  button={e.button}", this);
        base.OnPointerClick(e);
    }

    public override void OnInitializePotentialDrag(PointerEventData e)
    {
        Debug.Log(Tag("InitPotentialDrag", name), this);
        base.OnInitializePotentialDrag(e);
    }

    public override void OnBeginDrag(PointerEventData e)
    {
        Debug.Log(Tag("BeginDrag", name) + "  ← Inspector 没加 BeginDrag 也会进这里", this);
        base.OnBeginDrag(e);
    }

    public override void OnDrag(PointerEventData e)
    {
        Debug.Log(Tag("Drag", name), this);
        base.OnDrag(e);
    }

    public override void OnEndDrag(PointerEventData e)
    {
        Debug.Log(Tag("EndDrag", name), this);
        base.OnEndDrag(e);
    }
}
