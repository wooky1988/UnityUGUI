using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ClickRayVisualizer : MonoBehaviour
{
    public Camera cam;
    public float drawLength = 40f;
    public bool logOnClick = true;

    void Reset() => cam = Camera.main;

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        //Debug.Log($"[ScreenPointToRay] 屏幕点={Input.mousePosition}  ray={ray.origin} {ray.direction}");    

  
        Debug.DrawRay(cam.transform.position, ray.direction * Vector3.Distance(cam.transform.position, ray.origin), Color.yellow);
        Debug.DrawRay(ray.origin, ray.direction * drawLength, Color.green);
        //Debug.DrawRay(cam.transform.position, ray.direction * drawLength, Color.yellow);
        Debug.DrawRay(cam.transform.position, cam.transform.forward * drawLength, Color.red);

        if (logOnClick && Input.GetMouseButtonDown(0))
        {
            float skip = Vector3.Distance(cam.transform.position, ray.origin);
            Debug.Log(
                $"[Visualizer] 像素={Input.mousePosition}  " +
                $"origin(近平面)={ray.origin}  " +
                $"相机位置={cam.transform.position}  " +
                $"相机→origin 距离={skip:F3}（应约等于 Near={cam.nearClipPlane}）  " +
                $"direction={ray.direction}");
        }
    }

    void OnDrawGizmos()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        
        float z = cam.nearClipPlane;
        Vector3 bl = cam.ViewportToWorldPoint(new Vector3(0, 0, z));
        Vector3 br = cam.ViewportToWorldPoint(new Vector3(1, 0, z));
        Vector3 tl = cam.ViewportToWorldPoint(new Vector3(0, 1, z));
        Vector3 tr = cam.ViewportToWorldPoint(new Vector3(1, 1, z));

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(bl, br);
        Gizmos.DrawLine(br, tr);
        Gizmos.DrawLine(tr, tl);
        Gizmos.DrawLine(tl, bl);
    }
    
}
