using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TickLogger : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        
    }
    void onEnable()
    {
        Debug.Log(name +"onEnable", this);
    }

    void onDisable()
    {
        Debug.Log(name +"onDisable", this);
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.frameCount % 30 == 0)
            Debug.Log(name + " Update " + Time.frameCount, this);
    }
}
