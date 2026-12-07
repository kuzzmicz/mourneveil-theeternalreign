#if UNITY_EDITOR
using Mourneveil;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MourneveilMemoryVisionsV173Setup
{
    [MenuItem("Tools/Mourneveil/Prologue v1.7.3/Attach memory visions to _Prologue")]
    private static void Install()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Mourneveil", "Exit Play Mode first.", "OK");
            return;
        }

        MourneveilPrologue[] scripts = Object.FindObjectsByType<MourneveilPrologue>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (scripts.Length != 1)
        {
            EditorUtility.DisplayDialog("Mourneveil",
                "Open Crypt_Intro. Expected exactly one MourneveilPrologue in this scene, found: " + scripts.Length,
                "OK");
            return;
        }

        GameObject target = scripts[0].gameObject;
        if (target.GetComponent<MourneveilMemoryVisions>() == null)
            Undo.AddComponent<MourneveilMemoryVisions>(target);
        EditorUtility.SetDirty(target);
        EditorSceneManager.MarkSceneDirty(target.scene);
        Selection.activeGameObject = target;
        EditorUtility.DisplayDialog("Mourneveil",
            "Memory Visions attached to " + target.name + ".\n" +
            "Save the scene with Ctrl+S. Art is loaded automatically from Resources.", "OK");
    }
}
#endif
