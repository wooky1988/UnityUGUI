using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ClickPickByPhysics : MonoBehaviour
{
    public Camera cam;
    public LayerMask mask = ~0;

    void Reset() => cam = Camera.main;

    void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, cam.farClipPlane, mask);
        
        if(hitSomething)
        {
            Debug.Log($"[Physics.Raycast] 命中 {hit.collider.name}  点={hit.point}  距离={hit.distance:F3}");
            var r = hit.collider.GetComponent<Renderer>();
            if(r != null)
            {
                r.material.color = Color.green;
            }
        }
        else
        {
            Debug.Log("[Physics.Raycast] 未命中（没有 Collider，或在 near 之前，或被 Mask 排除）");
        }
    }
}
