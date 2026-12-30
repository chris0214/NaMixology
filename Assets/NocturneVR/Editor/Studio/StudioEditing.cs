using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace NocturneVR.Editor {
    public sealed partial class StudioBoard {
        sealed class Entry {
            public Formula value,original;
            public int slot;
        }
        readonly List<Entry> history=new List<Entry>();
        int cursor;
        string saved,mergeKey;
        Button undoButton,redoButton,vesselButton,decor,autoButton;
        Label dirtyLabel;
        bool autoPour=true;
        public DrinkRecipe source {get;private set;}
        internal Action onChange;

        Entry Capture()=>new Entry{value=draft.Copy(),original=baseline.Copy(),slot=index};
        void Notify(){
            dirtyLabel.text=changed?"未保存":"";
            undoButton.SetEnabled(cursor>0);
            redoButton.SetEnabled(cursor+1<history.Count);
            onChange?.Invoke();
        }
        void ResetHistory(){
            source=null;
            mergeKey=null;
            saved=JsonUtility.ToJson(draft);
            history.Clear();
            cursor=0;
            history.Add(Capture());
            changed=false;
            Notify();
        }
        internal void ResumeDraft(DrinkRecipe file,bool dirty){
            source=file;
            if(dirty)saved=null;
            changed=dirty;
            Notify();
        }
        void Record(string drag=null){
            string json=JsonUtility.ToJson(draft);
            if(json==JsonUtility.ToJson(history[cursor].value))return;
            if(cursor+1<history.Count)history.RemoveRange(cursor+1,history.Count-cursor-1);
            if(drag!=null&&mergeKey==drag)history[cursor]=Capture();
            else{
                history.Add(Capture());
                if(history.Count>65)history.RemoveAt(0);
                cursor=history.Count-1;
            }
            mergeKey=drag;
            changed=json!=saved;
            Notify();
        }
        internal void Navigate(int delta){
            int next=cursor+delta;
            if(next<0||next>=history.Count)return;
            var e=history[next];
            cursor=next;
            draft=e.value.Copy();
            baseline=e.original.Copy();
            original=baseline.rows;
            index=e.slot;
            mergeKey=null;
            changed=JsonUtility.ToJson(draft)!=saved;
            Notify();
            Bind();
            Start(false);
            Message(delta<0?"已撤销":"已重做");
        }
        void RegisterKeys(){
            root.focusable=true;
            root.RegisterCallback<KeyDownEvent>(e=>{
                if(!e.actionKey||root.Q(className:"picker")!=null)return;
                if(e.keyCode==KeyCode.S){
                    root.Focus();
                    Try(SaveCurrent);
                }else{
                    var target=e.target as VisualElement;
                    if(target is TextField||target?.GetFirstAncestorOfType<TextField>()!=null)return;
                    if(e.keyCode!=KeyCode.Z&&e.keyCode!=KeyCode.Y)return;
                    Try(()=>Navigate(e.keyCode==KeyCode.Y||e.shiftKey?1:-1));
                }
                e.PreventDefault();
                e.StopImmediatePropagation();
            });
        }
        bool CanSwitch()=>!changed||EditorUtility.DisplayDialog("未保存的配方",
            "放弃「"+draft.title+"」的修改并继续？","放弃修改","返回编辑");
        void NewDraft(){
            if(!CanSwitch())return;
            Load(new Formula{rows={new Dose()}},0);
            title.Focus();
            title.SelectAll();
        }
        void MarkSaved(DrinkRecipe asset){
            source=asset;
            saved=JsonUtility.ToJson(draft);
            baseline=draft.Copy();
            original=baseline.rows;
            history[cursor]=Capture();
            changed=false;
            Notify();
        }
        internal void SaveCurrent(){
            string path=source?AssetDatabase.GetAssetPath(source):null;
            if(!source||string.IsNullOrEmpty(path)||path.StartsWith(TastingGlass.Home+"Collection/",StringComparison.OrdinalIgnoreCase)){
                Save(false);
                return;
            }
            draft.Validate();
            if(!AssetDatabase.IsOpenForEdit(source)||new FileInfo(path).IsReadOnly)
                throw new IOException("文件只读，请另存配方。");
            if(!EditorUtility.DisplayDialog("保存配方","将更新文件\n"+path,"保存","取消"))return;
            Undo.RecordObject(source,"保存调酒配方");
            source.formula=draft.Copy();
            EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssetIfDirty(source);
            if(EditorUtility.IsDirty(source))throw new IOException("保存失败，请另存配方。");
            MarkSaved(source);
            Message("已保存到 "+path);
        }
        internal void SetDose(string x){
            int limit=draft.Capacity-draft.Total+Selected.ml;
            if(!int.TryParse(x,out int m)||m<1||m>limit){
                Bind();
                Message("这瓶可用 1–"+limit+" mL，已保留原用量。");
                return;
            }
            Selected.ml=m;
            Edited(true);
        }
        void Pick(string heading,int count,Func<int,string> label,Action<int> choose){
            var modal=Box(root,"picker");
            var sheet=Box(modal,"modal");
            var top=Box(sheet,"row head");
            Text(top,heading,"h2 flex");
            Act(top,"关闭","link",()=>modal.RemoveFromHierarchy());
            var scroll=Add(sheet,new ScrollView(ScrollViewMode.Vertical),"flex");
            for(int i=0;i<count;i++){
                int k=i;
                Act(scroll,label(k),"result",()=>{
                    modal.RemoveFromHierarchy();
                    choose(k);
                });
            }
        }
        Button compare;
        VisualElement modeGroup;
        RenderTexture still;
        bool viewingStill;
        string reference;
        void ReleaseStill(){
            if(!still)return;
            still.Release();
            UnityEngine.Object.DestroyImmediate(still);
            still=null;
        }
        internal void Freeze(){
            if(viewingStill)LiveView();
            ReleaseStill();
            var rt=glass.Image;
            still=new RenderTexture(rt.width,rt.height,0,RenderTextureFormat.ARGB32){hideFlags=HideFlags.HideAndDontSave};
            var previous=RenderTexture.active;
            try{Graphics.Blit(rt,still);}finally{RenderTexture.active=previous;}
            reference=$"A · {draft.title}   {glass.Volume:0.#} mL   {glass.Alcohol:0.0}% vol";
            compare.SetEnabled(true);
            Message("已记录 A。修改配方后可随时切换对照，关闭窗口后清除。");
        }
        internal void Compare(){
            if(viewingStill){LiveView();return;}
            if(!still)return;
            viewingStill=true;
            image.image=still;
            compare.text="返回 B";
            live.text=reference;
            status.text="参考图";
            modeGroup.SetEnabled(false);
            Message("正在查看 A 的静帧。左右面板仍显示当前配方 B。");
        }
        void LiveView(){
            if(!viewingStill)return;
            viewingStill=false;
            image.image=glass.Image;
            compare.text="查看 A";
            modeGroup.SetEnabled(true);
            UpdateLive();
            Message("当前配方 B");
        }
        internal string Card(bool includeNotes=true){
            var f=draft;
            string body=$"{f.title}    {f.Total} mL    {f.Alcohol:0.0}% vol\n{Formula.Glasses[f.vessel]} · {f.IceName}\n";
            for(int i=0;i<f.rows.Count;i++){
                var row=f.rows[i];
                body+=$"\n{i+1}. {row.liquid.title}  {row.ml} mL";
            }
            if(f.garnish>0)body+="\n杯沿 · "+Formula.Station().garnishNames[f.garnish-1];
            if(includeNotes&&!string.IsNullOrWhiteSpace(f.notes))body+="\n\n"+f.notes;
            return body;
        }
        void ShowCard(){
            LiveView();
            var modal=Box(root,"picker");
            var sheet=Box(modal,"modal");
            var head=Box(sheet,"row head");
            Text(head,"配方卡","h2 flex");
            Act(head,"关闭","link",()=>modal.RemoveFromHierarchy());
            Text(sheet,Card(false),"cardCopy");
            Text(sheet,"制作说明 · 手动步骤不会改变试倒顺序","small");
            var notes=Add(sheet,new TextField{multiline=true,maxLength=180},"flex");
            notes.SetValueWithoutNotify(draft.notes??"");
            notes.RegisterValueChangedCallback(e=>{
                draft.notes=e.newValue;Record("notes");
            });
            Act(sheet,"复制配方卡","result",()=>{EditorGUIUtility.systemCopyBuffer=Card();modal.RemoveFromHierarchy();Message("配方卡已复制。");});
        }
        void ChooseGlass(){
            Pick("选择杯型  ·  当前可用容量",4,i=>{
                var f=draft.Copy();f.vessel=i;
                return Formula.Glasses[i]+"     "+f.Capacity+" mL";
            },i=>Serve(i,draft.ice?draft.iceForm+1:0,draft.garnish));
        }
        void ChooseIce(){
            string[] types={"无冰",draft.vessel==0?"大冰球":"小冰球","方冰","碎冰"};
            Pick("选择冰型  ·  一份",4,i=>types[i],i=>Serve(draft.vessel,i,draft.garnish));
        }
        void ChooseFruit(){
            var names=Formula.Station().garnishNames;
            Pick("杯沿酒饰",57,i=>i==0?"无酒饰":names[i-1],i=>Serve(draft.vessel,draft.ice?draft.iceForm+1:0,i));
        }
        internal void Serve(int vessel,int iceType,int garnish){
            var f=draft.Copy();
            f.vessel=vessel;f.ice=iceType>0;f.iceForm=Math.Max(0,iceType-1);f.garnish=garnish;
            if(f.Total>f.Capacity){
                Message("所选组合最多 "+f.Capacity+" mL，请先减少 "+(f.Total-f.Capacity)+" mL。");
                return;
            }
            f.Validate();
            var previous=draft;
            draft=f;
            try{Start(series);}
            catch{draft=previous;Start(series);throw;}
            Record();
            Bind();
            Message(Formula.Glasses[vessel]+"  ·  "+draft.IceName+"  ·  "+(garnish>0?decor.tooltip:"无酒饰"));
        }
    }
}
