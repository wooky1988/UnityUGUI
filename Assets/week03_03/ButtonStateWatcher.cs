
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ButtonStateWatcher : Button
{
    // Start is called before the first frame update
    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);
        Debug.Log($"[W3][f{Time.frameCount}] State {name} → {state}  instant={instant}  interactable={IsInteractable()}", this);
    }

    public override void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"[W3][f{Time.frameCount}] Button.OnPointerClick {name}  button={eventData.button}", this);
        base.OnPointerClick(eventData);
    }

    public override void OnSubmit(BaseEventData eventData)
    {
        Debug.Log($"[W3][f{Time.frameCount}] Button.OnSubmit {name}", this);
        base.OnSubmit(eventData);
    }

}
