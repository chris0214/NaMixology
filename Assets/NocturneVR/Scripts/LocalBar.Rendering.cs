using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // One set of matched optical parameters on the shell, bulk, jet and liners.
        // These do not change the level solver, ingredient weights or thermal energy.
        private void SyncLens(){
            if(!cascade||!lustreOptics)return;
            Vector4 settings=new Vector4(Mathf.Max(.01f,filmDensity),meniscusMM,pathRefraction,contactBlend);
            if((settings-appliedLens).sqrMagnitude>.0000001f){
                appliedLens=settings;
                for(int j=0;j<7;j++)mats[j].SetVector("_Lustre",settings);
                for(int id=0;id<3;id++)lining[id].SetVector("_Lustre",settings);
                if(shell!=null)shell.SetVector("_Lustre",settings);
                flightMat.SetVector("_Lustre",settings);
            }
        }
        private void Show(){
            SyncLens();
            ShowContainers();
            float level=H(6);
            Vector4 tint=CupTint();
            ShowCup(level,tint);
            ShowIce(level,tint);
            if(!dynamicBar)ShowLegacyStream();
            ShowImpact(level,tint);
        }

        private void ShowContainers(){
            for(int i=0;i<4;i++){
                if(!held[i] && dirty==0)continue;
                Vector3 n=bodies[i].InverseTransformDirection(Vector3.up);
                float x=Mathf.Clamp(Mathf.Acos(Mathf.Clamp(n.y,-1,1))*57.29578f,0,179.99f);
                if(wareReady){
                    float ml=Vol(content[i]);
                    Vector4 stock=Vector4.zero;stock[i]=1;
                    PaintWare(mats[i],stock,n,WareHeight(i,n.y,ml),ml);
                    continue;
                }
                int row=(int)x;
                float a=Mathf.Clamp(Vol(content[i])*.04f,0,20.999f);
                int col=(int)a;
                int k=row*22+col;
                float h=Mathf.Lerp(Mathf.Lerp(bottleCuts[k],bottleCuts[k+1],a-col),
                    Mathf.Lerp(bottleCuts[k+22],bottleCuts[k+23],a-col),x-row);
                mats[i].SetFloat("_Milk",velvetMenu?milkMask[i]*creamScatter:0);
                if(studioMode){
                    Vector4 pure=Vector4.zero;pure[i]=1;
                    mats[i].SetFloat("_CustomDrink",1);SetOptics(mats[i],pure);
                }
                mats[i].SetFloat("_Amount",Vol(content[i]));
                mats[i].SetVector("_Plane",new Vector4(n.x,n.y,n.z,h));
                mats[i].SetVector("_BarTint",Transmission(content[i]));
            }
            for(int j=4;j<6;j++){
                if(benchReady)continue;
                float amount=Amount(j);
                fluids[j].enabled=amount>.05f && !(j==5&&sealedTin);
                if(!fluids[j].enabled)continue;
                float h=H(j);
                fluids[j].transform.localPosition=new Vector3(0,h,0);
                float size=j==4?.0164f+(h-.05f)*.45f:.06f+h*.156f;
                if(cascade){
                    size=2*InnerRadius(j,h);
                    if(lustreOptics)mats[j].SetVector("_Bowl",new Vector4(.5f*size,h-(j==4?.05f:.004f),j==4?.23131f:.08216f,Rim(j)-h));
                }
                fluids[j].transform.localScale=new Vector3(size,.001f,size);
                mats[j].SetVector("_BarTint",Transmission(content[j]));
                if(studioMode)SetOptics(mats[j],content[j]/amount);
            }
            dirty=0;
        }

        private void ShowCup(float hCup,Vector4 transmission){
            Vector3 norm=faceNormal;
            if(!dynamicBar){
                Vector3 up=bodies[6].InverseTransformDirection(Vector3.up);
                norm=new Vector3(up.x+slosh.x,Mathf.Max(.78f,up.y),up.z+slosh.z).normalized;
            }
            Material cup=mats[6];
            Vector4 plane=new Vector4(norm.x,norm.y,norm.z,dynamicBar?faceD:hCup*norm.y);
            cup.SetVector("_Plane",plane);
            cup.SetFloat("_Amount",glassMl);
            cup.SetFloat("_Milk",velvetMenu?creamScatter:0);
            Vector4 ratio=content[6]/Mathf.Max(.001f,glassMl);
            glassAlcohol=Vector4.Dot(alcohol,ratio);
            SetOptics(cup,ratio);
            if(studioMode&&waterMl>0)cup.SetFloat("_IOR",Mathf.Clamp(Vector4.Dot(indexIOR,ratio)+1.333f*(1-Strength()),1.001f,1.6f));
            if(velvetMenu)cup.SetFloat("_CreamFraction",Vector4.Dot(ratio,milkMask));
            if(fizzRenderer!=null){
                float fizzPower=Mathf.Clamp01(2.15f*gasMl/Mathf.Max(40,glassMl))*carbonation;
                bool visible=velvetMenu && glassMl>4 && fizzPower>.012f;
                fizzRenderer.enabled=visible;
                if(visible){
                    Vector3 centre=bodies[6].InverseTransformPoint(items[8].position);
                    fizz.SetVector("_Orb",new Vector4(centre.x,centre.y,centre.z,dock[0]?iceRadius:0));
                    fizz.SetVector("_Fizz",new Vector4(time,fizzPower,turn,spin));
                    fizz.SetVector("_LevelPlane",plane);
                }
            }
            cup.SetVector("_Ripples",new Vector4(splashPos.x,splashPos.z,agitation+spin*.22f,time));
            if(dynamicBar){
                float fade=1-Mathf.SmoothStep(0,1,(time-rippleLast-.04f)/.42f);
                cup.SetVector("_PourFront",new Vector4(ripplePoint.x,ripplePoint.z,
                    rippleDrive*pourRipple*fade,Mathf.Max(0,time-rippleBorn)));
            }
            cup.SetVector("_Eddy",new Vector4(load,turn,spin,time));
            cup.SetVector("_BarTint",transmission);
            if(lustreOptics&&cascade&&shell!=null){
                float ior=studioMode?Mathf.Clamp(Vector4.Dot(indexIOR,ratio)+1.333f*waterMl/Mathf.Max(.001f,glassMl),1.001f,1.6f):1.358f;
                shell.SetVector("_ContactPlane",plane);
                shell.SetVector("_ContactInfo",new Vector4(ior,glassMl,waveStep!=null?1:0,hCup));
                shell.SetVector("_ContactTint",transmission);
            }
            cup.SetVector("_Activity",new Vector4(agitation,foam,upset,shake));
            // The six-band renderer is only used without the full volume.
            if(!gridReady){
                float strength=Strength();
                cup.SetVector("_Feed",dyeIn);
                cup.SetVector("_CellA",Dye(bands[0])*strength);
                cup.SetVector("_CellB",Dye(bands[1])*strength);
                cup.SetVector("_CellC",Dye(bands[2])*strength);
                cup.SetVector("_CellD",Dye(bands[3])*strength);
                cup.SetVector("_CellE",Dye(bands[4])*strength);
                cup.SetVector("_CellF",Dye(bands[5])*strength);
            }
        }

        private void ShowIce(float hCup,Vector4 transmission){
            Vector3 c=items[8].position;
            float r=dock[0]?iceRadius:0;
            if(pieces[0]>0)FloatServing(6,hCup,glassMl>.001f?bodies[6].position.y+hCup:-1000,mats[6],transmission);
            else mats[6].SetVector("_IceA",new Vector4(c.x,c.y,c.z,r));
            ice.SetFloat("_Level",dock[0]?bodies[6].position.y+hCup:-20);
            if(dynamicBar){
                // Keep the water line and refraction samples in cup space while the ice spins.
                Vector3 normal=bodies[6].TransformDirection(faceNormal);
                float offset=Vector3.Dot(normal,bodies[6].position)+faceD;
                ice.SetVector("_WetPlane",dock[0]&&glassMl>.001f?new Vector4(normal.x,normal.y,normal.z,offset):Vector4.zero);
                if(dock[0]){
                    ice.SetVector("_CupRight",bodies[6].right);
                    ice.SetVector("_CupUp",bodies[6].up);
                    ice.SetVector("_CupFront",bodies[6].forward);
                    ice.SetVector("_BallCell",new Vector4(orb.x,orb.y,orb.z,iceRadius*2));
                }
            }
            ice.SetVector("_Bourbon",transmission);
        }

        private void ShowLegacyStream(){
            bool flowing=source>=0;
            stream.enabled=lastSource>=0 && (flowing||time-stopFlow<fall+pinch);
            if(stream.enabled){
                jet.SetVector("_Lip",new Vector4(lip.x,lip.y,lip.z,radius));
                jet.SetVector("_Target",new Vector4(tip.x,tip.y,tip.z,fall));
                jet.SetVector("_Travel",new Vector4(flowing?0:Mathf.Clamp01((time-stopFlow)/fall),Mathf.Clamp01((time-firstFlow)/fall),time,lastSource+pourSeed));
                float elapsed=flowing?-1:time-stopFlow;
                if(!flowing&&held[lastSource]&&elapsed<=pinch){
                    Vector3 axis=bodies[lastSource].up;
                    Vector3 lower=Vector3.ProjectOnPlane(Vector3.down,axis).normalized;
                    // A slowing meniscus wets the outer edge before detaching.
                    float crawl=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed*21));
                    Vector3 mouth=spouts[lastSource].position+lower*(lastSource==4?.0227f:lastSource==5?.016f:.0106f);
                    if(lastSource<4){
                        float roll=Mathf.SmoothStep(-.00135f,.00058f,Mathf.InverseLerp(.32f,.82f,elapsed/pinch));
                        mouth+=(lower*.00478f+axis*roll)*crawl;
                    }
                    threadRoot=lip+Vector3.ClampMagnitude(mouth-lip,.031f);
                }
                jet.SetVector("_Width0",new Vector4(widths[0],widths[1],widths[2],widths[3]));
                jet.SetVector("_Width1",new Vector4(widths[4],widths[5],widths[6],widths[7]));
                jet.SetVector("_Width2",new Vector4(widths[8],widths[9],widths[10],widths[11]));
                jet.SetVector("_ThreadRoot",new Vector4(threadRoot.x,threadRoot.y,threadRoot.z,(flowing?time:stopFlow)-widthTime));
                jet.SetVector("_Finish",new Vector4(elapsed,thread,pinch,leadSize));
                jet.SetVector("_BarTint",streamTint);
                jet.SetFloat("_Body",jetViscosity);
                jet.SetFloat("_Cream",jetCream*creamScatter);
                if(studioMode){jet.SetFloat("_CustomDrink",1);SetOptics(jet,jetMix);}
            }
        }

        private void ShowImpact(float hCup,Vector4 transmission){
            // The 48 x 48 surface receives the impact directly. No crown above the glass.
            impactFx.enabled=!dynamicBar && glassMl>.08f && (agitation>.022f||foam>.018f) && splashes>.001f;
            ice.SetVector("_Strike",Vector4.zero);
            bubbles.enabled=impactFx.enabled && foam>.018f;
            if(impactFx.enabled){
                float contact=hCup;
                if(dynamicBar&&faceNormal.y>.18f)
                    contact=Mathf.Clamp((faceD-faceNormal.x*splashPos.x-faceNormal.z*splashPos.z)/faceNormal.y,.014f,.092f);
                Vector3 hit=bodies[6].TransformPoint(new Vector3(splashPos.x,contact,splashPos.z));
                Vector3 c=items[8].position;
                Vector3 diff=hit-c;diff.y=0;
                float y=hit.y;
                if(dock[0] && diff.sqrMagnitude<iceRadius*iceRadius)hit.y=Mathf.Max(y,c.y+Mathf.Sqrt(iceRadius*iceRadius-diff.sqrMagnitude));
                if(hit.y>y){
                    ice.SetVector("_Strike",new Vector4(hit.x,hit.y,hit.z,agitation));
                    ice.SetVector("_Film",new Vector4(strikeTint.x,strikeTint.y,strikeTint.z,time));
                }
                Vector3 origin=bodies[6].position;
                Vector4 centre=new Vector4(hit.x,hit.y,hit.z,y);
                Vector4 pulse=new Vector4(time,agitation*splashes,foam,upset);
                Vector4 bend=new Vector4(diff.x,diff.z,hit.y-y,origin.y);
                if(bubbles.enabled)BindImpact(air,origin,centre,pulse,bend,transmission);
                BindImpact(burst,origin,centre,pulse,bend,Vector4.Lerp(transmission,strikeTint,load));
            }
        }

        private void BindImpact(Material mat,Vector3 origin,Vector4 centre,Vector4 pulse,Vector4 bend,Vector4 tint){
            mat.SetVector("_Cup",origin);
            mat.SetVector("_Centre",centre);
            mat.SetVector("_Pulse",pulse);
            mat.SetVector("_Deflect",bend);
            mat.SetVector("_BarTint",tint);
        }
    }
}
