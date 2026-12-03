using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CopyHierarchyRelativePath
{
    [MenuItem("GameObject/Copy Relative Path", false, 20)]
    static void CopyRelativePath()
    {
        var go = Selection.activeGameObject;
        if (go == null)
            return;

        var path = BuildRelativePath(go);
        GUIUtility.systemCopyBuffer = path;
        Debug.Log("Copied relative path: " + path);
    }

    [MenuItem("GameObject/Copy Relative Path", true)]
    static bool ValidateCopyRelativePath()
    {
        return Selection.activeGameObject != null;
    }

    static string BuildRelativePath(GameObject go)
    {
        var assetPath = GetAssetPathWithoutExtension(go);
        var hierarchyPath = GetHierarchyPath(go.transform);

        if (string.IsNullOrEmpty(assetPath))
            return hierarchyPath;

        return assetPath + "/" + hierarchyPath;
    }

    static string GetAssetPathWithoutExtension(GameObject go)
    {
        var prefabStage = PrefabStageUtility.GetPrefabStage(go);
        string assetPath = prefabStage != null
            ? prefabStage.assetPath
            : go.scene.path;

        if (string.IsNullOrEmpty(assetPath))
            return string.Empty;

        var directory = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        var name = Path.GetFileNameWithoutExtension(assetPath);

        if (string.IsNullOrEmpty(directory))
            return name;

        return directory + "/" + name;
    }

    static string GetHierarchyPath(Transform transform)
    {
        var builder = new StringBuilder(transform.name);
        var current = transform.parent;

        while (current != null)
        {
            builder.Insert(0, current.name + "/");
            current = current.parent;
        }

        return builder.ToString();
    }
}
