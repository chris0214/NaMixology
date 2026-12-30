using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UdonSharpEditor;

namespace NocturneVR.Editor {
    [Serializable]
    public sealed class Dose {
        public Liquid liquid=new Liquid();
        public int ml=25;
        public Dose Copy(){return new Dose{liquid=liquid.Copy(),ml=ml};}
    }
    [Serializable]
    public sealed class Formula {
        public string title="新配方";
        public string notes="";
        public bool ice;
        // Zero values keep older recipes on the rocks glass with their original sphere.
        public int vessel, iceForm, garnish;
        public int Slot=>vessel==0?6:vessel+11;
        public static readonly string[] Glasses={"古典杯","高球杯","马天尼杯","碟形杯"};
        public string IceName=>!ice?"无冰":iceForm==1?"方冰":iceForm==2?"碎冰":vessel==0?"大冰球":"小冰球";
        public int IceSlot=>iceForm==1?24:iceForm==2?28:vessel==0?8:15;
        public static LocalBar Station(){
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(TastingGlass.Root+"Lustre Bar.prefab");
            if(!prefab)throw new InvalidOperationException("缺少 Lustre Bar 预制体");
            return prefab.GetComponentInChildren<LocalBar>(true);
        }
        public List<Dose> rows=new List<Dose>();
        public int Capacity {
            get {
                float brim=vessel==0?312:Station().wareSize[vessel+3].w;
                float reserved=!ice?0:iceForm==1?15.2f:iceForm==2?7.2f:vessel==0?61:14.4f;
                return Mathf.FloorToInt(brim-reserved);
            }
        }
        public int Total {get{int v=0;foreach(var d in rows)v+=d.ml;return v;}}
        public float Alcohol {get{float v=0;foreach(var d in rows)v+=d.ml*d.liquid.alcohol;return v/Mathf.Max(1,Total);}}
        public Formula Copy(){
            var f=new Formula{title=title,notes=notes,ice=ice,vessel=vessel,iceForm=iceForm,garnish=garnish};
            foreach(var d in rows)f.rows.Add(d.Copy());
            return f;
        }
        public void Validate(){
            if(vessel<0||vessel>3||iceForm<0||iceForm>2||garnish<0||garnish>56)throw new ArgumentException("杯型、冰型或酒饰编号无效");
            if(rows==null||rows.Count<1||rows.Count>4)throw new ArgumentException("每杯可选 1 到 4 种原料");
            foreach(var d in rows){
                if(d==null||d.liquid==null||d.ml<1||d.ml>Capacity)throw new ArgumentException("请检查用量");
                d.liquid.Validate();
            }
            if(Total>Capacity)throw new ArgumentException("本杯容量 "+Capacity+" mL，请减少用量");
        }
        public void Pack(LocalBar b,bool preview=true){
            Validate();
            if(preview)b.chilling=true;
            foreach(var rr in b.items[6].GetComponentsInChildren<Renderer>(true))
                if(rr.sharedMaterial && rr.sharedMaterial.shader.name=="NocturneVR/Crystal"){b.outerGlass=rr;break;}
            b.hasFinish=b.studioMode=true;
            if(preview)b.velvetMenu=b.useVolume=true;
            if(preview)b.creamScatter=b.syrupSink=b.carbonation=1;
            b.dyes=new Vector4[4];b.ingredientNames=new string[4];
            for(int i=0;i<4;i++){
                bool used=i<rows.Count;
                var l=used?rows[i].liquid:new Liquid();
                b.ingredientNames[i]=used?l.title:"空瓶";b.recipeMl[i]=used?rows[i].ml:0;
                b.dyes[i]=l.Absorption();b.density[i]=l.density;
                b.alcohol[i]=l.alcohol;b.body[i]=l.viscosity;
                b.haze[i]=l.haze;b.gas[i]=l.gas;b.settling[i]=l.settling;
                b.degrees[i]=l.temperature;b.coating[i]=l.cling;b.drawLength[i]=l.filament;
                b.indexIOR[i]=l.ior;b.glow[i]=l.glow;
                // Map the artist's control to a nonlinear mixing rate.
                b.spread[i]=.08f+110*l.spread*l.spread*l.spread;
            }
        }
        public void Apply(LocalBar bar){
            Validate();
            if(EditorApplication.isPlayingOrWillChangePlaymode||!bar||EditorUtility.IsPersistent(bar)||!bar.gameObject.scene.IsValid()||
                EditorSceneManager.IsPreviewScene(bar.gameObject.scene)||PrefabStageUtility.GetCurrentPrefabStage()!=null)
                throw new InvalidOperationException("请在编辑模式选中场景里的 Lustre Bar");
            if(!bar.fizzRenderer||bar.items==null||bar.items.Length<12||!bar.transport||bar.basin==null||bar.basin.Length!=6)
                throw new InvalidOperationException("请选择完整的 Lustre Bar 实例，原 Demo 缺少气泡组件");
            foreach(var a in bar.basin)if(!a||a.width!=1024||a.height!=2048)
                throw new InvalidOperationException("请先在 Nocturne → Volume 选 128³");
            var udon=UdonSharpEditorUtility.GetBackingUdonBehaviour(bar);
            if(!udon)throw new InvalidOperationException("请先完成 UdonSharp 编译");
            Undo.IncrementCurrentGroup();
            var group=Undo.GetCurrentGroup();
            try{
                Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[]{bar,udon},"Nocturne 绑定酒液");
                Pack(bar,false);
                bar.studioLabels=new Renderer[4];bar.studioColors=new Color[4];
                for(int i=0;i<4;i++){
                    var go=bar.items[i].gameObject;
                    foreach(var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                        if(mr.name=="Oris_Label"){bar.studioLabels[i]=mr;break;}
                    bar.studioColors[i]=i<rows.Count?rows[i].liquid.tint:new Color(.18f,.18f,.18f);
                    Undo.RecordObject(go,"Nocturne 更新瓶名");
                    go.name="0"+(i+1)+" "+bar.ingredientNames[i];
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                    var pickup=go.GetComponent<VRC.SDKBase.VRC_Pickup>();
                    if(pickup){
                        Undo.RecordObject(pickup,"Nocturne 更新拾取提示");
                        pickup.InteractionText=go.name;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(pickup);
                    }
                }
                UdonSharpEditorUtility.CopyProxyToUdon(bar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bar);
                PrefabUtility.RecordPrefabInstancePropertyModifications(udon);
                EditorUtility.SetDirty(bar);EditorUtility.SetDirty(udon);EditorSceneManager.MarkSceneDirty(bar.gameObject.scene);
                Undo.CollapseUndoOperations(group);
            }catch{Undo.RevertAllDownToGroup(group);throw;}
        }
    }
    // A recipe is a snapshot, so changing a shelf preset cannot rewrite an existing drink.
    [CreateAssetMenu(fileName="Recipe",menuName="Nocturne/配方")]
    public sealed class DrinkRecipe : ScriptableObject {
        public Formula formula=new Formula();
    }
}
