#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MourneveilPrologueV17Setup
{
    [MenuItem("Tools/Mourneveil/Prologue v1.7/Attach cinematic to _Prologue")]
    public static void Attach()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Mourneveil v1.7", "Exit Play Mode first.", "OK");
            return;
        }
        Mourneveil.MourneveilPrologue prologue =
            Object.FindFirstObjectByType<Mourneveil.MourneveilPrologue>(FindObjectsInactive.Include);
        if (prologue == null)
        {
            EditorUtility.DisplayDialog("Mourneveil v1.7",
                "Open the Crypt_Intro scene first. Its _Prologue object must have MourneveilPrologue.", "OK");
            return;
        }
        GameObject go = prologue.gameObject;
        if (go.GetComponent<Mourneveil.MourneveilAwakeningCinematic>() == null)
            Undo.AddComponent<Mourneveil.MourneveilAwakeningCinematic>(go);
        Selection.activeGameObject = go;
        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorUtility.DisplayDialog("Mourneveil v1.7",
            "Cinematic attached to: " + go.name +
            "\n\nSave the Crypt_Intro scene (Ctrl+S), then enter Play Mode.\n\nHold E or the red on-screen button to open the coffin. SKIP skips only the cinematic.", "OK");
    }
}
#endif
