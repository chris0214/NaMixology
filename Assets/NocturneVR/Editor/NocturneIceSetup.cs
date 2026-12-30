using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace NocturneVR {
    public sealed partial class NocturneWareSetup {
        // Rounded stock, baked once into shared meshes rather than a scene full of chip objects.
        sealed partial class Stock {
            readonly List<Vector3> points=new List<Vector3>(),normals=new List<Vector3>();
            readonly List<int> tris=new List<int>();
            public void Block(Vector3 center,Vector3 size,Quaternion rot,float bevel,int steps=3){
                Vector3 r=size*.5f,core=r-Vector3.one*bevel;
                for(int face=0;face<6;face++){
                    int a=face%3,b=(a+1)%3,c=(a+2)%3;
                    float sign=face<3?1:-1;
                    for(int j=0;j<=steps;j++)for(int i=0;i<=steps;i++){
                        Vector3 p=Vector3.zero;
                        p[a]=sign*r[a];p[b]=sign*r[b]*(2f*i/steps-1);p[c]=r[c]*(2f*j/steps-1);
                        Vector3 q=Vector3.Min(core,Vector3.Max(-core,p));
                        Vector3 n=(p-q).normalized;
                        if(steps==1){n=Vector3.zero;n[a]=sign;}
                        int v=points.Count;
                        points.Add(center+rot*(steps==1?p:q+n*bevel));normals.Add(rot*n);
                        if(i==0||j==0)continue;
                        tris.Add(v-steps-2);tris.Add(v-steps-1);tris.Add(v);
                        tris.Add(v-steps-2);tris.Add(v);tris.Add(v-1);
                    }
                }
            }
            public Mesh Bake(string key){
                var mesh=Ensure(key+".asset",()=>new Mesh());
                mesh.Clear();mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetTriangles(tris,0);
                mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);return mesh;
            }
        }
        static Mesh Lathe(string name,params float[] profile){
            var list=new List<Vector2>();
            for(int i=0;i<profile.Length;i+=2)list.Add(new Vector2(profile[i],profile[i+1]));
            return Revolve(name,list);
        }
        static Material Fixture(LocalBar b,string name,int kind){
            var mat=Ensure(name+".mat",()=>new Material(Shader.Find("NocturneVR/Ice Station")));
            mat.SetFloat("_Kind",kind);mat.SetFloat("_Pulse",0);
            mat.SetTexture("_Studio",b.fluids[0].sharedMaterial.GetTexture("_Studio"));
            EditorUtility.SetDirty(mat);return mat;
        }
        static MeshRenderer Fit(Transform root,string name,Vector3 pos,Mesh mesh,Material mat){
            var r=Part(root,name);r.transform.localPosition=pos;
            SetShape(r.transform,mesh,mat);return r;
        }
        static Vector3 IceBin(int kind){return new Vector3(-1.158f+.166f*kind,0,.062f);}
        static void InstallIceStation(LocalBar b){
            if(b.items.Length==23){
                Array.Resize(ref b.items,32);Array.Resize(ref b.feet,32);
                Array.Resize(ref b.held,32);Array.Resize(ref b.serviceIce,13);
                var tool=Duplicate(b,8,23,new Vector3(-.922f,0,-.115f));
                tool.name="Ice tongs";tool.Find("Ice sphere").name="Spring";
                for(int i=0;i<8;i++){
                    var pos=IceBin(i/4)+new Vector3(i%2==0?-.027f:.027f,.112f,i%4<2?-.024f:.024f);
                    var ice=Duplicate(b,8,24+i,pos);
                    ice.name=(i<4?"Cube ":"Crushed ")+(1+i%4);
                    ice.Find("Ice sphere").name="Ice portion";
                }
            }
            if(b.items.Length!=32)throw new InvalidOperationException("Invalid ice station layout");
            var steel=Metal(b,"Ice tongs",4);
            var grip=Fixture(b,"Brass edging",4);
            var barrel=Lathe("Double wall",0,0,0,52,2,57,7,58,9,56,100,68,103,70,107,70,109,68,109,64,107,63,15,52,13,0);
            var lip=Lathe("Bin rim",101,68,102,70,105,71,109,70,110,68,110,64,109,63,107,63,107,67,101,68);
            for(int j=0;j<2;j++){
                var tub=Fit(b.transform,j==0?"Cube well":"Crushed well",IceBin(j),barrel,Fixture(b,j==0?"Cube bucket":"Chip bucket",5+j));
                Fit(tub.transform,"Rolled rim",Vector3.zero,lip,grip);
                var bulk=new Stock();
                int n=j==0?2:4;
                float pitch=j==0?.021f:.0121f;
                for(int x=-n;x<=n;x++)for(int z=-n;z<=n;z++){
                    if(x*x+z*z>n*n+1)continue;
                    float a=x*137+z*37;
                    bulk.Block(new Vector3(x*pitch,.087f+.002f*Mathf.Sin(a),z*pitch),
                        new Vector3(pitch,.018f,pitch),Quaternion.Euler(a%23,a,a%31),.0016f,j==0?3:1);
                }
                Fit(tub.transform,"Chilled bed",Vector3.zero,bulk.Bake("Bed "+j),Fixture(b,"Frosted stock",7));
            }
            var cube=new Stock();cube.Block(Vector3.zero,Vector3.one,Quaternion.identity,.09f,6);
            var chips=new Stock();
            for(int k=0;k<11;k++){
                float a=k*2.39996f,r=k==10?0:k<6?.34f:.27f;
                chips.Block(new Vector3(Mathf.Cos(a)*r,k==10?.21f:k<6?-.18f:.105f,Mathf.Sin(a)*r),
                    new Vector3(.31f,.34f,.29f),Quaternion.Euler(k*37,k*21,k*53),.046f);
            }
            Mesh solid=cube.Bake("Cut cube"),crushed=chips.Bake("Ice chips");
            for(int i=0;i<8;i++){
                bool cut=i<4;int slot=24+i;
                var mat=Finish("Ice stock "+i,b.iceRenderer.sharedMaterial);
                mat.SetFloat("_Cut",cut?1:2);mat.SetFloat("_Cloud",cut?.63f:1f);
                mat.SetFloat("_Level",-1000);
                var r=Fit(b.items[slot],"Ice portion",Vector3.zero,cut?solid:crushed,mat);
                r.transform.localScale=Vector3.one*.0255f;
                b.serviceIce[i+5]=r;b.feet[slot].enabled=false;
                Rig(b,slot,cut?"方冰 · Cube":"碎冰 · Crushed","在杯口或壶口松手",Vector3.zero,Vector3.zero,Vector3.one*.031f);
            }
            var t=b.items[23];
            Rig(b,23,"冰夹 · Tongs","对准冰块或杯口按住，松开落冰",Vector3.up*.125f,Vector3.up*.09f,new Vector3(.042f,.178f,.022f));
            var spring=new Stock();
            spring.Block(Vector3.zero,new Vector3(.023f,.014f,.018f),Quaternion.identity,.004f);
            Fit(t,"Spring",Vector3.up*.175f,spring.Bake("Spring"),grip);
            for(int j=0;j<2;j++){
                int sign=j==0?-1:1;
                var arm=new Stock();
                arm.Block(new Vector3(sign*.016f,-.071f,0),new Vector3(.0035f,.15f,.016f),Quaternion.Euler(0,0,sign*6),.0013f);
                arm.Block(new Vector3(sign*.024f,-.157f,0),new Vector3(.004f,.033f,.023f),Quaternion.identity,.0016f);
                for(int k=0;k<4;k++)arm.Block(new Vector3(sign*.0215f,-.15f-.0065f*k,0),new Vector3(.004f,.0026f,.022f),Quaternion.identity,.001f);
                var jaw=Fit(t,"Jaw "+j,Vector3.up*.174f,arm.Bake("Jaw "+j),steel);
                if(j==0)b.leftJaw=jaw.transform;else b.rightJaw=jaw.transform;
            }
            InstallPads(b,steel,grip);
        }
        static void InstallPads(LocalBar b,Material steel,Material brass){
            var plinth=Lathe("Station plinth",-22,0,-22,69,-20,74,-17,76,-5,76,-2,75,0,72,0,67,-2,65,-13,63,-14,0);
            var trim=Lathe("Station trim",-7,75,-6,76.5f,-4,76.5f,-3,75,-7,75);
            var insert=Lathe("Icon disc",-13,0,-13,65,-11,65,-10,64,-10,0);
            var rails=new Stock();var jets=new Stock();
            for(int j=0;j<12;j++){
                var rot=Quaternion.Euler(0,30*j,0);
                rails.Block(rot*new Vector3(.043f,-.003f,0),new Vector3(.047f,.006f,.005f),rot,.0015f);
                jets.Block(rot*new Vector3(.029f,.035f,0),new Vector3(.0018f,.079f,.0018f),rot*Quaternion.Euler(0,0,-29),.00075f);
                jets.Block(rot*new Vector3(.05f,.079f+.006f*Mathf.Sin(j*27),0),new Vector3(.0027f,.005f,.0027f),rot,.001f);
            }
            b.carePads=new Renderer[3];
            for(int j=0;j<3;j++){
                string title=new[]{"Drain","Rinse","Return"}[j];
                var body=Fit(b.transform,title+" base",new Vector3(.848f+.166f*j,.022f,-.182f),plinth,steel);
                Fit(body.transform,"Inlay",Vector3.zero,trim,brass);
                var pad=Fit(body.transform,title,Vector3.zero,insert,Fixture(b,title,j));
                b.carePads[j]=pad;
                if(j==0)Fit(body.transform,"Grate",Vector3.zero,rails.Bake("Drain grille"),steel);
                if(j==1){
                    var spokes=new Stock();
                    for(int k=0;k<6;k++){
                        var rot=Quaternion.Euler(0,60*k+30,0);
                        spokes.Block(rot*new Vector3(.039f,.0003f,0),new Vector3(.057f,.004f,.004f),rot,.001f);
                    }
                    Fit(body.transform,"Rim supports",Vector3.zero,spokes.Bake("Rinser rack"),steel);
                    var head=Lathe("Rinser",-10,0,-10,13,-6,14,4,9,7,17,11,17,13,14,13,0);
                    Fit(body.transform,"Nozzle",Vector3.zero,head,brass);
                    b.rinseJets=Fit(body.transform,"Spray",Vector3.zero,jets.Bake("Rinse jets"),Fixture(b,"Wash spray",3)).transform;
                    b.rinseJets.gameObject.SetActive(false);
                }
            }
            Debug.Log("INTERACTION Ice station installed, 32 pickups, 13 service portions, 3 care pads");
        }
    }
}
