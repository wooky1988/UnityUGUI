using UnityEngine;
using UnityEngine.UI;


public class EtLabPaint : MonoBehaviour
{
    Graphic graphic;
    Color originColor = Color.white;

    void Awake()
    {
        graphic = GetComponent<Graphic>();
        if (graphic == null)
        {
            Debug.LogError($"Graphic component not found on {name}", this);
            return;
        }
        originColor = graphic.color;
    }

    public void PaintCyan()   => Set(Color.cyan);
    public void PaintYellow() => Set(Color.yellow);
    public void PaintGreen()  => Set(new Color(0.4f, 1f, 0.4f));
    public void Restore()     => Set(originColor);

    void Set(Color color)
    {
        if(graphic == null)
        {
            return;
        }
        graphic.color = color;
    }

}
