using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UdonSharpEditor;
using VRC.SDKBase.Editor.BuildPipeline;
using Object = UnityEngine.Object;

namespace NocturneVR.Editor {
    // One copy per additional authoring slot, never per pour or player.
    // The SDK serializes these assets just like the first station's originals.
    [InitializeOnLoad]
    public static class StationResources {
        const string Folder = "Assets/NocturneVR/Data/StationBuffers";

        static StationResources() {
            EditorSceneManager.sceneSaving += (scene, path) => {
                if (!EditorSceneManager.IsPreviewScene(scene)) Prepare();
            };
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingEditMode) Prepare();
            };
        }

        [MenuItem("Nocturne/检查吧台独立贴图")]
        public static void Prepare() {
            if (EditorApplication.isPlaying || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
            var used = new HashSet<Object>();
            for (int i = 0; i < SceneManager.sceneCount; i++) {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var bar in root.GetComponentsInChildren<LocalBar>(true))
                        Isolate(bar, used);
            }
        }

        static void Isolate(LocalBar bar, HashSet<Object> used) {
            var original = new List<Object> { bar.transport, bar.waveStep };
            if (bar.basin != null) original.AddRange(bar.basin);
            if (bar.waveBuffers != null) original.AddRange(bar.waveBuffers);
            if (!original.Exists(x => x && used.Contains(x))) {
                foreach (var item in original) if (item) used.Add(item);
                return;
            }

            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(bar);
            if (!backing) throw new InvalidOperationException("请先编译 UdonSharp 再检查调酒台");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/NocturneVR/Data", "StationBuffers");
            bar.transport = Unique(bar.transport, used);
            bar.waveStep = Unique(bar.waveStep, used);
            if (bar.basin != null) bar.basin = Array.ConvertAll(bar.basin, t => Unique(t, used));
            if (bar.waveBuffers != null) bar.waveBuffers = Array.ConvertAll(bar.waveBuffers, t => Unique(t, used));
            UdonSharpEditorUtility.CopyProxyToUdon(bar);
            foreach (Object o in new Object[]{bar, backing}) {
                EditorUtility.SetDirty(o);
                PrefabUtility.RecordPrefabInstancePropertyModifications(o);
            }
            EditorSceneManager.MarkSceneDirty(bar.gameObject.scene);
        }

        static T Unique<T>(T item, HashSet<Object> used) where T : Object {
            if (!item || used.Add(item)) return item;
            string path = AssetDatabase.GetAssetPath(item);
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("请保存共享的模拟资源 " + item.name);
            var stem = System.IO.Path.GetFileNameWithoutExtension(path);
            if (path.StartsWith(Folder + "/", StringComparison.Ordinal)) stem = stem.Split('~')[0];
            else stem += "-" + AssetDatabase.AssetPathToGUID(path);
            for (int n = 2; ; n++) {
                var dst = Folder + "/" + stem + "~" + n + System.IO.Path.GetExtension(path);
                if (!AssetDatabase.LoadMainAssetAtPath(dst) && !AssetDatabase.CopyAsset(path, dst))
                    throw new InvalidOperationException("无法复制模拟资源 " + path);
                var copy = AssetDatabase.LoadAssetAtPath<T>(dst);
                if (!copy) throw new InvalidOperationException("模拟资源无效 " + dst);
                if (used.Add(copy)) return copy;
            }
        }

        internal static IEnumerable<RenderTexture> ExtraGrids() {
            if (!AssetDatabase.IsValidFolder(Folder)) yield break;
            foreach (var id in AssetDatabase.FindAssets("t:RenderTexture", new[]{ Folder })) {
                var path = AssetDatabase.GUIDToAssetPath(id);
                if (System.IO.Path.GetFileName(path).StartsWith("Grid", StringComparison.Ordinal))
                    yield return AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            }
        }
    }

    public sealed class StationBuildCheck : IVRCSDKBuildRequestedCallback {
        public int callbackOrder => -10;
        public bool OnBuildRequested(VRCSDKRequestedBuildType type) {
            if (type == VRCSDKRequestedBuildType.Scene) StationResources.Prepare();
            return true;
        }
    }
}
