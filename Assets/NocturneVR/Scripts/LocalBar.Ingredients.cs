using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        private float Vol(Vector4 v){return v.x+v.y+v.z+v.w;}
        public Vector4 ReadAmount(int index){return content[index];}
        public Vector4 ReadBand(int index){return bands[index];}
        public bool Attached(int slot){
            if(slot>=32&&slot<64)return gardenReady&&onCup[slot-32]>=0;
            if(IsSmallIce(slot))return wareReady&&iceOwner[IceIndex(slot)]>=0;
            if(slot==19)return filterOn>=0;
            if(slot==20)return sealedTin;
            if(slot<8||slot>11)return false;
            return dock[slot-8]||(wareReady&&slot>8&&decoration[slot-9]>=12);
        }
        public float InFlight(){
            float ml=Vol(bead);int n=head;
            if(dynamicBar){
                for(int k=0;k<packetCount;k++)ml+=Vol(dyeJet[k])+waterJet[k];
                return ml+beadWater+wallMl;
            }
            while(n!=tail){ml+=Vol(packet[n]);n=(n+1)%48;}
            return ml;
        }
        private Vector4 Dye(Vector4 p){
            float sum=Mathf.Max(.00001f,Vol(p));Vector4 o=Vector4.zero;
            for(int i=0;i<4;i++)o+=dyes[i]*(p[i]/sum);
            return o;
        }
        private Vector4 Transmission(Vector4 v){
            Vector4 a=Dye(v);
            return new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),1);
        }
        // One set of six half-float targets per station, eight XZ slices per row.
        // The texture width selects the quality, so unused tiers need no allocation.
        [Header("3D liquid • PC")]
        public bool useVolume=true;
        [Range(.25f,2)] public float plumeSpeed=1;
        [Range(0,2)] public float volumeContrast=1;
        [Range(1,6)] public int pressurePairs=3;
        [Range(0,2)] public float curlStrength=1;
        [Header("Viscosity  |  Amber, Ruby, Lagoon, Iris")]
        [Range(0,1)] public float amberViscosity=.085f;
        [Range(0,1)] public float rubyViscosity=.88f;
        [Range(0,1)] public float lagoonViscosity=.42f;
        [Range(0,1)] public float irisViscosity=.055f;
        [Header("Light inside the glass")]
        [Range(0,2)] public float silkRefraction=1f;
        [Range(0,2)] public float transmittedLight=1f;
        [Header("Velvet  |  Coffee, Grenadine, Cream, Soda")]
        public bool velvetMenu;
        // Packed by the editor. Udon reads only values, never editor assets.
        [Header("Nocturne Studio  |  four independent ingredients")]
        public bool studioMode;
        public string[] ingredientNames=new string[4];
        public Renderer[] studioLabels;
        public Color[] studioColors;
        public Vector4 recipeMl, alcohol, body, haze, gas, settling, spread, indexIOR;
        public Vector4 glow;
        public float glassAlcohol;
        private Vector4 milkMask,sinkMask,gasMask;
        private Vector4 jetMix;
        private Vector4 syrupLeft;
        private void ResolveTraits(){
            milkMask=studioMode?haze:new Vector4(0,0,1,0);
            sinkMask=studioMode?settling:new Vector4(0,1,0,0);
            gasMask=studioMode?gas:new Vector4(0,0,0,1);
        }
        private void SetOptics(Material mat,Vector4 ratios){
            if(!studioMode)return;
            mat.SetFloat("_IOR",Mathf.Clamp(Vector4.Dot(indexIOR,ratios),1.001f,1.6f));
            Vector4 light=Vector4.zero;
            for(int i=0;i<4;i++){
                float power=glow[i]*ratios[i];
                if(power>.0001f){
                    Vector4 a=dyes[i];
                    light+=new Vector4(Mathf.Exp(-a.x),Mathf.Exp(-a.y),Mathf.Exp(-a.z),0)*power;
                }
            }
            mat.SetVector("_StudioGlow",light);
        }
        [Range(0,2)] public float syrupSink=1;
        [Range(0,2)] public float creamScatter=1;
        [Range(0,2)] public float carbonation=1;
        public Renderer fizzRenderer;
        private Material fizz;
        private float gasMl,jetCream,freeSyrup;
        private float jetViscosity;
        // Reference viscosity is an artist control at 20 C. The thermal ratios are
        // evaluated when the recipe changes, not on every simulation substep.
        public bool hasFinish;
        public Vector4 degrees,coating,drawLength;
        private Vector4 effective,dragCost;
        private Vector4 bead;
        private Vector3 lastHit;
        private float pinch,leadSize,thread;
        private Vector3 threadRoot;
        // Retain the recent nozzle radii; thin sections travel down the stream.
        private float[] widths=new float[13];
        private float widthTime;
        private void TrackRadius(bool start){
            if(start){
                for(int j=0;j<13;j++)widths[j]=radius;
                widthTime=time;return;
            }
            for(int k=0;k<3&&time-widthTime>=.025f;k++){
                for(int i=12;i>0;i--)widths[i]=widths[i-1];
                widthTime+=.025f;
                widths[0]=Mathf.Lerp(widths[0],radius,Mathf.Clamp01(.025f/(time-widthTime+.025f)));
            }
        }
        private float[] crest=new float[16],age=new float[16];
        private Vector2[] circle=new Vector2[16];
        private float filmLive;
        private void Calibrate(){
            Vector4 input=studioMode?body:new Vector4(amberViscosity,rubyViscosity,lagoonViscosity,irisViscosity);
            for(int i=0;i<4;i++){
                float b=Mathf.Clamp01(input[i]);
                float degreesC=studioMode&&hasFinish?Mathf.Clamp(degrees[i],0,50):20;
                float heat=Mathf.Exp((20-degreesC)*(.016f+.027f*b));
                // A bounded index for the solver, an unbounded resistance for the lip.
                effective[i]=Mathf.Clamp01(b*Mathf.Sqrt(heat));
                dragCost[i]=(2.0f*b*b+.09f*b)*heat;
            }
        }
        private float RateFactor(Vector4 mix){
            return 1/(1+Mathf.Max(0,Vector4.Dot(mix,dragCost)));
        }
        private void UpdateFilm(float dt){
            if(glassMl<.1f){filmLive=0;mats[6].SetVector("_Coat",Vector4.zero);return;}
            Vector4 mix=content[6]/glassMl;
            float visc=Mathf.Clamp01(Vector4.Dot(mix,effective));
            float stick=studioMode&&hasFinish?Mathf.Clamp01(Vector4.Dot(mix,coating)):.65f;
            float alc=Mathf.Clamp01(Vector4.Dot(mix,alcohol)*.025f);
            Vector3 up=bodies[6].InverseTransformDirection(Vector3.up);
            Vector2 slope=new Vector2(up.x+slosh.x,up.z+slosh.z)/Mathf.Max(.78f,up.y);
            float level=H(6);
            if(dynamicBar&&faceNormal.y>.18f){level=faceD/faceNormal.y;slope=new Vector2(faceNormal.x,faceNormal.z)/faceNormal.y;}
            float reach=0;
            float drain=.0012f/(.30f+stick*.72f+visc*.92f);
            float foamline=.0038f*agitation+.0065f*spin;
            for(int j=0;j<16;j++){
                float surface=Mathf.Clamp(level-.038f*Vector2.Dot(slope,circle[j]),.014f,.091f);
                float contact=Mathf.Min(.0905f,surface+foamline);
                float top=crest[j];
                if(top<=contact){
                    crest[j]=contact;age[j]=0;
                }else{
                    age[j]+=dt;
                    float u=Mathf.Clamp01((age[j]-(1.1f+3*stick+3*visc))/2.5f);
                    crest[j]=Mathf.Max(contact,top-dt*(drain+u*.009f));
                }
                reach=Mathf.Max(reach,crest[j]-surface);
            }
            filmLive=stick*reach;
            Material m=mats[6];
            m.SetVector("_Coat",new Vector4(filmLive>.00015f?stick:0,visc,alc,0));
            if(filmLive<=.00015f)return;
            for(int i=0;i<4;i++){
                int n=i*4;
                string edgeKey=i==0?"_EdgeA":i==1?"_EdgeB":i==2?"_EdgeC":"_EdgeD";
                string ageKey=i==0?"_AgeA":i==1?"_AgeB":i==2?"_AgeC":"_AgeD";
                m.SetVector(edgeKey,new Vector4(crest[n],crest[n+1],crest[n+2],crest[n+3]));
                m.SetVector(ageKey,new Vector4(age[n],age[n+1],age[n+2],age[n+3]));
            }
        }
        private void EndPour(){
            stopFlow=time;threadRoot=lip;
            float ml=Vol(bead);
            // Only liquid retained by the lip detaches after the ligament snaps.
            // The trailing end of the column drains continuously with no bead on it.
            leadSize=.001f*Mathf.Pow(ml*238.73f,1f/3f);
            float linger=.73f+.27f*Mathf.Sin(pourSeed*7.14f);
            pinch=.009f+.014f*jetViscosity+thread*(.065f+.062f*linger);
            if(ml>.000001f){
                int next=(tail+1)%48;
                if(next==head){content[source]+=bead;leadSize=0;}
                else{
                    packet[tail]=bead;to[tail]=destination;at[tail]=lastHit;
                    eta[tail]=time+fall+pinch;force[tail]=.11f;tail=next;
                }
            }
            bead=Vector4.zero;source=-1;destination=-1;lastFlow=0;dirty=1;
        }
        private Vector4 Viscosity(){return effective;}
    }
}
