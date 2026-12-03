using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class W3LabHotkeys : MonoBehaviour
{
    public Selectable target;
    public CanvasGroup group;

    void Update()
    {
        if (target == null) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            target.interactable = !target.interactable;
            Debug.Log($"[W3] interactable = {target.interactable}  IsInteractable()={target.IsInteractable()}", target);
        }

        if (Input.GetKeyDown(KeyCode.Alpha2) && group != null)
        {
            group.interactable = !group.interactable;
            Debug.Log($"[W3] CanvasGroup.interactable = {group.interactable}  IsInteractable()={target.IsInteractable()}", target);
        }

        if (Input.GetKeyDown(KeyCode.Alpha3) && group != null)
        {
            group.blocksRaycasts = !group.blocksRaycasts;
            Debug.Log($"[W3] CanvasGroup.blocksRaycasts = {group.blocksRaycasts}", group);
        }

        if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            target.gameObject.SetActive(!target.gameObject.activeSelf);
            Debug.Log($"[W3] SetActive = {target.gameObject.activeSelf}", target);
        }

        if (Input.GetKeyDown(KeyCode.Alpha5))
        {
            var g = target.targetGraphic;
            if (g != null)
            {
                g.raycastTarget = !g.raycastTarget;
                Debug.Log($"[W3] raycastTarget = {g.raycastTarget}", g);
            }
        }

        if (Input.GetKeyDown(KeyCode.N))
        {
            var nav = target.navigation;
            nav.mode = nav.mode == Navigation.Mode.None ? Navigation.Mode.Automatic : Navigation.Mode.None;
            target.navigation = nav;
            Debug.Log($"[W3] Navigation = {nav.mode}", target);
        }

        if (Input.GetKeyDown(KeyCode.P))
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Debug.Log($"[W3] currentSelected = {(go != null ? go.name : "null")}");
        }
    }
}
