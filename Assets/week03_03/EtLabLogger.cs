using UnityEngine;
using UnityEngine.EventSystems;

public class EtLabLogger : MonoBehaviour
{
    public void LogTag(string tag)
        => Debug.Log($"[ET] {tag} {name} ", this);

    public void Log(BaseEventData data)
    {
        var p = data as PointerEventData;
        if (p != null)
        {
            Debug.Log(
                $"[ET] {name}  button={p.button}  pos={p.position}  " +
                $"eligibleForClick={p.eligibleForClick}  dragging={p.dragging}  clickCount={p.clickCount}",
                this);
            return;
        }

        var axis = data as AxisEventData;
        if (axis != null)
        {
            Debug.Log($"[ET] {name}  Move dir={axis.moveDir}", this);
            return;
        }

        Debug.Log($"[ET] {name}  {data.GetType().Name}", this);
    }

    public void LogEnter(BaseEventData data) => Debug.Log($"[ET] Enter {name}", this);
    public void LogExit(BaseEventData data)  => Debug.Log($"[ET] Exit  {name}", this);
    public void LogDown(BaseEventData data)
    {
        var p = data as PointerEventData;
        Debug.Log($"[ET] Down  {name}  button={(p != null ? p.button.ToString() : "?")}", this);
    }
    public void LogUp(BaseEventData data)
    {
        var p = data as PointerEventData;
        Debug.Log($"[ET] Up    {name}  button={(p != null ? p.button.ToString() : "?")}  eligibleForClick={(p != null && p.eligibleForClick)}", this);
    }
    public void LogClick(BaseEventData data)
    {
        var p = data as PointerEventData;
        Debug.Log($"[ET] Click {name}  button={(p != null ? p.button.ToString() : "?")}  clickCount={(p != null ? p.clickCount : 0)}", this);
    }
}
