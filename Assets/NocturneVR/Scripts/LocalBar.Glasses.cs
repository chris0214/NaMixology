using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // Four bottle profiles, then three serving glasses. All dimensions are metres.
        // Runtime reads plain arrays baked by NocturneWareSetup, never editor assets.
        [HideInInspector] public Vector4[] wareSize; // floor, rim, opening, brim mL
        [HideInInspector] public float[] wareCuts,wareRadii,wareShell,wareFlow,wareStock;
        [HideInInspector] public Renderer[] serviceLiquids,serviceIce;
        private bool wareReady,wareActive;
        private float wareIdle;
        private int receiverEnd=7;
        private Material[] serviceMat=new Material[3],cubeMat=new Material[13];
        private Vector3[] glassUp=new Vector3[3],glassLip=new Vector3[3],cubeScale=new Vector3[13];
        private Vector4[] glassWave=new Vector4[3],glassGradient=new Vector4[3];
        private Vector3[] glassTip=new Vector3[3];
        private float[] glassSpin=new float[3];
        private float[] glassPlane=new float[3],cubeMl=new float[13],glassHeat=new float[3];
        // Owners include the mixing tools. Compact serving rows let the stream
        // and heat solver visit only the pieces actually in this glass.
        private int[] iceOwner=new int[13],decoration=new int[3];
        private int[] pieces=new int[4],seated=new int[12];
        private const int IceLimit=3;
        private const float SmallDose=14.4f;
        private bool IsGlass(int s){return wareReady&&s>=12&&s<=14;}
        private float BottleStock(int s){return wareReady?wareStock[s]:FullBottle;}
        private float Nozzle(int s){return wareReady?wareSize[s].z:.0106f;}
        public float CupVolume(int s){return Amount(s);}
        public float CupWater(int s){return s==6?waterMl:cargo[s];}
        public float CupIce(int s){
            if(s==6)return dock[0]?iceMl:GlassIce(6);
            if(IsGlass(s))return GlassIce(s);
            return benchReady&&(s==5||s==18)?BenchIce(s):0;
        }
        public float CupTemperature(int s){
            if(s==6)return glassC;
            float ml=Amount(s);
            return ml>.001f?energy[s]/(3.85f*ml):roomC;
        }
        private void PrepareWare(){
            iceReady=items.Length==32;
            iceCount=iceReady?13:5;
            benchReady=(items.Length==23||iceReady)&&wareSize!=null&&wareSize.Length==11;
            wareReady=benchReady||(items.Length==18&&wareSize!=null&&wareSize.Length==7);
            if(!wareReady)return;
            receiverEnd=benchReady?19:15;
            if(benchReady)PrepareBench();
            for(int p=0;p<3;p++){
                serviceMat[p]=InstanceOf(serviceLiquids[p]);
                cubeMat[p]=InstanceOf(serviceIce[p]);
                cubeScale[p]=serviceIce[p].transform.localScale;
            }
        }
        private void ResetGlasses(){
            if(!wareReady)return;
            wareActive=false;wareIdle=0;
            for(int n=0;n<4;n++)pieces[n]=0;
            ClearIceSamples(mats[6]);
            for(int p=0;p<3;p++){
                int s=p+12;
                cargo[s]=energy[s]=0;content[s]=Vector4.zero;
                glassHeat[p]=roomC;
                iceOwner[p]=decoration[p]=-1;
                cubeMl[p]=SmallDose;
                items[15+p].gameObject.SetActive(true);
                serviceIce[p].transform.localScale=cubeScale[p];
                cubeMat[p].SetFloat("_Level",-1000);
                serviceLiquids[p].enabled=false;
                glassWave[p]=glassGradient[p]=Vector4.zero;glassSpin[p]=0;
                glassTip[p]=bodies[s].InverseTransformPoint(wandTip.position);
                ClearIceSamples(serviceMat[p]);
                rimLast[s]=bodies[s].position+bodies[s].up*Rim(s);rimUp[s]=bodies[s].up;
                SolveGlass(s);
            }
        }
        // 61 angles from vertical to inverted, 101 liquid volume fractions.
        private float WareHeight(int index,float cosine,float ml){
            float row=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*19.098593f;
            float col=100*Mathf.Clamp01(ml/wareSize[index].w);
            int r=Mathf.Min(59,(int)row),c=Mathf.Min(99,(int)col);
            int k=(index*61+r)*101+c;
            return Mathf.Lerp(Mathf.Lerp(wareCuts[k],wareCuts[k+1],col-c),
                Mathf.Lerp(wareCuts[k+101],wareCuts[k+102],col-c),row-r);
        }
        private float WareRadius(int index,float y){
            float u=128*Mathf.InverseLerp(wareSize[index].x,wareSize[index].y,y);
            int a=Mathf.Min(127,(int)u),k=index*129+a;
            return Mathf.Lerp(wareRadii[k],wareRadii[k+1],u-a);
        }
        private float WareOuter(int index,float y){
            float u=128*Mathf.Clamp01(y/wareSize[index].y);
            int a=Mathf.Min(127,(int)u),k=index*129+a;
            return Mathf.Lerp(wareShell[k],wareShell[k+1],u-a);
        }
        private float GlassIce(int s){
            int n=CupKey(s);
            float ml=0;
            for(int i=0;i<pieces[n];i++)ml+=cubeMl[seated[n*IceLimit+i]];
            return ml;
        }
        private float SmallRadius(int c){return .01554f*Mathf.Pow(cubeMl[c]/PieceDose(c),.33333334f);}
        private void SolveGlass(int s){
            int p=s-12;
            Vector3 n=bodies[s].InverseTransformDirection(Vector3.up);
            glassUp[p]=n;
            Vector3 low=new Vector3(-n.x,0,-n.z);
            glassLip[p]=Vector3.up*Rim(s)+(low.sqrMagnitude<1e-8f?Vector3.back:low.normalized)*Width(s);
            float ml=Amount(s);
            glassPlane[p]=WareHeight(p+4,n.y,ml+Mathf.Min(GlassIce(s),ml*2));
        }
        private float GlassOutflow(int s){
            if(!held[s]||Amount(s)<.001f)return 0;
            int p=s-12;
            float over=glassPlane[p]-Vector3.Dot(glassLip[p],glassUp[p]);
            if(over<.00012f)return 0;
            float width=Mathf.Min(.047f,2*Mathf.Sqrt(2*Width(s)*over));
            float visc=Vector4.Dot(content[s],effective)/Amount(s);
            return Mathf.Min(235,410000*width*over*Mathf.Sqrt(19.62f*over))*wareFlow[p+4]/(1+1.9f*visc);
        }
        private void GlassImpact(int s,Vector3 point,float accepted,float speed,Vector4 newDose){
            int p=s-12;
            Vector3 pos=bodies[s].InverseTransformPoint(point);
            // The average recipe remains the mass ledger. Store only the
            // optical difference between recently added and older liquid.
            float ml=Amount(s);
            float portion=accepted/Mathf.Max(.001f,ml);
            if(ml-accepted>.05f){
                Vector4 contrast=Dye(newDose)*(Vol(newDose)/accepted)-Dye(content[s])*(Vol(content[s])/ml);
                float settle=Vector4.Dot(sinkMask,newDose)/accepted;
                glassGradient[p]=glassGradient[p]*(1-portion)+contrast*(portion*Mathf.Lerp(1.65f,-1.65f,settle));
            }else glassGradient[p]=Vector4.zero;
            float amp=pourRipple*Mathf.Clamp01(speed*(.16f+.74f*Mathf.Min(1,accepted*1.4f)));
            glassWave[p]=new Vector4(pos.x,pos.z,Mathf.Max(amp,glassWave[p].z),glassWave[p].z<.001f?0:glassWave[p].w);
        }
        private void PaintWare(Material mat,Vector4 mix,Vector3 n,float level,float ml){
            mat.SetFloat("_Amount",ml);
            mat.SetVector("_Plane",new Vector4(n.x,n.y,n.z,level));
            float strength=Mathf.Clamp01(Vol(mix));
            Vector4 a=Dye(mix)*strength;
            mat.SetVector("_BarTint",new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),1));
            mat.SetFloat("_Milk",velvetMenu?Vector4.Dot(milkMask,mix)*creamScatter:0);
            if(studioMode){
                mat.SetFloat("_CustomDrink",1);
                SetOptics(mat,mix);
                mat.SetFloat("_IOR",Mathf.Clamp(Vector4.Dot(indexIOR,mix)+(1-strength)*1.333f,1.001f,1.6f));
            }
        }
        private void UndockWare(int s){
            if(IsSmallIce(s)){
                int c=IceIndex(s);
                int g=iceOwner[c];
                if(g==6||IsGlass(g)){
                    int n=CupKey(g),row=n*IceLimit;
                    for(int i=0;i<pieces[n];i++)if(seated[row+i]==c){
                        pieces[n]--;
                        for(int j=i;j<pieces[n];j++)seated[row+j]=seated[row+j+1];
                        break;
                    }
                    ClearIceSamples(g==6?mats[6]:serviceMat[g-12]);
                    dirty=1;
                }
                iceOwner[c]=-1;cubeMat[c].SetFloat("_Level",-1000);
            }else if(s>=9&&s<=11)decoration[s-9]=-1;
        }
        private bool DockWare(int s){
            if(s<9||(s>=12&&!IsSmallIce(s)))return false;
            int best=-1;float near=1;
            for(int p=0;p<3;p++){
                int g=12+p;
                Vector3 pos=bodies[g].InverseTransformPoint(items[s].position);
                float radius=Width(g)+(s>=15?.014f:.031f);
                if(pos.y<wareSize[p+4].x-.008f||pos.y>Rim(g)+.11f)continue;
                float dist=pos.x*pos.x+pos.z*pos.z;
                if(dist>=radius*radius||dist>=near)continue;
                if(s>=15&&!CanSeatIce(g,IceIndex(s)))continue;
                best=g;near=dist;
            }
            if(best<0)return false;
            if(s>=15)SeatIce(best,IceIndex(s));
            else decoration[s-9]=best;
            return true;
        }
        private void StirGlass(int s,float dt){
            int p=s-12;
            float target=0;
            if(held[7]){
                Vector3 pos=bodies[s].InverseTransformPoint(wandTip.position);
                Vector3 diff=(pos-glassTip[p])/dt;
                glassTip[p]=pos;
                float r=WareRadius(p+4,pos.y);
                if(pos.y>=wareSize[p+4].x&&Vector3.Dot(pos,glassUp[p])<glassPlane[p]+.004f&&pos.x*pos.x+pos.z*pos.z<r*r)
                    target=Mathf.Clamp((pos.x*diff.z-pos.z*diff.x)*190,-1,1);
            }
            glassSpin[p]=Mathf.Lerp(glassSpin[p],target,Mathf.Min(1,dt*(target==0?3:9)));
            float swirl=Mathf.Abs(glassSpin[p]);
            glassGradient[p]*=Mathf.Exp(-dt*(.055f+swirl*3.6f));
            if(swirl>.004f||glassGradient[p].sqrMagnitude>1e-6f)wareActive=true;
            if(swirl>.05f){
                Vector4 wave=glassWave[p];
                wave.x=wave.y=0;wave.z=Mathf.Max(wave.z,.42f*swirl*pourRipple);glassWave[p]=wave;
            }
        }
        private void CoolGlass(int s,float ml,float dt){
            int p=s-12;
            float seconds=dt*Mathf.Clamp(thermalSpeed,1,90);
            float capacity=3.85f*ml;
            float contact=Mathf.Clamp01(ml/115);
            glassHeat[p]+=(roomC-glassHeat[p])*(1-Mathf.Exp(-seconds*.0028f));
            float inv=1/108f+1/capacity;
            float flux=(glassHeat[p]-energy[s]/capacity)*(1-Mathf.Exp(-seconds*(.85f+3.2f*contact)*inv))/inv;
            energy[s]+=flux;glassHeat[p]-=flux/108f;
            if(pieces[p+1]>0)MeltServing(s,seconds,capacity,ml,2.1f+2*Mathf.Abs(glassSpin[p]));
        }
        private void ClearIceSamples(Material liquid){
            liquid.SetVector("_IceA",Vector4.zero);
            liquid.SetVector("_IceB",Vector4.zero);
            liquid.SetVector("_IceC",Vector4.zero);
        }
        // Wide bowls take one ring. Tall narrow glasses take a stack.
        // Test the actual profile, including the taper below the opening.
        private float IceSpread(int count,float r){
            return count==1?0:count==2?r*1.04f:r*1.19f;
        }
        private bool IceRingFits(int s,int count,float r){
            return InnerRadius(s,Rim(s)-1.28f*r)>=r+IceSpread(count,r);
        }
        private bool CanSeatIce(int s,int c){
            int n=CupKey(s);
            if(pieces[n]>=IceLimit||iceOwner[c]>=0||cubeMl[c]<=0||Tilt(s)<.55f||(s==6&&dock[0]))return false;
            float r=SmallRadius(c);
            for(int i=0;i<pieces[n];i++)r=Mathf.Max(r,SmallRadius(seated[n*IceLimit+i]));
            int count=pieces[n]+1;
            float floor=s==6?.014f:wareSize[s-8].x;
            if(Width(s)<r+.001f||Rim(s)-floor<2*r)return false;
            if(IceRingFits(s,count,r))return true;
            if(Rim(s)-floor<2*count*r)return false;
            for(int i=0;i<count;i++)if(InnerRadius(s,Rim(s)-(1.65f+2*i)*r)<r)return false;
            return true;
        }
        private void SeatIce(int s,int c){
            int n=CupKey(s);
            seated[n*IceLimit+pieces[n]]=c;
            pieces[n]++;
            iceOwner[c]=s;
            dirty=1;
        }
        // Cache the radii once per row. The optical sphere around a cube
        // is wider than the actual flat faces supporting the next cube.
        private float[] rowRadius=new float[IceLimit],halfHeight=new float[IceLimit];
        private void FloatServing(int s,float level,float wet,Material liquid,Vector4 tint){
            int n=CupKey(s),count=pieces[n],row=n*IceLimit;
            float r=0,height=0,foot=0;
            for(int i=0;i<count;i++){
                int slot=seated[row+i];
                rowRadius[i]=SmallRadius(slot);
                halfHeight[i]=rowRadius[i]*FootRatio(slot);
                height+=2*halfHeight[i];
                r=Mathf.Max(r,rowRadius[i]);
                foot=Mathf.Max(foot,halfHeight[i]);
            }
            bool stack=count>1&&!IceRingFits(s,count,r);
            float spread=stack?0:IceSpread(count,r);
            float floor=s==6?.014f:wareSize[s-8].x;
            float top=Rim(s)-(stack?height:.63f*foot);
            float y=stack?Mathf.Clamp(level-height+.35f*halfHeight[count-1],floor,top)
                :Mathf.Clamp(level-.65f*foot,floor+foot,top);
            // Raise the whole row above the bowl's sloping bottom even when dry.
            float offset=stack?.35f*halfHeight[0]:-.65f*foot;
            if(InnerRadius(s,y+offset)<spread+r){
                float low=y;
                y=top;
                for(int j=0;j<6;j++){
                    float mid=(low+y)*.5f;
                    if(InnerRadius(s,mid+offset)<spread+r)low=mid;else y=mid;
                }
            }
            Transform cup=bodies[s];
            for(int i=0;i<count;i++){
                int c=seated[row+i];
                float rad=rowRadius[i],a=6.2831853f*i/count;
                Vector3 centre=new Vector3(Mathf.Sin(a)*spread,y,Mathf.Cos(a)*spread);
                if(stack){
                    centre.y+=halfHeight[i];
                    y+=2*halfHeight[i];
                    float room=Mathf.Clamp(InnerRadius(s,centre.y)-1.25f*rad,0,.003f);
                    centre.x=i%2==0?-room:room;
                }
                Vector3 pos=cup.TransformPoint(centre);
                Transform item=items[IceSlot(c)];
                item.position=pos;
                item.rotation=stack?cup.rotation*Quaternion.AngleAxis(i*41-17,Vector3.up):cup.rotation;
                serviceIce[c].transform.localScale=cubeScale[c]*(rad/.01554f);
                liquid.SetVector(i==0?"_IceA":i==1?"_IceB":"_IceC",new Vector4(pos.x,pos.y,pos.z,rad));
                cubeMat[c].SetFloat("_Level",wet);
                cubeMat[c].SetVector("_Bourbon",tint);
            }
        }
        private void AdvanceGlasses(float dt){
            wareActive=false;
            for(int p=0;p<3;p++){
                int s=p+12;
                float ml=Amount(s);
                if(ml>Capacity(s)){
                    float excess=ml-Capacity(s),keep=1-excess/ml;
                    Spatter(bodies[s].TransformPoint(glassLip[p]),excess,Transmission(content[s]));
                    content[s]*=keep;cargo[s]*=keep;energy[s]*=keep;ml-=excess;
                }
                if(ml>.001f)StirGlass(s,dt);
                else{glassGradient[p]=glassWave[p]=Vector4.zero;glassSpin[p]=0;}
                if(chilling&&ml>.001f){
                    CoolGlass(s,ml,dt);ml=Amount(s);
                    if(pieces[p+1]>0||Mathf.Abs(CupTemperature(s)-roomC)>.02f)wareActive=true;
                }
                serviceLiquids[p].enabled=ml>.001f;
                if(ml<=.001f&&pieces[p+1]==0)continue;
                SolveGlass(s);
                if(pieces[p+1]>0){
                    Vector4 a=ml>.001f?Dye(content[s])*(Vol(content[s])/ml):Vector4.zero;
                    float wet=ml>.001f?bodies[s].position.y+glassPlane[p]:-1000;
                    FloatServing(s,WareHeight(p+4,1,ml+GlassIce(s)),wet,serviceMat[p],
                        new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),1));
                }
                if(ml<=.001f)continue;
                Vector4 pulse=glassWave[p];
                pulse.w+=dt;pulse.z*=Mathf.Exp(-dt*4.8f);
                glassWave[p]=pulse;
                if(pulse.z>.001f)wareActive=true;
                serviceMat[p].SetVector("_PourFront",pulse);
                serviceMat[p].SetVector("_Strata",glassGradient[p]);
                PaintWare(serviceMat[p],content[s]/ml,glassUp[p],glassPlane[p],ml);
            }
            for(int d=0;d<3;d++){
                int s=decoration[d];
                if(s<0)continue;
                Vector3 seat=seats[d+1];
                seat.x*=Width(s)/.0385f;seat.z*=Width(s)/.0385f;
                seat.y+=Rim(s)-.092f;
                items[9+d].position=bodies[s].TransformPoint(seat);
                items[9+d].rotation=bodies[s].rotation*Quaternion.Euler(turns[d+1]);
            }
            FollowGarden();
        }
    }
}
