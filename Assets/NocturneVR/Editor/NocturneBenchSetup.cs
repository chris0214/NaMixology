using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using Object=UnityEngine.Object;

namespace NocturneVR {
    public sealed partial class NocturneWareSetup {
        static MeshRenderer Part(Transform parent,string name){
            var child=parent.Find(name);
            if(!child){
                child=new GameObject(name).transform;
                child.SetParent(parent,false);
                child.gameObject.layer=parent.gameObject.layer;
                child.gameObject.AddComponent<MeshFilter>();
                child.gameObject.AddComponent<MeshRenderer>();
            }
            child.localPosition=Vector3.zero;child.localRotation=Quaternion.identity;
            child.localScale=Vector3.one;
            return child.GetComponent<MeshRenderer>();
        }
        static void Rig(LocalBar b,int slot,string title,string hint,Vector3 anchor,Vector3 center,Vector3 size){
            var t=b.items[slot];
            var pick=t.GetComponent<VRC_Pickup>();
            pick.InteractionText=title;pick.UseText=hint;
            t.Find("Hand Anchor").localPosition=anchor;
            var box=t.GetComponent<BoxCollider>();
            foreach(var col in t.GetComponents<Collider>())if(col!=box)Object.DestroyImmediate(col);
            if(!box)box=t.gameObject.AddComponent<BoxCollider>();
            box.center=center;box.size=size;box.isTrigger=false;
        }
        static void ExtendBench(LocalBar b){
            if(b.items.Length==23||b.items.Length==32)return;
            Array.Resize(ref b.items,23);Array.Resize(ref b.feet,23);
            Array.Resize(ref b.held,23);Array.Resize(ref b.bodies,19);
            Array.Resize(ref b.serviceIce,5);
            for(int k=15;k<18;k++)b.bodies[k]=b.items[k];
            var cup=Duplicate(b,6,18,new Vector3(.495f,0,-.085f));
            cup.name="Mixing glass";
            var vessel=cup.Find("Vessel");
            b.bodies[18]=vessel;
            for(int j=vessel.childCount-1;j>=0;j--){
                var child=vessel.GetChild(j);
                if(child.name!="Rocks_Glass"&&child.name!="Rocks_LiquidVolume")Object.DestroyImmediate(child.gameObject);
            }
            b.mixerLiquid=vessel.Find("Rocks_LiquidVolume").GetComponent<Renderer>();
            var strainer=Duplicate(b,8,19,new Vector3(.686f,.007f,-.066f));
            strainer.name="Hawthorne";
            strainer.Find("Ice sphere").name="Coil";
            var top=Duplicate(b,8,20,new Vector3(.484f,0,.111f));
            top.name="Boston short tin";
            top.Find("Ice sphere").name="Short tin";
            b.feet[19].transform.localScale=new Vector3(.143f,.143f,1);
            b.feet[20].transform.localScale=new Vector3(.12f,.12f,1);
            for(int c=3;c<5;c++){
                var ice=Duplicate(b,8,18+c,new Vector3(.63f+(c-3)*.078f,.01554f,.085f));
                ice.name="Ice "+(c+1);
                ice.GetComponent<VRC_Pickup>().InteractionText="小冰球 · Small sphere";
                var r=ice.GetComponentInChildren<MeshRenderer>(true);
                r.transform.localScale*=.01554f/.029f;
                r.sharedMaterial=Finish("Prep ice "+c,b.iceRenderer.sharedMaterial);
                b.serviceIce[c]=r;
                foreach(var hit in ice.GetComponents<Collider>())Object.DestroyImmediate(hit);
                ice.gameObject.AddComponent<SphereCollider>().radius=.016f;
            }
        }
        static VesselProfile RecipeShape(string name,float thickness,params float[] profile){
            var v=CreateInstance<VesselProfile>();v.title=name;v.wallMM=thickness;
            v.inside=new Vector2[profile.Length/2];
            for(int k=0;k<v.inside.Length;k++)v.inside[k]=new Vector2(profile[2*k],profile[2*k+1]);
            return v;
        }
        static VesselProfile Jigger(float capacity,float floor,float baseR){
            // Analytic frustum volume, solve for the rim radius in millimetres.
            float rim=(Mathf.Sqrt(12000*capacity/(Mathf.PI*(124-floor))-3*baseR*baseR)-baseR)*.5f;
            return RecipeShape("Measure "+capacity,1.1f,floor,baseR,124,rim);
        }
        static void LiquidShape(LocalBar b,VesselProfile v,int idx,Renderer liquid,string key){
            var tex=Bake(v,b,idx,key);
            var mat=Finish(key+" Spirit",b.fluids[0].sharedMaterial);
            mat.SetTexture("_Cavity",tex);mat.SetFloat("_Profiled",1);
            mat.SetVector("_Measures",new Vector4(v.Capacity,v.Rim*.001f,v.Floor*.001f,v.Width*.002f));
            mat.SetFloat("_Amount",0);mat.SetVector("_Plane",Vector4.zero);
            var profile=new List<Vector2>{new Vector2(v.Floor,0)};
            foreach(var p in v.inside)profile.Add(new Vector2(p.x,p.y-.05f));
            profile.Add(new Vector2(v.Rim,0));
            liquid.transform.localScale=Vector3.one;liquid.transform.localPosition=Vector3.zero;
            SetShape(liquid.transform,Revolve(key+" Liquid",profile),mat);
            liquid.enabled=false;
            Debug.Log($"INTERACTION {key} {v.Capacity:F3} mL");
        }
        static Material Metal(LocalBar b,string name,int kind){
            var mat=Ensure(name+".mat",()=>new Material(Shader.Find("NocturneVR/Bench Metal")));
            mat.SetFloat("_Kind",kind);
            mat.SetTexture("_Studio",b.fluids[0].sharedMaterial.GetTexture("_Studio"));
            EditorUtility.SetDirty(mat);
            return mat;
        }
        static float Mark(LocalBar b,int profile,float ml){
            float u=100*ml/b.wareSize[profile].w;
            int i=Math.Min(99,(int)u),start=profile*61*101+i;
            return 1000*Mathf.Lerp(b.wareCuts[start],b.wareCuts[start+1],u-i);
        }
        static void InstallBench(LocalBar b){
            ExtendBench(b);
            var mixing=RecipeShape("Mixing",3.6f,13,30,15,34,20,35,115,37,145,38);
            var tin=RecipeShape("Boston",1.2f,5,27,8,30,150,41);
            var large=Jigger(60,58,9);var small=Jigger(30,72,8);
            try{
                b.smallMeasure=Part(b.bodies[4],"Small measure liquid");
                LiquidShape(b,mixing,7,b.mixerLiquid,"Mixing");
                LiquidShape(b,tin,8,b.fluids[5],"Boston");
                LiquidShape(b,large,9,b.fluids[4],"Measure 60");
                LiquidShape(b,small,10,b.smallMeasure,"Measure 30");
                var crystal=Finish("Mixing crystal",b.outerGlass.sharedMaterial);
                crystal.SetFloat("_Thickness",3.6f);crystal.SetFloat("_Base",13);
                crystal.SetFloat("_RimHeight",mixing.Rim);
                crystal.SetFloat("_Polish",.72f);crystal.SetFloat("_RearCut",.21f);
                var bowl=Revolve("Mixing bowl",Shell(mixing));
                var vertices=bowl.vertices;
                for(int k=0;k<vertices.Length;k++){
                    var p=vertices[k];
                    float flute;
                    // Narrow the deformation to the positive X rim.
                    if(p.x>0&&p.y>.115f){
                        flute=Mathf.Pow(Mathf.Max(0,p.x/Mathf.Max(.00001f,new Vector2(p.x,p.z).magnitude)),52);
                        p.x+=.009f*flute*Mathf.SmoothStep(0,1,(p.y-.115f)/.03f);
                    }
                    vertices[k]=p;
                }
                bowl.vertices=vertices;bowl.RecalculateBounds();bowl.RecalculateNormals();
                SetShape(b.bodies[18].Find("Rocks_Glass"),bowl,crystal);
                Rig(b,18,"搅拌调酒杯 · Mixing glass","按住左键倒酒",Vector3.up*.072f,Vector3.up*.0725f,new Vector3(.081f,.145f,.081f));
                var bottom=Part(b.bodies[5],"Shaker");
                SetShape(bottom.transform,Revolve("Long tin",Shell(tin)),Metal(b,"Long tin",1));
                var shortShell=RecipeShape("Short",1.1f,5,26,8,29,112,37.4f);
                var top=Shell(shortShell);
                for(int k=0;k<top.Count;k++)top[k]=new Vector2(112-top[k].x,top[k].y);
                top.Reverse();
                SetShape(Part(b.items[20],"Short tin").transform,Revolve("Short tin",top),Metal(b,"Short tin",2));
                Object.DestroyImmediate(shortShell);
                b.lid.SetActive(false);b.cap.SetActive(false);
                b.spouts[5].localPosition=.15f*Vector3.up;
                Rig(b,5,"波士顿摇壶 · 下杯","按住左键，合盖摇酒，开盖倒酒",Vector3.up*.074f,Vector3.up*.075f,new Vector3(.078f,.15f,.078f));
                Rig(b,20,"波士顿摇壶 · 上杯","放到下杯上合盖",Vector3.up*.053f,Vector3.up*.056f,new Vector3(.072f,.112f,.072f));
                // One continuous double cone. Geometry, tick marks and cut-off share the same profile.
                float r=small.Width,R=large.Width;
                var shape=new List<Vector2>{
                    new Vector2(52,0),new Vector2(52,8),new Vector2(0,r),new Vector2(-.25f,r+.55f),
                    new Vector2(.15f,r+1.25f),new Vector2(2,r+.9f),new Vector2(48,10),
                    new Vector2(49,11.8f),new Vector2(50,12),new Vector2(60,12),new Vector2(61,11.8f),
                    new Vector2(62,11),new Vector2(122,R+.9f),new Vector2(124,R+1.3f),
                    new Vector2(124.3f,R+.65f),new Vector2(124,R),new Vector2(58,9),new Vector2(58,0)};
                var jigger=Part(b.bodies[4],"Jigger");b.measureMetal=jigger;
                var brass=Metal(b,"Graduated measure",3);
                brass.SetVector("_Marks",new Vector4(Mark(b,9,15),Mark(b,9,30),Mark(b,9,45),0));
                brass.SetVector("_Minor",new Vector4(124-Mark(b,10,10),124-Mark(b,10,15),124-Mark(b,10,20),0));
                SetShape(jigger.transform,Revolve("Double measure",shape),brass);
                b.spouts[4].localPosition=.124f*Vector3.up;
                Rig(b,4,"双头量酒器 · 30 / 60 mL","空杯点按选量，装酒后按住倒出",Vector3.up*.055f,Vector3.up*.062f,new Vector3(.041f,.124f,.041f));
                Rig(b,19,"霍桑滤冰器 · Hawthorne","放在摇壶或调酒杯口",Vector3.back*.083f,Vector3.back*.031f,new Vector3(.086f,.014f,.15f));
                var handle=b.items[19].gameObject.AddComponent<BoxCollider>();
                handle.center=Vector3.back*.111f;handle.size=new Vector3(.021f,.014f,.072f);
                SetShape(Part(b.items[19],"Coil").transform,StrainerMesh(),Metal(b,"Strainer",4));
            }finally{
                Object.DestroyImmediate(large);Object.DestroyImmediate(small);
                Object.DestroyImmediate(tin);Object.DestroyImmediate(mixing);
            }
        }
        static Mesh StrainerMesh(){
            var mesh=Ensure("Hawthorne.asset",()=>new Mesh());
            var verts=new List<Vector3>();var tris=new List<int>();
            // Millimetres. Parallel transport the ring frame along the spring.
            void Tube(int segments,int sides,float radius,Func<float,Vector3> path){
                Vector3 up=Vector3.up;
                for(int k=0;k<=segments;k++){
                    float t=(float)k/segments;
                    var p=path(t);var tangent=(path(t+.0001f)-path(t-.0001f)).normalized;
                    if(Mathf.Abs(Vector3.Dot(up,tangent))>.98f)up=Vector3.right;
                    var side=Vector3.Cross(tangent,up).normalized;
                    up=Vector3.Cross(side,tangent).normalized;
                    int start=verts.Count;
                    for(int j=0;j<sides;j++){
                        float a=j*(2*Mathf.PI/sides);
                        verts.Add((p+radius*(up*Mathf.Cos(a)+side*Mathf.Sin(a)))*.001f);
                        if(k==0)continue;
                        int l=start+j,r=start+(j+1)%sides;
                        tris.Add(l-sides);tris.Add(r-sides);tris.Add(l);
                        tris.Add(r-sides);tris.Add(r);tris.Add(l);
                    }
                }
            }
            void Arc(float radius,float height,float wire)=>Tube(80,8,wire,t=>new Vector3(Mathf.Sin(t*6.283185f)*radius,height,Mathf.Cos(t*6.283185f)*radius));
            Arc(39,1,1.85f);Arc(32,1,1.2f);Arc(22,1,1.25f);Arc(9,1,1.7f);
            Tube(600,6,.77f,t=>{
                float a=(t-.5f)*5.25f,w=t*2*Mathf.PI*60;
                float r=32+4.65f*Mathf.Cos(w);
                return new Vector3(Mathf.Sin(a)*r,4.65f*Mathf.Sin(w)-2,Mathf.Cos(a)*r);
            });
            for(int n=0;n<16;n++){
                float a=n*Mathf.PI/8;
                Tube(1,8,1.25f,t=>new Vector3(Mathf.Sin(a),.0f,Mathf.Cos(a))*(8+31*t)+Vector3.up);
            }
            for(int sign=-1;sign<=1;sign+=2){
                Tube(12,10,2.3f,t=>new Vector3(sign*(6+5*Mathf.Exp(-t*8)),1+5*t,-26-108*t));
                Tube(12,8,2,t=>new Vector3(sign*(37+13*t),1+2*t,8*Mathf.Sin(t*Mathf.PI)));
            }
            Tube(18,10,2.3f,t=>new Vector3(6*Mathf.Cos(t*Mathf.PI),6,-134-6*Mathf.Sin(t*Mathf.PI)));
            for(int n=0;n<4;n++)Tube(1,8,1.7f,t=>new Vector3(-6+12*t,2+n,-51-n*21));
            mesh.Clear();mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);return mesh;
        }
    }
}
