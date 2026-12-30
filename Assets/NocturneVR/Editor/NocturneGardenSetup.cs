using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using UdonSharpEditor;
using Object=UnityEngine.Object;

namespace NocturneVR {
    public sealed partial class NocturneWareSetup {
        const string Art="Assets/NocturneVR/Botanicals/";
        static Texture2D PantryMap(string file,bool normal=false){
            string path=Art+file;
            var import=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!import)throw new FileNotFoundException(path);
            bool label=file=="Lettering.png";
            var kind=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            int edge=label?2048:file.StartsWith("Fruit")?512:1024;
            var compression=label?TextureImporterCompression.Uncompressed:TextureImporterCompression.CompressedHQ;
            if(import.textureType!=kind||import.maxTextureSize!=edge||import.textureCompression!=compression||import.anisoLevel!=4){
                import.textureType=kind;import.sRGBTexture=!normal&&!label;
                import.maxTextureSize=edge;import.mipmapEnabled=true;import.anisoLevel=4;
                import.textureCompression=compression;import.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void SetInlay(Material mat){
            mat.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Geometry+20;
            mat.SetInt("_DepthWrite",0);
            mat.SetInt("_InlayBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            EditorUtility.SetDirty(mat);
        }
        static Material Cabinet(LocalBar b,string name,int style){
            var mat=Ensure("Cabinet "+name+".mat",()=>new Material(Shader.Find("NocturneVR/Garnish Cabinet")));
            mat.SetTexture("_Studio",b.fluids[0].sharedMaterial.GetTexture("_Studio"));
            if(style==2)mat.SetTexture("_Type",PantryMap("Lettering.png"));
            if(style==2||style==4||style==5||style==6)SetInlay(mat);
            mat.SetFloat("_Style",style);mat.SetFloat("_Page",0);EditorUtility.SetDirty(mat);
            return mat;
        }
        static Material Produce(LocalBar b,int id){
            var mat=Ensure("Botanical "+id.ToString("00")+".mat",()=>new Material(Shader.Find("NocturneVR/Botanicals")));
            mat.SetFloat("_Index",id);mat.SetTexture("_Studio",b.fluids[0].sharedMaterial.GetTexture("_Studio"));
            if(id<18){
                bool lemon=id<12?id%6<2:id==12||id==14||id==17;
                string face=lemon?"Cut448":"Cut452",peel=lemon?"Cut450":"Cut451";
                mat.SetTexture("_Face",PantryMap(face+"Color.jpg"));
                mat.SetTexture("_Peel",PantryMap(peel+"Color.jpg"));
                mat.SetTexture("_Relief",PantryMap(face+"Normal.png",true));
                mat.SetTexture("_Oil",PantryMap(peel+"Normal.png",true));
            }else if(id==18||id==19||id==21||id==26||id==42){
                mat.SetTexture("_Face",PantryMap("Fruit"+id+"Color.jpg"));
                mat.SetTexture("_Relief",PantryMap("Fruit"+id+"Normal.jpg",true));
            }
            EditorUtility.SetDirty(mat);return mat;
        }
        static void ReadGarden(LocalBar b){
            string file="GarnishStudio/Build/Stock.bin";
            if(!File.Exists(file)&&b.garnishMeshes!=null&&b.garnishMeshes.Length==64)return;
            string[] rows=File.ReadAllLines("GarnishStudio/Build/Index.tsv");
            if(rows.Length!=64)throw new InvalidDataException("Expected 60 garnishes and four half rims");
            b.garnishMeshes=new Mesh[64];b.garnishLooks=new Material[60];
            b.garnishNames=new string[60];b.garnishModes=new int[60];b.garnishSize=new float[60];
            b.garnishBounds=new Vector3[60];b.garnishCenter=new Vector3[60];
            using(var f=new BinaryReader(File.OpenRead(file))){
                if(new string(f.ReadChars(4))!="NGB1")throw new InvalidDataException(file);
                for(int i=0;i<64;i++){
                    string[] info=rows[i].Split('\t');
                    int nv=f.ReadInt32(),ni=f.ReadInt32();
                    if(int.Parse(info[0])!=i||nv<3||nv>65534||ni!=int.Parse(info[5])*3||ni>30000)
                        throw new InvalidDataException(rows[i]);
                    var v=new Vector3[nv];var normal=new Vector3[nv];
                    var uv=new Vector2[nv];var color=new Color32[nv];var index=new int[ni];
                    for(int j=0;j<nv;j++){
                        v[j]=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                        normal[j]=new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                        uv[j]=new Vector2(f.ReadSingle(),f.ReadSingle());
                        color[j]=new Color32(f.ReadByte(),f.ReadByte(),f.ReadByte(),f.ReadByte());
                        if(!(v[j].sqrMagnitude<.04f)||!(normal[j].sqrMagnitude>.5f))throw new InvalidDataException(rows[i]+" invalid vertex "+j);
                    }
                    for(int k=0;k<ni;k++)index[k]=f.ReadUInt16();
                    var mesh=Ensure("Botanical "+i.ToString("00")+" "+info[2]+".asset",()=>new Mesh());
                    mesh.Clear();mesh.vertices=v;mesh.uv=uv;mesh.colors32=color;mesh.normals=normal;
                    mesh.triangles=index;mesh.RecalculateBounds();mesh.RecalculateTangents();
                    EditorUtility.SetDirty(mesh);b.garnishMeshes[i]=mesh;
                    if(i>=60)continue;
                    b.garnishLooks[i]=Produce(b,i);b.garnishModes[i]=int.Parse(info[3]);
                    b.garnishSize[i]=.001f*int.Parse(info[4]);
                    b.garnishNames[i]=info[1]+" · "+info[2];
                    b.garnishBounds[i]=mesh.bounds.size;b.garnishCenter[i]=mesh.bounds.center;
                }
                if(f.BaseStream.Position!=f.BaseStream.Length)throw new InvalidDataException("Garnish buffer trailing bytes");
            }
        }
        static Transform Group(Transform parent,string name,Vector3 pos){
            var child=parent.Find(name);
            if(!child){child=new GameObject(name).transform;child.SetParent(parent,false);}
            child.localPosition=pos;
            return child;
        }
        // One draw for the eight names and four salt bowls. UV.x selects the atlas column.
        static Mesh Inscriptions(){
            var mesh=Ensure("Pantry inscriptions.asset",()=>new Mesh());
            var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
            void Type(int id,Vector3 p,float width,float height,float angle){
                int n=v.Count;Vector3 x=Vector3.right*(width*.5f),y=Quaternion.AngleAxis(-angle,Vector3.right)*Vector3.forward*(height*.5f);
                v.Add(p-x-y);v.Add(p-x+y);v.Add(p+x+y);v.Add(p+x-y);
                uv.Add(new Vector2(id+.001f,0));uv.Add(new Vector2(id+.001f,1));uv.Add(new Vector2(id+.999f,1));uv.Add(new Vector2(id+.999f,0));
                t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            for(int j=0;j<8;j++)Type(j,new Vector3((j-3.5f)*.101f,.0335f,-.0693f),.091f,.035f,42);
            for(int j=0;j<4;j++)Type(8+j,DishLoc(j)+new Vector3(0,.00045f,-.082f),.094f,.035f,0);
            mesh.Clear();mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
        }
        static Vector3 DishLoc(int index){return new Vector3(.601f+index*.14f,0,-.005f);}
        static readonly Vector3 StockHit=new Vector3(.064f,.044f,.060f);
        static Mesh InlayPlane(string name,Vector3 p,float halfWidth,float halfHeight){
            var m=Ensure(name+".asset",()=>new Mesh());
            var x=Vector3.right*halfWidth;var z=Vector3.forward*halfHeight;
            m.Clear();m.vertices=new[]{p-x-z,p-x+z,p+x+z,p+x-z};
            m.triangles=new[]{0,1,2,0,2,3};m.RecalculateNormals();m.RecalculateBounds();
            EditorUtility.SetDirty(m);return m;
        }
        // Keep the old grab clearance. Only the arrow touches the slope.
        static Mesh PageMesh()=>InlayPlane("Page button",new Vector3(0,-.0152f,.0064f),.032f,.011f);
        static Mesh IndexMesh()=>InlayPlane("Drawer indicator",Vector3.down*.0005f,.045f,.005f);
        static void SetKey(Transform key,int dir){
            key.localPosition=new Vector3(.461f*dir,.039f,-.086f);
            key.localRotation=Quaternion.Euler(-42,0,0);
            var hit=key.GetComponent<BoxCollider>();
            hit.size=new Vector3(.078f,.032f,.078f);
            hit.center=Vector3.zero;
        }
        static void AddSwitch(LocalBar b,Transform key,int dir){
            var button=key.GetComponent<GardenSwitch>();
            if(!button)button=key.gameObject.AddUdonSharpComponent<GardenSwitch>();
            button.bar=b;button.direction=dir;
            var box=key.GetComponent<BoxCollider>();
            if(!box)box=key.gameObject.AddComponent<BoxCollider>();
            SetKey(key,dir);
            UdonSharpEditorUtility.CopyProxyToUdon(button);
            var u=UdonSharpEditorUtility.GetBackingUdonBehaviour(button);
            u.InteractionText=dir==1?"下一组酒饰 · Next":"上一组酒饰 · Previous";u.proximity=2;
            EditorUtility.SetDirty(u);
        }
        // Rest each mesh on its lowest vertex and project its soft contact
        // shadow once in the editor. The eight trays share a single draw call.
        static void PantryDisplay(LocalBar b,Transform root,Mesh pan,Material mat){
            const int edge=128;
            byte[] pixels=new byte[edge*edge*64];
            b.stockRest=new Vector4[56];b.stockRotation=new Quaternion[56];
            for(int id=0;id<56;id++){
                int mode=b.garnishModes[id];
                bool face=id<12||id>=26&&id<=29;
                var q=face?Quaternion.Euler(67,0,0):id==19?Quaternion.Euler(-23,155,-14):
                    id==48?Quaternion.Euler(-26,0,-21):
                    mode==3?Quaternion.Euler(2,0,-78):mode==4?Quaternion.AngleAxis(28,Vector3.up):
                    id==15?Quaternion.Euler(9,0,-63):Quaternion.identity;
                var m=b.garnishMeshes[id];var verts=m.vertices;var tri=m.triangles;
                for(int k=0;k<verts.Length;k++)verts[k]=q*verts[k];
                Bounds bounds=new Bounds(verts[0],Vector3.zero);
                foreach(var v in verts)bounds.Encapsulate(v);
                var c=bounds.center;
                float dist=0;
                foreach(var v in verts)dist=Mathf.Max(dist,new Vector2(v.x-c.x,v.z-c.z).magnitude);
                float scale=Mathf.Min(1,.037f/dist,.064f/bounds.size.y);
                var offset=new Vector3(-c.x,-bounds.min.y,-c.z)*scale+Vector3.up*.0002f;
                b.stockRest[id]=new Vector4(offset.x,offset.y,offset.z,scale);
                b.stockRotation[id]=q;
                // Conservative, height-weighted coverage. Blurring per cell prevents bleeding.
                float[] cover=new float[edge*edge],blur=new float[edge*edge];
                for(int k=0;k<verts.Length;k++){
                    var p=verts[k]*scale+offset;
                    verts[k]=new Vector3(.5f*edge+p.x*edge*10,.5f*edge+p.z*edge*10,1/(1+58*p.y));
                }
                for(int k=0;k<tri.Length;k+=3){
                    Vector3 a=verts[tri[k]],u=verts[tri[k+1]]-a,v=verts[tri[k+2]]-a;
                    int n=Mathf.CeilToInt(Mathf.Max(Mathf.Abs(u.x)+Mathf.Abs(v.x),Mathf.Abs(u.y)+Mathf.Abs(v.y)))+1;
                    for(int x=0;x<=n;x++)for(int y=0;y<=n-x;y++){
                        var point=a+(u*x+v*y)/n;
                        int dst=(int)point.x+(int)point.y*edge;
                        cover[dst]=Mathf.Max(cover[dst],point.z);
                    }
                }
                for(int pass=0;pass<4;pass++){
                    int step=pass%2==0?1:edge;
                    for(int y=4;y<edge-4;y++)for(int x=4;x<edge-4;x++){
                        int t=x+y*edge;float f=0;
                        for(int i=-4;i<=4;i++)f+=cover[t+i*step]*(5-Mathf.Abs(i));
                        blur[t]=f*.04f;
                    }
                    var swap=blur;blur=cover;cover=swap;
                }
                for(int y=0;y<edge;y++)for(int x=0;x<edge;x++){
                    int idx=x+id%8*edge+(y+id/8*edge)*edge*8;
                    pixels[idx]=(byte)Mathf.RoundToInt(Mathf.Min(1,cover[x+y*edge]*1.25f)*255);
                }
            }
            var ao=Ensure("Tray shade.asset",()=>new Texture2D(edge*8,edge*8,TextureFormat.R8,true,true));
            ao.SetPixelData(pixels,0);ao.Apply();ao.filterMode=FilterMode.Trilinear;EditorUtility.SetDirty(ao);
            mat.SetTexture("_Shade",ao);EditorUtility.SetDirty(mat);
            var insert=Ensure("Pantry wells.asset",()=>new Mesh());
            var pans=new CombineInstance[8];
            for(int j=0;j<8;j++){
                var well=b.garnishPans[j];well.GetComponent<Renderer>().enabled=false;
                pans[j]=new CombineInstance{mesh=pan,transform=Matrix4x4.Translate(well.localPosition)};
            }
            insert.Clear();insert.CombineMeshes(pans);EditorUtility.SetDirty(insert);
            b.gardenWells=Fit(root,"Cold wells",Vector3.zero,insert,mat);
        }
        // Fit the lower end of a straw, umbrella or stem against the inside
        // profile. Solve once when the cup changes, not every frame in Udon.
        static void FitStems(LocalBar b){
            b.stemFit=new Vector3[4*56];
            int count=0;
            for(int n=0;n<4;n++){
                int profile=n+3;
                float floor=n==0?.014f:b.wareSize[profile].x;
                float lip=n==0?.092f:b.wareSize[profile].y;
                float r=n==0?.0385f:b.wareSize[profile].z;
                float Bore(float y){
                    if(n==0)return r;
                    float f=Mathf.Clamp01((y-floor)/(lip-floor))*128;
                    int i=Mathf.Min(127,(int)f),start=129*profile+i;
                    return Mathf.Lerp(b.wareRadii[start],b.wareRadii[start+1],f-i);
                }
                for(int id=0;id<56;id++){
                    if(b.garnishModes[id]!=3)continue;
                    var pts=b.garnishMeshes[id].vertices;
                    var test=new Vector3[pts.Length];
                    float best=float.PositiveInfinity;
                    Vector3 fit=Vector3.zero;
                    for(int angle=6;angle<=54;angle+=3){
                        var q=Quaternion.Euler(-angle,0,0);
                        float minY=0;
                        for(int k=0;k<pts.Length;k++){
                            test[k]=q*pts[k];minY=Mathf.Min(minY,test[k].y);
                        }
                        float lowest=Mathf.Max(floor+.0006f-minY,lip-.005f);
                        for(float y=lowest;y<lip-minY-.008f;y+=.0015f){
                            float inner=0,outer=r-.002f+(y-lip)*Mathf.Tan(angle*Mathf.Deg2Rad);
                            foreach(var p in test){
                                if(p.y+y>lip+.001f)continue;
                                float allowed=Bore(p.y+y)-.00055f;
                                float dz=allowed*allowed-p.x*p.x;
                                if(dz<0){outer=-1;break;}
                                float gap=Mathf.Sqrt(dz);
                                outer=Mathf.Min(outer,p.z+gap);
                                inner=Mathf.Max(inner,p.z-gap);
                                if(inner>outer)break;
                            }
                            if(inner>outer)continue;
                            float loss=Mathf.Abs(angle-(id>=52?17:24))*.00046f+
                                Mathf.Abs(y-lip)*1.45f+Mathf.Abs(outer-r*.8f)*.34f;
                            if(loss<best){best=loss;fit=new Vector3(outer,y,angle);}
                        }
                    }
                    if(float.IsPositiveInfinity(best)){
                        Debug.LogWarning("Cannot fully seat "+b.garnishNames[id]+" in cup "+n+"; check custom shape.");
                        fit=new Vector3(0,lip+.012f,0);
                    }else count++;
                    b.stemFit[n*56+id]=fit;
                }
            }
            Debug.Log("INTERACTION Profile-fitted stems "+count);
        }
        static void RestSurface(Transform at,Vector3 center,Vector3 size){
            var support=at.GetComponent<BoxCollider>();
            if(!support)support=at.gameObject.AddComponent<BoxCollider>();
            support.center=center;support.size=size;support.isTrigger=false;
        }
        sealed partial class Stock {
            // Sections are (height, half width, front, back) in mm. Moving just
            // the front edge gives the writing slope its continuous rounded ends.
            public void Mould(float radius,bool closed,params Vector4[] rings){
                const int steps=7, count=4*(steps+1);
                Vector3 Out(int i){
                    float a=(i/(steps+1)+(float)(i%(steps+1))/steps)*Mathf.PI*.5f;
                    return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                }
                Vector3 Point(int i,Vector4 r){
                    int corner=i/(steps+1);
                    float rad=radius+r.y-rings[0].y-(corner>=2?18:0);
                    float x=(corner==0||corner==3?1:-1)*(r.y-rad);
                    float z=corner<2?r.w-rad:r.z+rad;
                    return .001f*(new Vector3(x,r.x,z)+Out(i)*rad);
                }
                for(int j=1;j<rings.Length;j++){
                    int start=points.Count;
                    for(int i=0;i<count;i++){
                        Vector3 a=Point(i,rings[j-1]),b=Point(i,rings[j]),dir=Out(i);
                        Vector3 n=Vector3.Cross(b-a,new Vector3(-dir.z,0,dir.x)).normalized;
                        points.Add(a);points.Add(b);normals.Add(n);normals.Add(n);
                        int l=start+i*2,r=start+(i+1)%count*2;
                        tris.AddRange(new[]{l,l+1,r,r,l+1,r+1});
                    }
                }
                if(!closed)return;
                void Lid(Vector4 ring,bool top){
                    int start=points.Count;
                    for(int i=0;i<count;i++){
                        points.Add(Point(i,ring));normals.Add(top?Vector3.up:Vector3.down);
                        if(i<2)continue;
                        tris.Add(start);tris.Add(start+i-(top?0:1));tris.Add(start+i-(top?1:0));
                    }
                }
                Lid(rings[0],false);Lid(rings[rings.Length-1],true);
            }
        }
        static void PantryCase(out Mesh body,out Mesh trim){
            var wood=new Stock();var brass=new Stock();
            // Continuous 42 degree face for the gilded lettering and arrows.
            // The deck stays at 51 mm, under the original pans and landing collider.
            wood.Mould(29,true,
                new Vector4(0,490,-84,79),new Vector4(2,497,-91,86),
                new Vector4(5,499,-93,88),new Vector4(8,499,-93,88),
                new Vector4(11,496,-90,85),new Vector4(13,493,-87,82),
                new Vector4(15,493,-87,82),new Vector4(17,494,-87,83),
                new Vector4(48,494,-52.6f,83),new Vector4(50,493,-49,82),
                new Vector4(51,490,-46,79));
            brass.Mould(38,false,
                new Vector4(6.2f,498,-92,87),new Vector4(6.8f,499.6f,-93.6f,88.6f),
                new Vector4(7.7f,499.6f,-93.6f,88.6f),new Vector4(8.4f,498,-92,87));
            body=wood.Bake("Pantry carcass");trim=brass.Bake("Pantry trim");
        }
        internal static void RefreshPantryDetails(){
            PantryCase(out _,out _);Inscriptions();PageMesh();IndexMesh();
            foreach(string name in new[]{"Labels","Previous","Next","Index"})
                SetInlay(AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Cabinet "+name+".mat"));
        }
        static void InstallGarden(LocalBar b){
            ReadGarden(b);FitStems(b);
            Transform root=Group(b.transform,"Nocturne · Garnishes",new Vector3(-.338f,0,-.309f));
            var wood=Cabinet(b,"Enamel",0);var gold=Cabinet(b,"Edge",7);
            var steel=Cabinet(b,"Cold wells",1);
            PantryCase(out var body,out var trim);
            var pan=Lathe("Garnish pan",-4,0,-4,43,-2,46,1,47,3,46,3.3f,43,2.8f,41,0,38,-.1f,0);
            b.garnishPans=new Transform[8];
            for(int j=0;j<8;j++){
                float x=(j-3.5f)*.101f;
                b.garnishPans[j]=Fit(root,"Cell "+(j+1),new Vector3(x,.052f,.012f),pan,steel).transform;
            }
            PantryDisplay(b,root,pan,steel);
            var button=PageMesh();
            for(int j=0;j<2;j++){
                var key=Fit(root,j==0?"Previous":"Next",Vector3.zero,button,
                    Cabinet(b,j==0?"Previous":"Next",4+j));
                AddSwitch(b,key.transform,j==0?-1:1);
            }
            b.gardenLights=Fit(root,"Drawer index",new Vector3(0,.052f,.069f),IndexMesh(),Cabinet(b,"Index",6));
            b.gardenSigns=Fit(root,"Gold lettering",Vector3.zero,Inscriptions(),Cabinet(b,"Labels",2));
            var dish=Lathe("Rimming dish",.2f,0,.2f,55,1,59,5,62,14,63,16,62,16,60,14,59,6,56,5,0);
            var heap=Lathe("Rimming mix",-4,0,-3,55,1,56,3,54,4,49,3,40,1,17,1,0);
            var shades=new[]{new Color32(255,255,248,15),new Color32(255,219,151,15),new Color32(211,69,16,15),new Color32(111,46,21,15)};
            b.rimDishes=new Transform[4];b.rimBands=new Renderer[4];
            for(int j=0;j<4;j++){
                Vector3 p=DishLoc(j);
                var tin=Fit(root,"Rim tin "+j,p,dish,Cabinet(b,"Rim tin",3));
                RestSurface(tin.transform,Vector3.up*.008f,new Vector3(.114f,.016f,.114f));
                var powder=Ensure("Flakes "+j+".asset",()=>new Mesh());
                powder.Clear();powder.vertices=heap.vertices;powder.triangles=heap.triangles;
                powder.normals=heap.normals;
                var colors=new Color32[heap.vertexCount];
                for(int t=0;t<colors.Length;t++)colors[t]=shades[j];
                powder.colors32=colors;powder.RecalculateBounds();EditorUtility.SetDirty(powder);
                b.rimDishes[j]=Fit(root,"Rim dust "+j,p+Vector3.up*.009f,powder,b.garnishLooks[56+j]).transform;
                var band=Fit(b.bodies[j==0?6:11+j],"Seasoned rim",Vector3.zero,b.garnishMeshes[56],b.garnishLooks[56]);
                band.enabled=false;b.rimBands[j]=band;
            }
            var cabinet=Fit(root,"Inlaid counter",Vector3.zero,body,wood);
            RestSurface(cabinet.transform,new Vector3(0,.027f,.012f),new Vector3(.99f,.054f,.141f));
            Fit(root,"Pinstriping",Vector3.zero,trim,gold);
            var bank=Group(root,"Picks",Vector3.zero);
            b.garnishStock=new Transform[32];
            for(int j=0;j<32;j++){
                string title="Portion "+j.ToString("00");
                Transform item=bank.Find(title);
                if(!item){
                    item=Object.Instantiate(b.items[8],bank,false);item.name=title;
                    var model=item.Find("Ice sphere");model.name="Botanical";model.SetSiblingIndex(0);
                    foreach(var col in item.GetComponents<Collider>())Object.DestroyImmediate(col);
                    item.gameObject.AddComponent<BoxCollider>();
                }
                var grip=item.GetComponent<BarGrip>();grip.bar=b;grip.slot=32+j;
                UdonSharpEditorUtility.CopyProxyToUdon(grip);
                var pick=item.GetComponent<VRC_Pickup>();
                pick.InteractionText=b.garnishNames[j%8];pick.UseText="在杯口松手 · Release over rim";
                pick.proximity=b.items[8].GetComponent<VRC_Pickup>().proximity;
                var hit=item.GetComponent<BoxCollider>();
                hit.center=Vector3.zero;hit.size=StockHit;
                int id=j%8;
                var modelPart=Fit(item,"Botanical",Vector3.zero,b.garnishMeshes[id],b.garnishLooks[id]).transform;
                Vector4 rest=b.stockRest[id];
                modelPart.localRotation=b.stockRotation[id];modelPart.localScale=Vector3.one*rest.w;
                modelPart.localPosition=new Vector3(rest.x,rest.y-.016f,rest.z);
                item.position=b.garnishPans[id].position+Vector3.up*.016f;
                item.localRotation=Quaternion.identity;
                b.garnishStock[j]=item;item.gameObject.SetActive(j<8);
                EditorUtility.SetDirty(pick);
            }
            Debug.Log("INTERACTION Pantry 56 garnishes, four seasonings with two arcs, 32 reusable portions");
        }
    }
}
