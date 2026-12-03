using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class RectTransformDump : MonoBehaviour
{
    public bool autoLog = false;

    RectTransform rt;

    void OnEnable()
    {
        rt = GetComponent<RectTransform>();
    }

    void Update()
    {
        if (autoLog && rt != null) Dump();
    }

    [ContextMenu("Dump RectTransform")]
    public void Dump()
    {
        rt = GetComponent<RectTransform>();
        var parent = rt.parent as RectTransform;
        if (parent == null)
        {
            Debug.Log("No parent RectTransform");
            return;
        }

        Rect pr = parent.rect;

        Vector2 aMin = new Vector2(
            pr.xMin + rt.anchorMin.x * pr.width,
            pr.yMin + rt.anchorMin.y * pr.height);

        Vector2 aMax = new Vector2(
            pr.xMin + rt.anchorMax.x * pr.width,
            pr.yMin + rt.anchorMax.y * pr.height);

        Vector2 aSize = aMax - aMin;

        Vector2 R = aMin + Vector2.Scale(aSize, rt.pivot);
        Vector2 P = R + rt.anchoredPosition;

        Vector2 size = aSize + rt.sizeDelta;

        Vector2 calcMin = rt.anchoredPosition - Vector2.Scale(rt.pivot, rt.sizeDelta);
        Vector2 calcMax = rt.anchoredPosition + Vector2.Scale(Vector2.one - rt.pivot, rt.sizeDelta);

        Debug.Log(
$@"=== {name} ===
parent.rect = {pr}
anchorMin = {rt.anchorMin}, anchorMax = {rt.anchorMax}
anchorMinPoint = {aMin}
anchorMaxPoint = {aMax}
anchorRectSize = {aSize}
pivot = {rt.pivot}
anchorReference R = {R}
anchoredPosition = {rt.anchoredPosition}
pivotPos P = {P}
sizeDelta = {rt.sizeDelta}
actualSize = {size}
rt.rect.size = {rt.rect.size}
offsetMin = {rt.offsetMin}, calcOffsetMin = {calcMin}
offsetMax = {rt.offsetMax}, calcOffsetMax = {calcMax}
Inspector: Left={rt.offsetMin.x}, Bottom={rt.offsetMin.y}, Right={-rt.offsetMax.x}, Top={-rt.offsetMax.y}
");
    }
}
