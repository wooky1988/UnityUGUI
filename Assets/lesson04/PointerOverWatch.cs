using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class PointerOverWatch : MonoBehaviour
{
    void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        bool over = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        Debug.Log($"[IsPointerOverGameObject] {over}  (true ≠ 一定在 UI 上，只说明 EventSystem 命中了某目标）"); 
    }
}
