using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UdonSharpEditor;
using VRC.SDKBase;
using Object=UnityEngine.Object;

namespace NocturneVR {
    public sealed partial class NocturneWareSetup:EditorWindow {
        const string BarPath="Assets/NocturneVR/Lustre Bar.prefab";
        const string Folder="Assets/NocturneVR/Editor/Ware";
        const string Generated="Assets/NocturneVR/Ware";
        const string SetPath=Folder+"/Service.asset";
        static readonly string[] Names={"Malt","Soda","Syrup","Gin","Highball","Martini","Coupe"};

        [MenuItem("Nocturne/吧台器皿 · 杯型与瓶型")]
        public static void Open(){GetWindow<NocturneWareSetup>("吧台器皿");}
        Vector2 scroll;
        void OnGUI(){
            using(var area=new EditorGUILayout.ScrollViewScope(scroll)){
                scroll=area.scrollPosition;
                DrawRack();
            }
        }
        void DrawRack(){
            var set=AssetDatabase.LoadAssetAtPath<WareSet>(SetPath);
            EditorGUILayout.LabelField("LUSTRE   /   器皿",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("点「编辑」查看轮廓。要保留原款，先在 Project 窗口复制配置，再把副本拖到对应位置。生成时会更新 Lustre Bar 预制体的模型、材质、容量和拾取范围，岩石杯保持原样。",MessageType.Info);
            if(!set){if(GUILayout.Button("创建初始配置"))Defaults();return;}
            bool valid=true;
            for(int i=0;i<7;i++){
                if(i==0||i==4)EditorGUILayout.LabelField(i==0?"原料瓶":"出品杯",EditorStyles.boldLabel);
                var v=set.slots[i];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(i<4?$"瓶 {i+1}":$"杯 {i-3}",GUILayout.Width(40));
                var next=(VesselProfile)EditorGUILayout.ObjectField(v,typeof(VesselProfile),false);
                if(next!=v){
                    Undo.RecordObject(set,"器皿换型");set.slots[i]=v=next;EditorUtility.SetDirty(set);
                }
                if(GUILayout.Button("编辑",GUILayout.Width(45)))Selection.activeObject=v;
                EditorGUILayout.EndHorizontal();
                string issue=Problem(i,v);
                if(issue!=null){valid=false;EditorGUILayout.HelpBox(issue,MessageType.Error);}
                else EditorGUILayout.LabelField($"    {v.title}    {v.Capacity:F0} mL    口径 {v.Width*2:F1} mm",EditorStyles.miniLabel);
            }
            using(new EditorGUI.DisabledScope(!valid||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)){
                if(GUILayout.Button("生成并更新 Lustre Bar",GUILayout.Height(32))){
                    try{Apply();ShowNotification(new GUIContent("已更新预制体"));}
                    catch(Exception e){Debug.LogException(e);ShowNotification(new GUIContent("生成失败，详见 Console"));}
                }
            }
        }
        static string Problem(int i,VesselProfile v){
            if(!v||v.bottle!=(i<4))return i<4?"需要瓶型配置":"需要杯型配置";
            var issue=v.Problem();if(issue!=null)return issue;
            if(i<4&&v.inside.Max(a=>a.y)+v.wallMM>59)return "当前瓶架的槽距为 122 mm，请将瓶身外半径控制在 59 mm 内。";
            if(i>=4&&v.inside.Max(a=>a.y)+v.wallMM>77)return "相邻杯距为 160 mm，外半径请控制在 77 mm 内。";
            return null;
        }
        static WareSet Defaults(){
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/NocturneVR/Editor","Ware");
            var set=AssetDatabase.LoadAssetAtPath<WareSet>(SetPath);
            if(set)return set;
            set=CreateInstance<WareSet>();
            void Make(int i,string title,float wall,float grip,float foot,Color tint,params float[] pairs){
                string file=Folder+"/"+Names[i]+".asset";
                if((set.slots[i]=AssetDatabase.LoadAssetAtPath<VesselProfile>(file)))return;
                var v=CreateInstance<VesselProfile>();
                v.title=title;v.bottle=i<4;v.gripMM=grip;v.wallMM=wall;v.footMM=foot;v.glass=tint;
                v.inside=new Vector2[pairs.Length/2];
                for(int k=0;k<v.inside.Length;k++)v.inside[k]=new Vector2(pairs[2*k],pairs[2*k+1]);
                AssetDatabase.CreateAsset(v,file);set.slots[i]=v;
            }
            Color clear=new Color(.97f,.988f,1);
            Make(0,"威士忌 · 宽肩",3.7f,95,0,new Color(1,.968f,.88f),
                15,37,17,41,23,42,121,42,134,41,144,37,153,25,159,15,165,11,173,10.6f,235,10.6f);
            Make(1,"苏打 · 细长",2.4f,112,0,new Color(.78f,.945f,.995f),
                9,28,14,31,20,32,151,32,173,31,189,29,204,23,220,15,238,11,266,9,282,9);
            Make(2,"糖浆 · 圆腹",3.1f,77,0,new Color(1,.89f,.92f),
                11,31,15,38,25,41,48,42,88,42,100,41,114,37,127,27,136,15,146,10,157,8,208,8);
            Make(3,"金酒 · 直身",3,107,0,new Color(.78f,.983f,.936f),
                12,32,16,35,23,35.8f,170,35.8f,178,35,184,31,188,16,194,12,201,11,254,11);
            Make(4,"高球杯",2.1f,72,0,clear,10,24,11,26,14,27,123,29,143,29);
            Make(5,"马天尼杯",1.6f,54,34,clear,88,5,90,8,155,55);
            Make(6,"碟形杯",1.7f,47,33,clear,77,9,78,17,82,28,88,37,96,44,106,48,118,49,125,48);
            AssetDatabase.CreateAsset(set,SetPath);AssetDatabase.SaveAssets();return set;
        }
        public static List<Vector2> Shell(VesselProfile v){
            var a=new List<Vector2>();
            void Ring(float y,float r)=>a.Add(new Vector2(y,r));
            float baseR=v.inside[0].y+v.wallMM;
            Ring(0,0);
            if(v.footMM>0){
                float f=v.footMM;
                Ring(0,f-2);Ring(.55f,f-.35f);Ring(1.5f,f);Ring(2.15f,f-.6f);Ring(3,f-5);
                Ring(4.5f,12);Ring(6,7);Ring(9,4.8f);Ring(14,3.55f);
                Ring(v.Floor-16,3.4f);Ring(v.Floor-10,4);Ring(v.Floor-5,5.4f);
                Ring(v.Floor-2,Mathf.Max(5.6f,baseR-.9f));
            }else{
                Ring(0,Mathf.Max(1,baseR-3));Ring(.45f,baseR-1.3f);Ring(1.7f,baseR-.3f);Ring(3,baseR);
            }
            foreach(var p in v.inside)Ring(p.x,p.y+v.wallMM);
            float h=v.Rim,r=v.Width;
            Ring(h+.36f,r+v.wallMM*.72f);Ring(h+.36f,r+v.wallMM*.28f);
            for(int k=v.inside.Length-1;k>=0;k--)a.Add(v.inside[k]);
            Ring(v.Floor,0);
            return a;
        }
        static float Exterior(List<Vector2> rings,float height){
            for(int i=1;i<rings.Count;i++){
                var a=rings[i-1];var b=rings[i];
                if(b.x>=height&&b.x>a.x)return Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(a.x,b.x,height));
            }
            return 0;
        }
        static Mesh Revolve(string key,List<Vector2> profile){
            const int sides=80;
            var mesh=Ensure(key+".asset",()=>new Mesh());
            var vertices=new List<Vector3>();var indices=new List<int>();
            for(int i=0;i<profile.Count;i++){
                var p=profile[i]*.001f;
                for(int j=0;j<sides;j++){
                    float a=j*2*Mathf.PI/sides;
                    vertices.Add(new Vector3(p.y*Mathf.Cos(a),p.x,p.y*Mathf.Sin(a)));
                    if(i==0||profile[i-1].y<0||p.y<0)continue;
                    int l=(i-1)*sides+j,r=(i-1)*sides+(j+1)%sides;
                    if(profile[i-1].y>0){indices.Add(l);indices.Add(l+sides);indices.Add(r);}
                    if(p.y>0){indices.Add(r);indices.Add(l+sides);indices.Add(r+sides);}
                }
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            return mesh;
        }
        static T Ensure<T>(string file,Func<T> make) where T:Object {
            var path=Generated+"/"+file;
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(old)return old;
            var item=make();AssetDatabase.CreateAsset(item,path);return item;
        }
        // Integrate circular cross sections offline. A plane cutting this volume
        // at a given angle is the quantile of all its projected volume elements.
        internal static Texture2D Bake(VesselProfile v,LocalBar b,int i,string key){
            var outer=Shell(v);
            b.wareSize[i]=new Vector4(.001f*v.Floor,.001f*v.Rim,.001f*v.Width,v.Capacity);
            b.wareFlow[i]=v.flow;
            if(i<4)b.wareStock[i]=v.stockMl;
            for(int k=0;k<=128;k++){
                b.wareRadii[129*i+k]=.001f*v.Radius(Mathf.Lerp(v.Floor,v.Rim,k/128f));
                b.wareShell[129*i+k]=.001f*Exterior(outer,v.Rim*k/128f);
            }
            const int layers=192,slices=80,N=2048;
            var radii=new double[layers];
            var heights=new double[layers];
            for(int k=0;k<layers;k++){
                heights[k]=Mathf.Lerp(v.Floor,v.Rim,(k+.5f)/layers);
                radii[k]=v.Radius((float)heights[k]);
            }
            var chords=new double[slices];
            for(int m=0;m<slices;m++)chords[m]=Math.Sqrt(1-Math.Pow((2*m+1.0)/slices-1,2));
            for(int a=0;a<=60;a++){
                var hist=new double[N];
                double sin=Math.Sin(a*Math.PI/60),cos=Math.Cos(a*Math.PI/60);
                double lo=v.inside.Min(p=>p.x*cos-p.y*sin),hi=v.inside.Max(p=>p.x*cos+p.y*sin);
                double scale=(N-1)/(hi-lo),total=0;
                for(int k=0;k<layers;k++){
                    double y=heights[k]*cos,r=radii[k];
                    for(int m=0;m<slices;m++){
                        double pos=(y+r*sin*((2*m+1.0)/slices-1)-lo)*scale;
                        int j=Math.Max(0,Math.Min(N-2,(int)pos));
                        double weight=r*r*chords[m];
                        hist[j]+=weight*(1-(pos-j));hist[j+1]+=weight*(pos-j);total+=weight;
                    }
                }
                int start=(i*61+a)*101;
                b.wareCuts[start]=(float)(.001*lo);b.wareCuts[start+100]=(float)(.001*hi);
                int bin=0;double sum=0;
                for(int col=1;col<100;col++){
                    double target=total*col/100;
                    while(bin<N-1&&sum+hist[bin]<target)sum+=hist[bin++];
                    double sub=(target-sum)/Math.Max(.00000001,hist[bin]);
                    b.wareCuts[start+col]=(float)(.001*(lo+(bin+sub-.5)/scale));
                }
            }
            if(key==null)return null;
            var tex=Ensure(key+" Bore.asset",()=>new Texture2D(512,1,TextureFormat.RGBAFloat,false,true));
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            for(int k=0;k<512;k++){
                float fraction=k/511f,cell=fraction*100;
                int j=Math.Min(99,(int)cell),a=i*61*101+j;
                tex.SetPixel(k,0,new Color(v.Radius(fraction*v.Rim)*.001f,2,Mathf.Lerp(b.wareCuts[a],b.wareCuts[a+1],cell-j),1));
            }
            tex.Apply();EditorUtility.SetDirty(tex);
            return tex;
        }
        static void SetShape(Transform obj,Mesh mesh,Material mat){
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }
        static Material Finish(string key,Material original){
            var mat=Ensure(key+".mat",()=>new Material(original));
            EditorUtility.SetDirty(mat);return mat;
        }
        static void BottleTrim(Transform body,VesselProfile v,LocalBar b,int i,string key){
            var trim=body.Find("Oris_Label");
            float bottom=Mathf.Max(v.Floor+1,v.Rim*.206f),top=Mathf.Max(bottom+10,v.Rim*.478f);
            var band=new List<Vector2>();
            void Band(float h)=>band.Add(new Vector2(h,v.Radius(h)+v.wallMM+.28f));
            Band(bottom);
            foreach(var p in v.inside)if(p.x>bottom&&p.x<top)Band(p.x);
            Band(top);
            var foil=Ensure(key+" Band.mat",()=>new Material(Shader.Find("NocturneVR/Reserve Label")));
            foil.SetFloat("_Slot",i+1);foil.SetVector("_Range",new Vector4(.001f*bottom,.001f*top,0,0));
            if(b.studioColors!=null&&b.studioColors.Length>i)foil.color=b.studioColors[i];
            EditorUtility.SetDirty(foil);
            SetShape(trim,Revolve(key+" Band",band),foil);
            var ring=new List<Vector2>();
            float lip=v.Width+v.wallMM,h=v.Rim;
            foreach(float d in new[]{-16f,-15.5f,-14,-7,-6,-5,-4,-1,-.4f})
                ring.Add(new Vector2(h+d,v.Radius(h+d)+v.wallMM+(d>=-5?1.75f:.38f)));
            ring.Add(new Vector2(h-.12f,lip-.12f));
            SetShape(body.Find("Oris_Collar"),Revolve(key+" Collar",ring),foil);
            b.spouts[i].localPosition=Vector3.up*(v.Rim*.001f);
        }
        static void Pickup(Transform item,VesselProfile v){
            var old=item.GetComponents<Collider>();
            foreach(var collider in old)if(!(collider is BoxCollider))Object.DestroyImmediate(collider);
            var boxes=item.GetComponents<BoxCollider>();
            // All colliders share the pickup rigidbody. A stem and a tapered
            // bowl must not fill in the graspable air on either side of the stem.
            float split=v.footMM>0?v.Floor:v.Rim*.49f;
            if(v.bottle){
                float r=v.inside.Max(p=>p.y);
                split=v.Rim*.7f;
                for(int k=v.inside.Length-1;k>=0;k--){
                    if(v.inside[k].y>=r*.60f){split=Mathf.Min(v.Rim-8,v.inside[k].x+2);break;}
                }
            }
            var shell=Shell(v);
            float[] bounds;
            if(v.bottle)bounds=new[]{0,split,v.Rim};
            else{
                float bottom=v.footMM>0?v.Floor-3:0;
                float a=Mathf.Lerp(bottom,v.Rim,.25f),c=Mathf.Lerp(bottom,v.Rim,.50f),d=Mathf.Lerp(bottom,v.Rim,.75f);
                bounds=v.footMM>0?new[]{0,5,bottom,a,c,d,v.Rim}:new[]{0,a,c,d,v.Rim};
            }
            for(int j=bounds.Length-1;j<boxes.Length;j++)Object.DestroyImmediate(boxes[j]);
            for(int j=0;j<bounds.Length-1;j++){
                var box=j<boxes.Length?boxes[j]:item.gameObject.AddComponent<BoxCollider>();
                float low=bounds[j],high=bounds[j+1];
                float r=0;
                for(int n=0;n<=48;n++)r=Mathf.Max(r,Exterior(shell,Mathf.Lerp(low,high,n/48f)));
                if(v.footMM>0&&j==1)r=10;
                if(v.bottle&&j==1)r=Mathf.Max(v.Width+v.wallMM+2,Mathf.Min(r,19));
                box.size=new Vector3(r*1.98f,high-low,r*1.98f)*.001f;
                box.center=Vector3.up*((high+low)*.0005f);
            }
            item.Find("Hand Anchor").localPosition=Vector3.up*(v.gripMM*.001f);
            if(!v.bottle){
                var pickup=item.GetComponent<VRC_Pickup>();
                pickup.InteractionText=v.title;
                pickup.UseText="左键按住饮用，中键旋转";
            }
        }
        static Transform Duplicate(LocalBar b,int from,int n,Vector3 local){
            var item=Object.Instantiate(b.items[from],b.transform,false);
            item.localPosition=local;item.localRotation=Quaternion.identity;
            var grip=item.GetComponent<BarGrip>();grip.slot=n;grip.bar=b;
            UdonSharpEditorUtility.CopyProxyToUdon(grip);
            var shadow=Object.Instantiate(b.feet[from],b.transform,false);
            shadow.name="Shadow "+n;
            shadow.transform.localPosition=new Vector3(local.x,.0004f,local.z);
            shadow.transform.localScale=from==8?new Vector3(.054f,.054f,1):new Vector3(.112f,.112f,1);
            b.items[n]=item;b.feet[n]=shadow;
            return item;
        }
        static void Extend(LocalBar b){
            if(b.items.Length==18||b.items.Length==23||b.items.Length==32)return;
            if(b.items.Length!=12)throw new Exception("Unexpected station layout");
            Array.Resize(ref b.items,18);Array.Resize(ref b.feet,18);Array.Resize(ref b.held,18);
            Array.Resize(ref b.bodies,15);
            for(int n=7;n<12;n++)b.bodies[n]=b.items[n];
            b.serviceIce=new Renderer[3];b.serviceLiquids=new Renderer[3];
            for(int p=0;p<3;p++){
                int s=p+12;
                float x=-.46f-.16f*p;
                var item=Duplicate(b,6,s,new Vector3(x,0,-.092f));
                var vessel=item.Find("Vessel");
                b.bodies[s]=vessel;
                for(int j=vessel.childCount-1;j>=0;j--){
                    var child=vessel.GetChild(j);
                    if(child.name!="Rocks_Glass"&&child.name!="Rocks_LiquidVolume")Object.DestroyImmediate(child.gameObject);
                }
                b.serviceLiquids[p]=vessel.Find("Rocks_LiquidVolume").GetComponent<Renderer>();
                b.serviceLiquids[p].enabled=false;
                var ball=Duplicate(b,8,p+15,new Vector3(x,.01554f,.034f));
                ball.name="Ice "+(p+1);
                ball.GetComponent<VRC_Pickup>().InteractionText="小冰球 · Small sphere";
                var ice=ball.GetComponentInChildren<MeshRenderer>(true);
                ice.transform.localScale*=.01554f/.029f;
                b.serviceIce[p]=ice;
                foreach(var hit in ball.GetComponents<Collider>())Object.DestroyImmediate(hit);
                ball.gameObject.AddComponent<SphereCollider>().radius=.016f;
            }
        }
        public static void Apply(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit play mode before baking");
            UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync();
            if(UdonSharp.UdonSharpProgramAsset.AnyUdonSharpScriptHasError())throw new Exception("Udon compile failed");
            var set=Defaults();
            for(int i=0;i<7;i++){
                var issue=Problem(i,set.slots[i]);
                if(issue!=null)throw new Exception(Names[i]+" "+issue);
            }
            if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder("Assets/NocturneVR","Ware");
            var root=PrefabUtility.LoadPrefabContents(BarPath);
            try{
                var b=root.GetComponent<LocalBar>();
                Extend(b);
                b.wareSize=new Vector4[11];b.wareStock=new float[4];b.wareFlow=new float[11];
                b.wareCuts=new float[11*61*101];b.wareRadii=new float[11*129];b.wareShell=new float[11*129];
                for(int i=0;i<7;i++){
                    var v=set.slots[i];
                    int s=i<4?i:i+8;
                    string key="Slot "+(i+1);
                    var body=b.bodies[s];
                    var obj=body.Find(i<4?"Oris_Glass":"Rocks_Glass");
                    var fluid=i<4?b.fluids[i]:b.serviceLiquids[i-4];
                    var texture=Bake(v,b,i,key);
                    var shell=Finish(key+" Crystal",obj.GetComponent<Renderer>().sharedMaterial);
                    shell.SetColor("_Tint",v.glass);shell.SetFloat("_Thickness",v.wallMM);
                    shell.SetFloat("_Base",v.footMM>0?3:v.Floor);shell.SetFloat("_BodyPower",2);
                    shell.SetFloat("_RimHeight",i<4?0:v.Rim);
                    shell.SetFloat("_Polish",i==0||i==4?.83f:0f);
                    shell.SetFloat("_RearCut",0);shell.SetFloat("_Cut",0);
                    SetShape(obj,Revolve(key+" Glass",Shell(v)),shell);
                    var spirit=Finish(key+" Spirit",b.fluids[0].sharedMaterial);
                    spirit.SetTexture("_Cavity",texture);spirit.SetFloat("_Profiled",1);
                    spirit.SetVector("_Measures",new Vector4(v.Capacity,v.Rim*.001f,v.Floor*.001f,v.inside.Max(p=>p.y)*.002f));
                    spirit.SetFloat("_Amount",i<4?v.stockMl:0);
                    spirit.SetVector("_Plane",Vector4.zero);
                    if(i<4){
                        Vector4 a=b.dyes[i];
                        spirit.SetVector("_BarTint",new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),1));
                    }
                    var liquid=new List<Vector2>{new Vector2(v.Floor,0)};
                    foreach(var p in v.inside)liquid.Add(new Vector2(p.x,p.y-.075f));
                    liquid.Add(new Vector2(v.Rim,0));
                    SetShape(fluid.transform,Revolve(key+" Liquid",liquid),spirit);
                    if(i<4)BottleTrim(body,v,b,i,key);
                    else{
                        b.items[s].name="Serve "+(i-3)+" "+v.title;
                        var ice=b.serviceIce[i-4];
                        ice.sharedMaterial=Finish(key+" Ice",b.iceRenderer.sharedMaterial);
                    }
                    Pickup(b.items[s],v);
                    Debug.Log($"INTERACTION {key} {v.title} {v.Capacity:F1} mL rim {v.Rim:F1} mm");
                }
                InstallBench(b);
                InstallIceStation(b);
                InstallGarden(b);
                UdonSharpEditorUtility.CopyProxyToUdon(b);
                PrefabUtility.SaveAsPrefabAsset(root,BarPath,out bool ok);
                if(!ok)throw new Exception("Bar save failed");
            }finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            Debug.Log("INTERACTION Ware bake complete");
        }
    }
}
