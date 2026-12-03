using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class CanvasRenderModeTestSetup
{
    [MenuItem("Tools/Canvas Render Mode Test/Setup Scene")]
    public static void SetupScene()
    {
        // 1. 相机
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetPositionAndRotation(new Vector3(0, 1, -10), Quaternion.identity);
            cam = camGo.GetComponent<Camera>();
            Undo.RegisterCreatedObjectUndo(camGo, "Create Camera");
        }

        // 2. 遮挡物 & 远处参照
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Cube_Blocker";
        cube.transform.position = new Vector3(0, 1, 0);
        Undo.RegisterCreatedObjectUndo(cube, "Create Cube");

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Sphere_Far";
        sphere.transform.position = new Vector3(0, 1, 8);
        Undo.RegisterCreatedObjectUndo(sphere, "Create Sphere");

        // 3. EventSystem（兼容新旧 Input System）
        if (Object.FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
        }

        // 4. Overlay Canvas
        var overlayGo = CreateCanvasObject("Canvas_Overlay");
        var overlayCanvas = overlayGo.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CreateButton(overlayGo.transform, "Btn_Overlay", new Color(1f, 0f, 0f, 0.7f), new Vector2(0, 120));

        // 5. Screen Space - Camera Canvas
        var camCanvasGo = CreateCanvasObject("Canvas_Camera");
        var camCanvas = camCanvasGo.GetComponent<Canvas>();
        camCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        camCanvas.worldCamera = cam;
        camCanvas.planeDistance = 1f;   // 验证遮挡时改成 15 试试
        CreateButton(camCanvasGo.transform, "Btn_Camera", new Color(0f, 1f, 0f, 0.7f), new Vector2(0, -120));

        // 6. World Space Canvas
        var worldGo = CreateCanvasObject("Canvas_World");
        var worldCanvas = worldGo.GetComponent<Canvas>();
        worldCanvas.renderMode = RenderMode.WorldSpace;
        worldCanvas.worldCamera = cam;  // Event Camera
        var rt = worldGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(400, 300);
        worldGo.transform.position = new Vector3(2.5f, 1f, 0f);
        worldGo.transform.localScale = Vector3.one * 0.01f;
        var scaler = worldGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        CreateButton(worldGo.transform, "Btn_World", new Color(0f, 0.5f, 1f, 0.7f), Vector2.zero);

        Undo.RegisterCreatedObjectUndo(overlayGo, "Create Overlay Canvas");
        Undo.RegisterCreatedObjectUndo(camCanvasGo, "Create Camera Canvas");
        Undo.RegisterCreatedObjectUndo(worldGo, "Create World Canvas");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CanvasTest] 搭建完成，按 Play 开始验证。");
    }

    static GameObject CreateCanvasObject(string name)
    {
        return new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
    }

    static void CreateButton(Transform parent, string name, Color color, Vector2 anchoredPos)
    {
        var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(parent, false);
        var rt = btnGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200, 80);
        rt.anchoredPosition = anchoredPos;
        btnGo.GetComponent<Image>().color = color;
        btnGo.AddComponent<CanvasClickLogger>();
        Undo.RegisterCreatedObjectUndo(btnGo, "Create Button");
    }
}