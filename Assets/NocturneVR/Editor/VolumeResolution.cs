using UnityEditor;
using UnityEngine;

namespace NocturneVR.Editor {
    // Preserve all station references when changing quality.
    public static class VolumeResolution {
        const string Menu="Nocturne/Volume/";
        const string Root="Assets/NocturneVR/Data/Grid";

        [MenuItem(Menu+"64³  ·  轻量   12 MiB")]
        static void Low(){ Apply(64); }
        [MenuItem(Menu+"96³  ·  精细   40.5 MiB")]
        static void Mid(){ Apply(96); }
        [MenuItem(Menu+"128³  ·  特写   96 MiB")]
        static void High(){ Apply(128); }

        static bool Selected(int n) {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return false;
            for(int i=0;i<6;i++) {
                var tex=AssetDatabase.LoadAssetAtPath<RenderTexture>(Root+i+".renderTexture");
                if(!tex || tex.width!=8*n || tex.height!=n*n/8) return false;
            }
            return true;
        }

        [MenuItem(Menu+"64³  ·  轻量   12 MiB",true)]
        static bool CanLow(){UnityEditor.Menu.SetChecked(Menu+"64³  ·  轻量   12 MiB",Selected(64)); return !EditorApplication.isPlayingOrWillChangePlaymode;}
        [MenuItem(Menu+"96³  ·  精细   40.5 MiB",true)]
        static bool CanMid(){UnityEditor.Menu.SetChecked(Menu+"96³  ·  精细   40.5 MiB",Selected(96)); return !EditorApplication.isPlayingOrWillChangePlaymode;}
        [MenuItem(Menu+"128³  ·  特写   96 MiB",true)]
        static bool CanHigh(){UnityEditor.Menu.SetChecked(Menu+"128³  ·  特写   96 MiB",Selected(128)); return !EditorApplication.isPlayingOrWillChangePlaymode;}

        public static void Apply(int n) {
            if(EditorApplication.isPlayingOrWillChangePlaymode || (n!=64 && n!=96 && n!=128)) return;
            var grids=new RenderTexture[6];
            for(int i=0;i<grids.Length;i++){
                grids[i]=AssetDatabase.LoadAssetAtPath<RenderTexture>(Root+i+".renderTexture");
                if(!grids[i]) throw new System.InvalidOperationException("未找到模拟贴图 "+Root+i+".renderTexture");
            }
            var all=new System.Collections.Generic.List<RenderTexture>(grids);
            all.AddRange(StationResources.ExtraGrids());
            Undo.RecordObjects(all.ToArray(),"Nocturne Volume "+n);
            foreach(var rt in all){
                rt.Release();
                rt.width=n*8;
                rt.height=n*n/8;
                EditorUtility.SetDirty(rt);
                AssetDatabase.SaveAssetIfDirty(rt);
            }
            if(!Selected(n))throw new System.InvalidOperationException("调酒台贴图尺寸不一致，请重新导入模拟贴图。");
            Debug.Log("Nocturne · 三维酒液已设为 "+n+"³，下一次播放时生效。");
        }
    }
}
