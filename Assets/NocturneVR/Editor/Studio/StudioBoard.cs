using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.UIElements;
using UnityEditor.UIElements;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;
using V=UnityEngine.UIElements.VisualElement;

namespace NocturneVR.Editor {
    // The same visual tree is used for the EditorWindow and offscreen QA.
    public sealed partial class StudioBoard : IDisposable {
        public readonly V root;
        public TastingGlass glass;
        public Formula draft;
        public int index;
        public bool changed;
        public bool advanced;
        readonly Font font;
        Formula baseline;
        List<Dose> original;
        Dose Selected=>draft.rows[index];
        Liquid L=>Selected.liquid;
        V slots,strip,controls;
        Label count,capacity,notice,live,stats0,stats1,stats2,fraction,status,mlHint;
        TextField title,caption,amount,alcohol,hex;
        ColorField color;
        Button ice,pause,pour,stir,all,advancedButton,swirl,lapse;
        Image image;
        bool series;
        double restartAt=-1;
        bool disposed;
        readonly List<Action> sync=new List<Action>();
        static T Add<T>(V parent,T e,string cls) where T:V {
            foreach(string name in cls.Split(' '))if(name.Length>0)e.AddToClassList(name);
            parent.Add(e);return e;
        }
        static V Box(V parent,string style="")=>Add(parent,new V(),style);
        static Label Text(V parent,string value,string style=""){
            var label=Add(parent,new Label(value),style);label.enableRichText=false;label.pickingMode=PickingMode.Ignore;
            return label;
        }
        void Try(Action action){
            try{action();}catch(ExitGUIException){throw;}catch(Exception e){Message(e.Message);Debug.LogWarning("Nocturne · "+e.Message);}
        }
        Button Act(V parent,string name,string style,Action action,string hint=""){
            var b=Add(parent,new Button(()=>Try(action)){text=name,tooltip=hint},style);
            b.enableRichText=false;return b;
        }
        TextField Input(V parent,string style,int max,Action<string> update){
            var field=Add(parent,new TextField(){maxLength=max,isDelayed=true},style);
            field.RegisterValueChangedCallback(e=>Try(()=>update(e.newValue)));return field;
        }
        public void Message(string msg){if(notice!=null)notice.text=msg;}
        public StudioBoard(V parent,Formula initial=null,int slot=2){
            root=Box(parent,"nocturne");
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(TastingGlass.Home+"Nocturne.uss"));
            var installed=Font.GetOSInstalledFontNames();
            string face=new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","PingFang SC","Noto Sans CJK SC"}.FirstOrDefault(n=>installed.Contains(n));
            if(face!=null)font=Font.CreateDynamicFontFromOSFont(face,24);
            if(font)root.style.unityFont=font;
            var header=Box(root,"row bar");
            var logo=Box(header,"logo");Box(logo,"diamond");Text(logo,"N","gold mid");
            Text(header,"NOCTURNE","brand");Text(header,"调酒实验室","word");
            Box(header,"flex");dirtyLabel=Text(header,"","gold small");
            undoButton=Act(header,"撤销","link spaced",()=>Navigate(-1),"Ctrl+Z");
            redoButton=Act(header,"重做","link",()=>Navigate(1),"Ctrl+Y");
            Act(header,"新建","spaced",NewDraft);
            Act(header,"打开配方","spaced",()=>Library(true));
            Act(header,"保存","spaced",SaveCurrent,"Ctrl+S · 内置配方会另存副本");
            Act(header,"另存配方","spaced",()=>Save(false));
            Act(header,"应用到调酒台","goldBtn spaced apply",Apply,"只修改场景中选中的 Lustre Bar 实例，可撤销");
            var body=Box(root,"row board flex");
            var left=Box(body,"list side");var center=Box(body,"stage flex");var right=Box(body,"props side");
            var section=Box(left,"head row");Text(section,"本杯配方","h2 flex");count=Text(section,"","small");
            slots=Box(left);strip=Box(left,"strip row");
            var limits=Box(left,"row");capacity=Text(limits,"","small flex");vesselButton=Act(limits,"古典杯","link",ChooseGlass);
            Box(left,"rule");var top=Box(left,"row");Text(top,"加入原料","h3 flex");
            Act(top,"全部原料  ›","link",()=>Library(false));
            var shelf=Box(left,"shelf row");
            foreach(string guid in AssetDatabase.FindAssets("t:LiquidProfile",new[]{TastingGlass.Home+"Collection"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).Take(8)){
                var p=AssetDatabase.LoadAssetAtPath<LiquidProfile>(guid);
                var btn=Act(Box(shelf,"tile"),"","mini",()=>AddProfile(p),p.liquid.title);
                Box(btn,"dot").style.backgroundColor=p.liquid.tint;
                Text(btn,p.liquid.title,"shelfText flex");Text(btn,"+","miniPlus");
            }
            var tools=Box(left,"tools row");
            Act(tools,"+ 自定义","link",()=>Insert(new Dose()));
            Box(tools,"flex");Act(tools,"替换原料","link",()=>Library(false,true));
            Box(left,"spacer");
            autoButton=Act(left,"","link",()=>{autoPour=!autoPour;Bind();},"关闭后可以选看其他原料，保留杯中已有的分层和融水。");
            Text(left,"上下移动可换瓶位。支持拖入酒液和配方。","tip");
            var actions=Box(center,"row tasting");
            Act(actions,"配方卡","link",ShowCard);
            Box(actions,"flex");
            Act(actions,"记录 A","link",Freeze,"保留当前画面和配方读数");
            compare=Act(actions,"查看 A","link spaced",Compare,"切换参考图与当前预览");
            compare.SetEnabled(false);
            RegisterKeys();
            title=Input(center,"recipeTitle",24,x=>{draft.title=string.IsNullOrWhiteSpace(x)?"新配方":x;Record();title.SetValueWithoutNotify(draft.title);});
            image=Add(center,new Image(){scaleMode=ScaleMode.ScaleAndCrop},"camera");
            image.RegisterCallback<GeometryChangedEvent>(e=>{
                if(glass==null||e.newRect.height<1)return;
                glass.Fit(e.newRect.width/e.newRect.height);
                image.MarkDirtyRepaint();
            });
            image.tooltip="在杯子上拖动可旋转视角，双击复位";
            image.RegisterCallback<PointerDownEvent>(e=>{
                if(glass==null||viewingStill)return;if(e.clickCount==2){glass.orbit=-.18f;glass.elevation=.102f;glass.Render();}
                image.CapturePointer(e.pointerId);
            });
            image.RegisterCallback<PointerMoveEvent>(e=>{
                if(glass==null||!image.HasPointerCapture(e.pointerId))return;
                glass.orbit=Clamp(glass.orbit-e.deltaPosition.x*.004f,-.68f,.68f);
                glass.elevation=Clamp(glass.elevation+e.deltaPosition.y*.00052f,.058f,.25f);glass.Render();
            });
            image.RegisterCallback<PointerUpEvent>(e=>image.ReleasePointer(e.pointerId));
            var info=Box(center,"viewinfo row");
            live=Text(info,"","gold small flex");ice=Act(info,"冰球","link",ChooseIce);decor=Act(info,"酒饰","link spaced",ChooseFruit);status=Text(info,"","small spaced");
            var modes=Box(Box(center,"row modebar"),"modes row");
            modeGroup=modes;
            pour=Act(modes,"试倒","",()=>Start(false),"杯中先放好其他原料，再倒入选中的这一瓶");
            all=Act(modes,"依次倒入","",()=>Start(true),"从空杯开始，按瓶号依次倒入");
            pause=Act(modes,"暂停","",()=>{if(glass==null)return;if(glass.Running)glass.Pause();else glass.Resume();UpdateLive();});
            stir=Act(modes,"搅拌","",()=>{if(glass!=null)glass.Stir();});
            swirl=Act(modes,"晃杯","",()=>{if(glass==null)return;glass.Swirl();Message(glass.Swirling?"留意杯壁上慢慢滑下的酒滴。":"等酒流落完并结束搅拌后再晃杯。");});
            lapse=Act(modes,"×60","",()=>{if(glass==null)return;glass.ToggleTime();UpdateLive();
                Message(glass.TimeLapse?"静置时以 60 倍速观察融冰和结露，倒酒、搅拌和晃杯保持常速。":"已恢复正常时间。");},"静置时快速观察融冰和结露，不改变手持速度");
            Act(modes,"复位","",()=>{if(glass!=null){Start(false);glass.Pause();UpdateLive();}},"回到试倒前的底液");
            var stats=Box(center,"stats row");
            var cell=Box(stats,"flex");stats0=Text(cell,"","mid num");Text(cell,"配方总量","small mid");
            Box(stats,"divider");cell=Box(stats,"flex");stats1=Text(cell,"","mid num");Text(cell,"预计酒精度","small mid");
            Box(stats,"divider");cell=Box(stats,"flex");stats2=Text(cell,"","mid num");fraction=Text(cell,"","small mid");
            var head=Box(right,"head row");Text(head,"原料属性","h2 flex");
            Act(head,"还原这一瓶","link",Restore);
            var names=Box(right,"row");
            color=Add(names,new ColorField{showAlpha=false,hdr=false,showEyeDropper=false},"swatch");
            color.RegisterValueChangedCallback(e=>SetTint(e.newValue));
            caption=Input(names,"flex spaced",20,x=>{L.title=string.IsNullOrWhiteSpace(x)?"自定义原料":x;Edited(false);});
            hex=Input(names,"hex spaced",7,x=>{
                if(ColorUtility.TryParseHtmlString("#"+x.Trim().TrimStart('#'),out Color c))SetTint(c);
                else{Message("请输入六位十六进制颜色");Bind();}
            });
            caption.name="IngredientName";title.name="RecipeName";hex.name="Hex";
            var values=Box(right,"row");
            var c0=Box(values,"flex");mlHint=Text(c0,"用量 · mL","fieldname");
            amount=Input(c0,"",4,x=>{SetDose(x);});
            var c1=Box(values,"flex spaced");Text(c1,"酒精度 · % vol","fieldname");
            alcohol=Input(c1,"",6,x=>{
                if(float.TryParse(x,out var a)&&!float.IsInfinity(a)&&!float.IsNaN(a)){L.alcohol=Clamp(a,0,100);Edited(false);}
                else Bind();
            });
            alcohol.name="Alcohol";amount.name="DoseMl";controls=Box(right);Box(right,"spacer");
            var opts=Box(right,"row rightFooter");
            advancedButton=Act(opts,"进阶参数","",ToggleAdvanced);
            Act(opts,"另存为原料","spaced",()=>Save(true));
            var foot=Box(root,"footer row");notice=Text(foot,"","flex footmsg");
            Text(foot,"独立预览   /   不占用场景贴图","muted");
            root.RegisterCallback<DragUpdatedEvent>(e=>{if(DragAndDrop.objectReferences.Any(x=>x is LiquidProfile||x is DrinkRecipe)){DragAndDrop.visualMode=DragAndDropVisualMode.Copy;e.StopPropagation();}});
            root.RegisterCallback<DragPerformEvent>(e=>{
                foreach(var asset in DragAndDrop.objectReferences){
                    if(!(asset is DrinkRecipe)&&!(asset is LiquidProfile))continue;
                    DragAndDrop.AcceptDrag();Try(()=>OpenAsset(asset));e.StopPropagation();break;
                }
            });
            var preset=AssetDatabase.LoadAssetAtPath<DrinkRecipe>(TastingGlass.Home+"Collection/绯色落日.asset");
            try{Load(initial??(preset?preset.formula:new Formula{rows={new Dose()}}),slot);}
            catch{Dispose();throw;}
        }
        void ShowSlots(){
            slots.Clear();strip.Clear();
            for(int j=0;j<draft.rows.Count;j++){
                int k=j;var dose=draft.rows[k];
                var row=Box(slots,"row slot"+(k==index?" chosen":""));
                var click=Box(row,"row flex");var bottle=Box(click,"bottle");
                Box(bottle,"cap");Box(bottle,"neck");var body=Box(bottle,"body");
                body.style.backgroundColor=dose.liquid.tint;Text(body,(k+1).ToString("00"),"tag");
                var info=Box(click,"flex");Text(info,dose.liquid.title,"slotname");
                Text(info,dose.ml+" mL  ·  "+dose.liquid.alcohol.ToString("0.#")+"%","small");
                click.RegisterCallback<ClickEvent>(e=>Try(()=>Select(k)));
                if(k==index){
                    if(k>0)Act(row,"上移","link reorder",()=>Move(-1),"与上一瓶交换");
                    if(k+1<draft.rows.Count)Act(row,"下移","link reorder",()=>Move(1),"与下一瓶交换");
                }
                if(draft.rows.Count>1)Act(row,"×","link",()=>Remove(k),"移出本杯");
                var seg=Box(strip);seg.style.width=Length.Percent(100f*dose.ml/draft.Total);seg.style.height=5;seg.style.backgroundColor=dose.liquid.tint;
            }
        }
        void Bind(){
            count.text=draft.rows.Count+" / 4 瓶";capacity.text="剩余容量  "+(draft.Capacity-draft.Total)+" mL";
            title.SetValueWithoutNotify(draft.title);caption.SetValueWithoutNotify(L.title);
            amount.SetValueWithoutNotify(Selected.ml.ToString());alcohol.SetValueWithoutNotify(L.alcohol.ToString("0.##"));
            hex.SetValueWithoutNotify("#"+ColorUtility.ToHtmlStringRGB(L.tint));color.SetValueWithoutNotify(L.tint);
            ice.text=draft.IceName;
            vesselButton.text=Formula.Glasses[draft.vessel]+" ▾";
            autoButton.text=autoPour?"选瓶时试倒  ·  开":"选瓶时试倒  ·  关";
            decor.text=draft.garnish==0?"酒饰 ＋":"酒饰 ✓";
            decor.tooltip=draft.garnish==0?"选择杯沿酒饰":Formula.Station().garnishNames[draft.garnish-1];
            stats0.text=draft.Total+" mL";stats1.text=draft.Alcohol.ToString("0.0")+"% vol";
            stats2.text=(100f*Selected.ml/draft.Total).ToString("0.0")+"%";fraction.text=L.title+"占比";
            ShowSlots();foreach(var f in sync)f();
        }
        void Slider(string name,string hint,float min,float max,Func<float> get,Action<float> set,bool restart,bool absolute=false){
            bool heat=name=="温度";
            var section=Box(controls,"sliderbox");var line=Box(section,"row");
            Text(line,name,"slidertitle");Text(line,hint,"sliderhint flex");
            var value=Text(line,"","value");
            var rail=Box(section,"rail");rail.focusable=true;rail.name=name;
            rail.tooltip="点击或拖动调整，也可用左右方向键微调";
            var track=Box(rail,"track");var fill=Box(track,"fill");var thumb=Box(track,"handle");
            Action refresh=()=>{
                float x=get(),p=100*InverseLerp(min,max,x);
                fill.style.width=Length.Percent(p);thumb.style.left=Length.Percent(p);
                value.text=heat?RoundToInt(x)+" °C":absolute?x.ToString("0.000"):RoundToInt(x*100)+"%";
            };
            sync.Add(refresh);refresh();
            Action<float> adjust=x=>{
                float units=heat?1:absolute?1000:100;
                set(Clamp(Round(x*units)/units,min,max));
                refresh();Record(rail.HasPointerCapture(0)?rail.name:null);UpdateGlass(restart);
            };
            Action<float> pointer=x=>adjust(Lerp(min,max,(x-6)/Max(1,rail.layout.width-12)));
            rail.RegisterCallback<PointerDownEvent>(e=>{mergeKey=null;rail.Focus();rail.CapturePointer(e.pointerId);pointer(e.localPosition.x);e.StopPropagation();});
            rail.RegisterCallback<PointerMoveEvent>(e=>{if(rail.HasPointerCapture(e.pointerId))pointer(e.localPosition.x);});
            rail.RegisterCallback<PointerUpEvent>(e=>rail.ReleasePointer(e.pointerId));
            rail.RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode!=KeyCode.LeftArrow&&e.keyCode!=KeyCode.RightArrow)return;
                adjust(get()+(e.keyCode==KeyCode.LeftArrow?-1:1)*(heat?1:absolute?.001f:.01f));e.StopPropagation();
            });
        }
        public void ToggleAdvanced(){advanced=!advanced;BuildControls();}
        void BuildControls(){
            controls.Clear();sync.Clear();Box(controls,"rule");
            advancedButton.text=advanced?"基础参数":"进阶 · 温度";
            if(advanced){
                Text(controls,"温度与收尾","h3");
                Slider("温度","冷藏 → 温热",0,50,()=>L.temperature,x=>L.temperature=x,true);
                Slider("挂壁","干净 → 挂杯",0,1,()=>L.cling,x=>L.cling=x,true);
                Slider("拉丝","短 → 长",0,1,()=>L.filament,x=>L.filament=x,true);
                Box(controls,"rule");Text(controls,"进阶物性","h3");
                Slider("额外沉降","让糖浆更快沉底",0,1,()=>L.settling,x=>L.settling=x,true);
                Slider("折射率","交界折射",1.30f,1.50f,()=>L.ior,x=>L.ior=x,true,true);
                Slider("自发光","仅酒液内部",0,1,()=>L.glow,x=>L.glow=x,false);
                Text(controls,"20°C 为基准。黏度越高，降温后的减速越明显。","tip");
            }else{
                Text(controls,"外观","h3");
                Slider("颜色浓度","浅淡 → 浓郁",0,2,()=>L.strength,x=>L.strength=x,false);
                Slider("乳浊度","透明 → 浑浊",0,1,()=>L.haze,x=>L.haze=x,true);
                Slider("气泡量","无气泡 → 多气泡",0,1,()=>L.gas,x=>L.gas=x,true);
                Box(controls,"rule");Text(controls,"流动","h3");
                Slider("相对密度","上浮 → 下沉",.8f,1.4f,()=>L.density,x=>L.density=x,true,true);
                Slider("黏稠度","稀 → 稠",0,1,()=>L.viscosity,x=>L.viscosity=x,true);
                Slider("晕开速度","保留纹理 → 散开",0,1,()=>L.spread,x=>L.spread=x,true);
            }
        }
        public void Load(Formula f,int selected=-1){
            f=f.Copy();f.Validate();draft=f;index=selected<0?f.rows.Count-1:Clamp(selected,0,f.rows.Count-1);
            baseline=f.Copy();original=baseline.rows;ResetHistory();
            BuildControls();Bind();Start(false);
            Message("试倒时只倒选中的一瓶，其他原料已在杯里。拖动可转动视角，双击复位。");
        }
        public void Select(int k){
            index=k;Bind();
            LiveView();if(autoPour)Start(false);
            else Message("保留当前杯中状态。点「试倒」可重新倒入所选原料。");
        }
        void RowsChanged(int k){
            index=k;Record();Bind();Start(false);
        }
        public void Move(int step){
            int dst=Clamp(index+step,0,draft.rows.Count-1);
            if(index==dst)return;
            var row=Selected;var restore=original[index];draft.rows.RemoveAt(index);draft.rows.Insert(dst,row);
            original.RemoveAt(index);original.Insert(dst,restore);RowsChanged(dst);
            Message(L.title+" 已移到 "+(index+1).ToString("00")+" 号瓶，属性随原料移动。");
        }
        void Remove(int k){
            if(draft.rows.Count<=1)return;
            draft.rows.RemoveAt(k);original.RemoveAt(k);
            RowsChanged(Clamp(index-(k<index?1:0),0,draft.rows.Count-1));
        }
        public void AddProfile(LiquidProfile p,bool replace=false){
            if(!p||p.liquid==null)throw new ArgumentException("无效原料");
            Insert(new Dose{liquid=p.liquid.Copy(),ml=p.suggestedMl},replace);
        }
        void Insert(Dose next,bool replace=false){
            next.liquid.Validate();
            if(replace){
                next.ml=Selected.ml;draft.rows[index]=next;original[index]=next.Copy();
            }else{
                if(draft.rows.Count>=4){Message("四个瓶位都用上了。选一瓶替换，或先移除一瓶。");return;}
                if(draft.Total>=draft.Capacity){Message("杯子已满，请减少原料用量。");return;}
                if(next.ml>draft.Capacity-draft.Total){Message("只剩 "+(draft.Capacity-draft.Total)+" mL。请先减少用量，或用「自定义」添加。");return;}
                next.ml=Max(next.ml,1);
                draft.rows.Add(next);original.Add(next.Copy());index=draft.rows.Count-1;
            }
            RowsChanged(index);Message("已加入 "+L.title+"，本杯用量 "+Selected.ml+" mL");
        }
        void Restore(){
            var row=original[index].Copy();if(row.ml>draft.Capacity-draft.Total+Selected.ml){Message("还原会超出杯量，请先减少其他原料。");return;}
            draft.rows[index]=row;Edited(true);
        }
        public void SetTint(Color c){c.a=1;L.tint=c;Edited(false);}
        void Edited(bool reset){Record();Bind();UpdateGlass(reset);}
        void UpdateGlass(bool reset){
            if(glass==null)return;
            LiveView();
            if(reset){
                restartAt=EditorApplication.timeSinceStartup+.18;
                Message("参数已更新，停止调整后自动重播。");
            }else if(restartAt<0){glass.Recolour(draft);UpdateLive();Message("预览已更新，另存可保留本次调整。");}
        }
        void UpdateLive(){
            if(glass==null||viewingStill)return;
            bool mixing=glass.Status=="搅拌"||glass.Swirling;
            swirl.EnableInClassList("active",glass.Running&&glass.Swirling);
            lapse.EnableInClassList("active",glass.TimeLapse);
            var b=glass.bar;
            string reading=glass.Status+"  ·  "+RoundToInt(glass.Volume)+" mL";
            if(glass.Volume>.001f)reading+="  ·  "+glass.Temperature.ToString("0.0")+"°C";
            if(glass.Water>.005f)reading+="  ·  融水 "+glass.Water.ToString("0.0")+" mL";
            live.text=reading;
            live.tooltip=draft.vessel!=0?"计入融冰后的杯中读数":"杯壁 "+b.wallC.ToString("0.0")+"°C   ·   结露 "+RoundToInt(100*b.condensation)+"%";
            status.text="杯中 "+glass.Alcohol.ToString("0.0")+"%";
            pause.text=glass.Running?"暂停":"继续";
            pause.EnableInClassList("active",!glass.Running);
            pour.EnableInClassList("active",glass.Running&&!series&&!mixing);
            all.EnableInClassList("active",glass.Running&&series&&!mixing);
            stir.EnableInClassList("active",glass.Running&&glass.Status=="搅拌");
            image.MarkDirtyRepaint();
        }
        public void Start(bool sequential){
            if(EditorApplication.isPlayingOrWillChangePlaymode||disposed)return;
            LiveView();restartAt=-1;series=sequential;
            if(glass==null)glass=new TastingGlass();
            glass.Start(draft,index,sequential);image.image=glass.Image;UpdateLive();
        }
        public void Step(){
            if(glass==null||disposed)return;
            if(restartAt>=0){
                if(EditorApplication.timeSinceStartup<restartAt)return;
                Start(series);Message("已按新参数重新试倒。");
                return; // Start already renders and updates the readouts.
            }
            if(glass.Running){glass.Advance();glass.Render();UpdateLive();}
        }
        public void OpenAsset(Object asset){
            if(asset is LiquidProfile p)AddProfile(p);
            if(asset is DrinkRecipe r&&CanSwitch()){Load(r.formula);source=r;Notify();}
        }
        public void Library(bool recipe,bool replace=false){
            if(root.Q(className:"picker")!=null)return;
            var modal=Box(root,"picker");var picker=Box(modal,"modal");var header=Box(picker,"row head");
            Text(header,recipe?"选择配方":replace?"替换原料 · 保留用量":"选择酒液","h2 flex");
            Act(header,"关闭","link",()=>modal.RemoveFromHierarchy());
            Text(picker,recipe?"按配方名称搜索":"按原料或分类搜索，如「果汁」「基酒」","fieldname");
            var field=Add(picker,new TextField(),"");field.tooltip="按资产名称搜索";
            var scroll=Add(picker,new ScrollView(ScrollViewMode.Vertical),"flex");
            var files=AssetDatabase.FindAssets(recipe?"t:DrinkRecipe":"t:LiquidProfile",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x=>x).ToList();
            Action<string> list=s=>{
                scroll.Clear();
                foreach(var path in files){
                    var asset=AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                    if(!asset)continue;
                    if(asset is DrinkRecipe test){
                        try{test.formula.Copy().Validate();}
                        catch{continue;}
                    }else if(!(asset is LiquidProfile valid)||valid.liquid==null)continue;
                    var name=asset is DrinkRecipe drink?drink.formula.title:((LiquidProfile)asset).liquid.title;
                    if((name+path+(asset is LiquidProfile lp?lp.category:"")).IndexOf(s,StringComparison.OrdinalIgnoreCase)<0)continue;
                    string detail=asset is DrinkRecipe recipeAsset?recipeAsset.formula.Total+" mL     "+recipeAsset.formula.Alcohol.ToString("0.#")+"% vol":((LiquidProfile)asset).category+"    "+((LiquidProfile)asset).liquid.alcohol.ToString("0.#")+"% vol";
                    var item=Box(scroll,"row libraryItem");
                    if(asset is DrinkRecipe){
                        var preview=AssetDatabase.LoadAssetAtPath<Texture2D>(TastingGlass.Home+"Thumbnails/"+AssetDatabase.AssetPathToGUID(path)+".png");
                        if(preview)Add(item,new Image{image=preview,scaleMode=ScaleMode.ScaleToFit},"thumb");
                    }
                    var entry=Act(item,name+"     /     "+detail,"result flex",()=>{
                        modal.RemoveFromHierarchy();
                        if(asset is LiquidProfile liquid)AddProfile(liquid,replace);else OpenAsset(asset);
                    },path);
                    if(asset is LiquidProfile profile)entry.style.borderLeftColor=profile.liquid.tint;
                    else if(asset is DrinkRecipe variant&&variant.formula.rows.Count>0)
                        entry.style.borderLeftColor=variant.formula.rows[0].liquid.tint;
                    entry.style.borderLeftWidth=5;
                }
            };
            field.RegisterValueChangedCallback(e=>list(e.newValue));list("");field.Focus();
        }
        public Object WriteAsset(bool single,string path){
            draft.Validate();
            ScriptableObject asset;
            if(single){
                var p=ScriptableObject.CreateInstance<LiquidProfile>();p.liquid=L.Copy();p.suggestedMl=Selected.ml;asset=p;
            }else{
                var r=ScriptableObject.CreateInstance<DrinkRecipe>();r.formula=draft.Copy();asset=r;
            }
            var file=AssetDatabase.GenerateUniqueAssetPath(path);
            AssetDatabase.CreateAsset(asset,file);AssetDatabase.SaveAssetIfDirty(asset);
            if(!AssetDatabase.Contains(asset)||EditorUtility.IsDirty(asset))throw new InvalidOperationException("未能保存到 "+file);
            if(!single)MarkSaved((DrinkRecipe)asset);
            else original[index]=Selected.Copy();
            Message("已另存到 "+file);return asset;
        }
        void Save(bool single){
            var name=single?L.title:draft.title;
            foreach(char bad in System.IO.Path.GetInvalidFileNameChars())name=name.Replace(bad,'_');
            string path=EditorUtility.SaveFilePanelInProject(single?"另存酒液":"另存配方",name,"asset","请选择保存位置");
            if(string.IsNullOrEmpty(path))return;
            EditorGUIUtility.PingObject(WriteAsset(single,path));
        }
        void Apply(){
            var b=Selection.activeGameObject?Selection.activeGameObject.GetComponentInParent<LocalBar>():null;
            if(!b){Message("请在层级中选中场景里的 Lustre Bar，再点击应用。");return;}
            string summary=string.Join("\n",Enumerable.Range(0,4).Select(i=>(i+1).ToString("00")+"    "+(i<draft.rows.Count?draft.rows[i].liquid.title:"空瓶")));
            if(!EditorUtility.DisplayDialog("应用到 "+b.name,summary+"\n\n更新这座吧台的原料和瓶位，空位将停用。保留现有模拟设置。杯型、冰、酒饰和用量仅用于预览，玩家仍需手动调制。","应用","取消"))return;
            draft.Apply(b);Message("已更新 "+b.name+"。可撤销，保存场景后生效。");
        }
        public void Dispose(){
            if(disposed)return;disposed=true;
            if(image!=null)image.image=null;
            ReleaseStill();
            glass?.Dispose();glass=null;root.RemoveFromHierarchy();
            if(font)Object.DestroyImmediate(font);
        }
    }
}
