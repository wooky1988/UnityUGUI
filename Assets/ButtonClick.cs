using UnityEngine;
using UnityEngine.UI;

public class ButtonClick : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(OnClicked);
    }

    void OnClicked()
    {
        Debug.Log("clicked");
    }
}
