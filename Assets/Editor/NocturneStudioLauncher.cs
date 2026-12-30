using System;
using System.IO;
using NocturneVR.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// The Windows shortcut only asks this project's editor to show its existing recipe UI.
[InitializeOnLoad]
internal static class NocturneStudioLauncher
{
    const string Request = "Library/NocturneStudio.open";
    static double nextCheck;

    static NocturneStudioLauncher()
    {
        if (!Application.isBatchMode) EditorApplication.update += CheckRequest;
    }

    static void CheckRequest()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + .5;
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            BuildPipeline.isBuildingPlayer) return;

        try
        {
            if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(Request)).TotalMinutes > 3)
            {
                File.Delete(Request);
                return;
            }
            if (File.ReadAllText(Request) != "open") return;
        }
        catch (IOException) { return; } // The launcher is still writing.

        try
        {
            bool existing = EditorWindow.HasOpenInstances<NocturneStudio>();
            NocturneStudio.Open();
            var window = EditorWindow.GetWindow<NocturneStudio>();
            if (!existing)
            {
                Rect editor = EditorGUIUtility.GetMainWindowPosition();
                var size = new Vector2(Mathf.Clamp(editor.width - 48, window.minSize.x, 1536),
                                       Mathf.Clamp(editor.height - 96, window.minSize.y, 928));
                window.position = new Rect(editor.center - size * .5f, size);
            }
            window.Focus();
            window.Repaint();
            Debug.Log($"Nocturne Studio {(existing ? "focused" : "opened")} window {window.GetInstanceID()}, " +
                      $"preview {window.rootVisualElement.Q<Image>()?.image != null}, size {window.position.size}");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            File.WriteAllText(Request, "failed");
            return;
        }
        File.Delete(Request);
    }
}
