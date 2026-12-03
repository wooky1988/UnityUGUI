using UnityEngine;
using UnityEngine.EventSystems;
public class EtLabAddByCode : MonoBehaviour
{
    
    void Start()
    {
        var trigger = GetComponent<EventTrigger>();
        if (trigger == null)
        {
            trigger = gameObject.AddComponent<EventTrigger>();
        }

        var entry = new EventTrigger.Entry();
        entry.eventID = EventTriggerType.PointerDown;
        entry.callback.AddListener((data) =>
        { 
            var p = data as PointerEventData;
            if (p == null) return;
            Debug.Log($"[ET-Code] PointerDown {name}  button={p.button}", this);
        });

        trigger.triggers.Add(entry);
    }
}
