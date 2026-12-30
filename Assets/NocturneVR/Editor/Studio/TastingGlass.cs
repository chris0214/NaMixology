using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace NocturneVR.Editor {
    // The scene, materials, solver and all six atlas textures belong to this window.
    public sealed class TastingGlass : IDisposable {
        public const string Root="Assets/NocturneVR/";
        public const string Home=Root+"Editor/Studio/";
        readonly List<Object> owned=new List<Object>();
        Scene scene;
        Renderer[] renderers;
        Camera cam;
        public LocalBar bar {get;private set;}
        public RenderTexture Image {get;private set;}
        public bool Running{get;private set;}
        public int Tick{get;private set;}
        public string Status{get;private set;}
        public float orbit=-.18f,elevation=.102f;
        Formula current;
        int slot=6;
        float usable;
        float rim=.092f, distance=.236f;
        public float Volume=>bar.CupVolume(slot);
        public float Water=>bar.CupWater(slot);
        public float Temperature=>bar.CupTemperature(slot);
        public float Alcohol=>Vector4.Dot(bar.alcohol,bar.ReadAmount(slot))/Max(.001f,Volume);
        public int Decoration {get;private set;}=-1;
        int pouring,stirFrame=-1,swirl=-1;
        Vector3 cupHome;
        public bool Swirling=>swirl>=0;
        float left,wait;
        public bool TimeLapse {get;private set;}
        public void ToggleTime(){
            TimeLapse=!TimeLapse;
            wait=0;Running=true;
        }
        bool series;
        UnityEngine.Random.State seed;
        const float dt=1f/30;
        T Own<T>(T asset) where T:Object {asset.hideFlags=HideFlags.HideAndDontSave;owned.Add(asset);return asset;}
        GameObject Spawn(string file){
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(file);
            if(!p)throw new InvalidOperationException("缺少预览资源 "+file);
            return (GameObject)PrefabUtility.InstantiatePrefab(p,scene);
        }
        public TastingGlass(){
            var active=RenderTexture.active;
            var random=UnityEngine.Random.state;
            try{
                scene=EditorSceneManager.NewPreviewScene();
                var room=Spawn(Home+"Tasting Room.prefab");
                cam=room.GetComponentInChildren<Camera>(true);
                cam.enabled=false;cam.scene=scene;cam.allowHDR=false;
                var station=Spawn(Root+"Lustre Bar.prefab");
                station.transform.SetPositionAndRotation(Vector3.up*.95f,Quaternion.identity);
                bar=station.GetComponentInChildren<LocalBar>(true);
                renderers=station.GetComponentsInChildren<Renderer>(true);
                foreach(var rr in renderers){
                    if(!rr.sharedMaterial)continue;
                    var m=Own(new Material(rr.sharedMaterial));rr.sharedMaterial=m;
                    if(m.shader.name=="NocturneVR/Crystal"){
                        m.SetFloat("_Cut",.38f);m.SetFloat("_Refraction",.59f);
                        m.SetFloat("_Reflection",.71f);m.SetFloat("_RearCut",.38f);
                    }
                }
                foreach(var rr in room.GetComponentsInChildren<Renderer>(true)){
                    rr.sharedMaterial=Own(new Material(rr.sharedMaterial));
                    rr.sharedMaterial.SetFloat("_Power",rr.name=="Counter"?.38f:.62f);
                }
                bar.transport=Own(new Material(bar.transport));
                bar.basin=new RenderTexture[6];
                for(int i=0;i<6;i++){
                    var a=Own(new RenderTexture(1024,2048,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear));
                    a.wrapMode=TextureWrapMode.Clamp;a.filterMode=FilterMode.Bilinear;
                    if(!a.Create())throw new Exception("无法分配 128³ 预览贴图");
                    bar.basin[i]=a;
                }
                Image=Own(new RenderTexture(960,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB));
                Image.antiAliasing=4;Image.Create();cam.targetTexture=Image;
                bar.waveStep=Own(new Material(bar.waveStep));
                bar.waveBuffers=new RenderTexture[2];
                for(int k=0;k<2;k++){
                    var wave=Own(new RenderTexture(48,48,0,RenderTextureFormat.RGHalf,RenderTextureReadWrite.Linear));
                    wave.wrapMode=TextureWrapMode.Clamp;wave.filterMode=FilterMode.Bilinear;wave.Create();
                    bar.waveBuffers[k]=wave;
                }
                bar.Prepare();
            }catch{Dispose();throw;}
            finally{RenderTexture.active=active;UnityEngine.Random.state=random;}
        }
        void Visible(int i,bool on){
            foreach(var rr in bar.items[i].GetComponentsInChildren<MeshRenderer>(true))rr.enabled=on;
        }
        public void Start(Formula form,int selected,bool all=false){
            form.Validate();
            var prior=UnityEngine.Random.state;
            var active=RenderTexture.active;
            try{
                UnityEngine.Random.InitState(719);seed=UnityEngine.Random.state;
                if(bar.held[slot])bar.ReleaseItem(slot);
                swirl=-1;
                if(bar.held[7])bar.ReleaseItem(7);
                stirFrame=-1;TimeLapse=false;bar.thermalSpeed=1;current=form.Copy();series=all;
                current.Pack(bar);bar.ResetStation();
                slot=form.Slot;usable=form.Capacity;
                rim=slot==6?.092f:bar.wareSize[slot-8].y;
                distance=slot==6?.236f:Max(.23f,rim*2.25f,bar.wareSize[slot-8].z*4.6f);
                for(int k=0;k<bar.items.Length;k++){
                    Visible(k,k==slot);
                    bar.feet[k].enabled=k==slot;
                }
                var cup=bar.items[slot];
                Vector3 lip=bar.bodies[slot].TransformPoint(Vector3.up*rim);
                if(form.ice){
                    int piece=form.IceSlot;
                    Visible(piece,true);bar.Grab(piece);
                    bar.items[piece].position=lip+Vector3.up*(piece==8?.009f:.025f);
                    bar.ReleaseItem(piece);bar.feet[piece].enabled=false;
                    if(bar.CupIce(slot)<=0)throw new InvalidOperationException("冰块放不进这只杯子，请换冰型或杯型。");
                }
                Decoration=-1;
                if(form.garnish>0){
                    int id=form.garnish-1;
                    for(int i=0;i<7&&bar.drawer!=id/8;i++)bar.TurnDrawer(1);
                    int j=bar.inPan[id%8];
                    if(j<0)throw new InvalidOperationException("所选酒饰无法取用");
                    bar.Grab(32+j);
                    float radius=slot==6?.0385f:bar.wareSize[slot-8].z;
                    bar.garnishStock[j].position=lip+Vector3.right*(radius*.84f);
                    bar.ReleaseItem(32+j);
                    if(bar.onCup[j]!=slot)throw new InvalidOperationException("酒饰未能放上杯沿");
                    Decoration=j;
                }
                // Keep only the glass, serving pieces and liquid effects in the shot.
                foreach(var rr in renderers){
                    var t=rr.transform;
                    bool show=rr==bar.stream||rr==bar.bubbles||rr==bar.impactFx||rr==bar.fizzRenderer||
                        rr==bar.feet[slot]||t.IsChildOf(cup)||t.IsChildOf(bar.items[7])||
                        (form.ice&&t.IsChildOf(bar.items[form.IceSlot]))||
                        (Decoration>=0&&t.IsChildOf(bar.garnishStock[Decoration]));
                    rr.forceRenderingOff=!show;
                }
                foreach(var band in bar.rimBands)band.enabled=false;
                if(form.garnish>0)distance+=.048f;
                pouring=series?0:Clamp(selected,0,form.rows.Count-1);
                Vector4 baseMl=series?Vector4.zero:bar.recipeMl;
                baseMl[pouring]=0;
                bar.PreviewBase(baseMl,slot);
                bar.Step(dt);bar.PreviewRefresh();
                left=current.rows[pouring].ml;Tick=0;wait=0;Running=true;
                Status="准备试倒";Render();
            }finally{RenderTexture.active=active;UnityEngine.Random.state=prior;}
        }
        public void Recolour(Formula f){
            f.Pack(bar);current=f.Copy();bar.PreviewRefresh();Render();
        }
        public void Swirl(){
            if(stirFrame>=0||swirl>=0||left>.0001f||bar.InFlight()>.0001f||Volume<2)return;
            cupHome=bar.items[slot].position;swirl=0;bar.Grab(slot);Running=true;wait=0;
        }
        public void Stir(){
            if(swirl>=0)return;
            if(stirFrame<0){Visible(7,true);bar.Grab(7);stirFrame=0;}
            Running=true;wait=0;
        }
        public void Resume(){Running=true;wait=0;}
        public void Pause(){Running=false;}
        public void Advance(){
            if(!Running)return;
            var active=RenderTexture.active;var random=UnityEngine.Random.state;
            try{
                UnityEngine.Random.state=seed;
                Vector3 cup=bar.items[slot].position;
                if(left>.0001f){
                    var dose=current.rows[pouring];
                    float amount=Min(left,dt*bar.PreviewRate(pouring));
                    var q=Quaternion.AngleAxis(-101,Vector3.forward);
                    // Keep the actual spout over the glass for every custom bottle height.
                    var bottle=bar.items[pouring];
                    bottle.rotation=q;
                    bottle.position+=cup+new Vector3((slot==6?-.021f:-.009f)+.003f*Sin(Tick*.114f),rim+.063f,slot==6?-.020f:-.007f)-bar.spouts[pouring].position;
                    bar.PreviewDose(pouring,amount,dt);left-=amount;
                    Status="倒入 "+dose.liquid.title;
                }else{
                    wait+=dt;
                    if(series&&wait>.42f&&pouring+1<current.rows.Count){
                        left=current.rows[++pouring].ml;wait=0;
                    }
                    Status="静置";
                }
                if(swirl>=0){
                    float f=swirl/60f;
                    float swing=SmoothStep(0,1,Min(f,1-f)*5);
                    float a=f*2*PI-.5f;
                    float tilt=swing*(slot==6?Lerp(31,12,InverseLerp(155,290,Volume)):Lerp(18,2,Clamp01(Volume/usable)));
                    bar.items[slot].position=cupHome+Vector3.up*(.026f*swing);
                    bar.items[slot].rotation=Quaternion.AngleAxis(tilt,new Vector3(Cos(a),0,Sin(a)));
                    if(++swirl>=61){bar.ReleaseItem(slot);swirl=-1;}
                    Status="晃杯";wait=0;
                }
                if(stirFrame>=0){
                    float a=stirFrame*.29f;
                    float lift=1-SmoothStep(0,1,Clamp01(Min(stirFrame,95-stirFrame)/15f));
                    bar.items[7].SetPositionAndRotation(cup+new Vector3(.021f*Cos(a),(slot==6?.017f:bar.wareSize[slot-8].x+.01f)+(rim+.046f)*lift,.021f*Sin(a)),Quaternion.Euler(0,0,3));
                    if(++stirFrame>=96){bar.ReleaseItem(7);Visible(7,false);bar.feet[7].enabled=false;stirFrame=-1;}
                    Status="搅拌";wait=0;
                }
                bool advance=TimeLapse&&left<=.0001f&&wait>.35f&&bar.InFlight()<.0001f&&swirl<0&&stirFrame<0;
                bar.thermalSpeed=advance?60:1;
                bar.Step(dt);Tick++;
                if(advance)Status="静置 ×60";
                if(wait>(TimeLapse?90:11))Running=false;
                seed=UnityEngine.Random.state;
            }finally{UnityEngine.Random.state=random;RenderTexture.active=active;}
        }
        float frameAspect=1.25f;
        public void Fit(float aspect){
            float next=Clamp(aspect,.68f,4);
            if(next==frameAspect)return;
            frameAspect=next;
            Render();
        }
        public void Render(){
            var prior=RenderTexture.active;
            try{
                var cup=bar.items[slot];
                cam.transform.position=cup.position+new Vector3(distance*Sin(orbit),elevation*distance/.236f,-distance*Cos(orbit));
                cam.transform.LookAt(cup.position+Vector3.up*((slot==6?.052f:rim*.56f)+(Decoration>=0?.012f:0)));
                cam.fieldOfView=2*Rad2Deg*Atan(Tan(17*Deg2Rad)*Max(1,frameAspect/1.2f,.88f/frameAspect));
                cam.Render();
            }finally{RenderTexture.active=prior;}
        }
        public void Dispose(){
            if(cam)cam.targetTexture=null;
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
            foreach(var item in owned)if(item){if(item is RenderTexture rt)rt.Release();Object.DestroyImmediate(item);}
            owned.Clear();cam=null;bar=null;Image=null;Running=false;
        }
    }
}
