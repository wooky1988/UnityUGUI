using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class CanvasClickLogger : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(OnClick);
    }

    void OnClick()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        string mode = canvas != null ? canvas.renderMode.ToString() : "No Canvas";
        string canvasName = canvas != null ? canvas.name : "null";
        Debug.Log($"[CanvasClick] 点击 {name}，所属 Canvas：{canvasName}，模式：{mode}", this);
    }
}