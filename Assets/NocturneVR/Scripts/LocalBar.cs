using UnityEngine;
using UdonSharp;

namespace NocturneVR {
    // One local station. Slot 0..3 ingredients, 4 jigger, 5 tin, 6 glass,
    // 7 stirrer, 8..11 ice, citrus, mint and pick. 12..14 service glasses, 15..17 and 21..22 ice. 18 mixing glass, 19 Hawthorne, 20 short tin. 23 tongs, 24..27 cubes and 28..31 crushed ice. Metres, seconds and ml.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public partial class LocalBar : UdonSharpBehaviour {
        public Transform[] items;
        public Transform[] bodies;
        public Transform[] spouts;
        public Renderer[] fluids,feet;
        public Renderer stream,impactFx,bubbles,iceRenderer;
        public GameObject lid,cap;
        public Transform wandTip;
        public Vector4[] dyes;
        public Vector4 density;
        public Vector3[] seats;
        public Vector3[] turns;
        public float[] glassHeight;
        public float[] bottleCuts;
        public float rate=1f;
        public float splashes=1f;
        public float diffusion=.029f;
        public bool[] held=new bool[32];
        private bool[] dock=new bool[4];
        private bool[] useDown=new bool[6];
        private bool[] autoTip=new bool[6];
        private Vector3[] homes=new Vector3[32];
        private Quaternion[] rots=new Quaternion[32];
        private Material[] mats=new Material[7];
        private Material jet,burst,air,ice;
        private Vector4[] content=new Vector4[19];
        private Vector4[] bands=new Vector4[6];
        private Vector3 lastTin,lastVel,lastCup,slosh,oldTip;
        private float time,turn,spin,agitation,foam,stirRate,load,shake,stirEnergy;
        private float lastFlow,upset;
        private float pourSeed;
        private bool initialized;
        public float glassMl,tinMl,jiggerMl,spilled;
        public bool sealedTin;
        public int source=-1,destination=-1;
        public Vector3 landing;
        private Vector3 splashPos;
        private Vector4 dyeIn;
        private Vector4 strikeTint;
        private int dirty;
        // A short queue preserves travel time and the last drops after stopping.
        private float[] eta=new float[48];
        private Vector4[] packet=new Vector4[48];
        private Vector3[] at=new Vector3[48];
        private int[] to=new int[48];
        private float[] force=new float[48];
        private int head,tail;
        private int lastSource=-1;
        private float firstFlow,stopFlow,fall;
        private Vector3 lip,tip;
        private Vector4 streamTint;
        private float radius;
        [Header("Motion | surface and trajectories")]
        public Renderer motionRenderer;
        public Material waveStep;
        public RenderTexture[] waveBuffers;
        private Material flightMat;
        private bool dynamicBar;
        private Vector3 priorVelocity,filteredAccel,rockSpeed,orb,orbVelocity,rotationSpeed,iceKick;
        private Quaternion orbRotation;
        private float ringTime,waveLife,wetClock,impactWave,orbLife;
        private Vector3 faceNormal,lowPoint;
        private float faceD,overRim;
        private int waveIndex;
        public int rimHits;
        // Each live packet owns volume, momentum and thermal energy until impact.
        private Vector3[] posJet=new Vector3[96],velJet=new Vector3[96];
        private Vector4[] dyeJet=new Vector4[96],lineA=new Vector4[100],lineB=new Vector4[100],ink=new Vector4[100];
        private Vector4[] spots=new Vector4[14],spotInk=new Vector4[14];
        private float[] waterJet=new float[96],heatJet=new float[96],weightJet=new float[96],lagJet=new float[96];
        private int[] emitter=new int[96],seriesJet=new int[96],insideJet=new int[96];
        private Vector3[] rimLast=new Vector3[19],rimUp=new Vector3[19],rimNow=new Vector3[19];
        private float[] cargo=new float[19],energy=new float[19];
        private Vector3 oldLip,mouthSpeed;
        private float beadHeat,beadWater;
        private int packetCount,groupJet,spotNext,displayCount;
        private bool spotsChanged;
        [Header("Cascade | jigger, shaker and glass")]
        public Renderer[] wallSheets;
        [Range(.4f,1.8f)] public float wallSpread=1;
        [Range(.45f,1.8f)] public float wallSlide=1;
        [Range(.25f,1.6f)] public float wallGloss=1;
        [Header("Lustre | PC optics")]
        [HideInInspector] public bool lustreOptics;
        [Range(.3f,2.5f)] public float filmDensity=1;
        [Range(0,2)] public float meniscusMM=1.15f;
        [Range(0,1.65f)] public float pathRefraction=1;
        [Range(0,1)] public float contactBlend=1;
        [HideInInspector] public float wallMl;
        private Vector4 appliedLens;
        // Keep proxy and Udon field layouts identical, even for editor-only controls.
        private int previewSlot=-1;
        private float previewFlow;
#if UNITY_EDITOR && !COMPILER_UDONSHARP
        // The preview uses the same stream and landing queue, with an exact final dose.
        public void PreviewBase(Vector4 dose,int target=6){
            time=0;turn=0;previewSlot=-1;
            for(int i=0;i<4;i++)content[i][i]-=dose[i];
            if(target!=6){
                content[target]=dose;
                energy[target]=3.85f*Vector4.Dot(degrees,dose);
                wareActive=true;
            }else if(Vol(dose)>.001f)Deposit(dose,Vector3.zero,0);
            glassMl=Vol(content[6]);agitation=load=foam=0;dirty=1;
        }
        public float PreviewRate(int slot){
            Vector4 pure=Vector4.zero;pure[slot]=1;
            return 58*rate*RateFactor(pure);
        }
        public void PreviewDose(int slot,float ml,float dt){
            previewSlot=slot;previewFlow=ml/dt;
        }
        public void PreviewRefresh(){
            ResolveTraits();Calibrate();
            mats[6].SetVector("_HazeWeights",milkMask);
            transport.SetVector("_HazeWeights",milkMask);
            transport.SetVector("_BlendRates",spread);
            transport.SetVector("_IndexShift",indexIOR-Vector4.one*1.333f);
            for(int i=0;i<4;i++){
                string key=i==0?"_AbsA":i==1?"_AbsB":i==2?"_AbsC":"_AbsD";
                mats[6].SetVector(key,dyes[i]);ice.SetVector(key,dyes[i]);
            }
            streamTint=Transmission(jetMix);jetCream=Vector4.Dot(jetMix,milkMask);
            jetViscosity=Vector4.Dot(jetMix,body);if(chilling){lastStrength=-1;DiluteOptics();}dirty=1;Show();
        }
#endif
        private void Start(){Prepare();}
        private Material InstanceOf(Renderer r){
#if !COMPILER_UDONSHARP
            if(!Application.isPlaying)return r.sharedMaterial;
#endif
            return r.material;
        }
        public void Prepare(){
            if(initialized)return;
            initialized=true;
            PrepareWare();
            ConfigureGrip();PrepareGarden();
            for(int i=0;i<items.Length;i++){
                homes[i]=transform.InverseTransformPoint(items[i].position);
                rots[i]=Quaternion.Inverse(transform.rotation)*items[i].rotation;
            }
            for(int i=0;i<7;i++)mats[i]=InstanceOf(fluids[i]);
            jet=InstanceOf(stream);burst=InstanceOf(impactFx);air=InstanceOf(bubbles);ice=InstanceOf(iceRenderer);
            if(fizzRenderer!=null)fizz=InstanceOf(fizzRenderer);
            if(studioMode&&studioLabels!=null&&studioColors!=null){
                for(int i=0;i<studioLabels.Length&&i<studioColors.Length;i++){
                    if(studioLabels[i]!=null)InstanceOf(studioLabels[i]).color=studioColors[i];
                }
            }
            fullIce=iceRenderer.transform.localScale;
            ResetStation();
        }
        public override void Interact(){ResetStation();}
        public void ResetStation(){
            if(!initialized){Prepare();return;}
            if(carriedGarnish>0)return;
            for(int j=0;j<items.Length;j++)if(held[j])return;
            EndDesktopSip();refilledMl=Vector4.zero;refillPending=false;
            for(int i=0;i<items.Length;i++){
                Home(i);
                if(i<4){Vector4 v=Vector4.zero;v[i]=HasIngredient(i)?BottleStock(i):0;content[i]=v;dock[i]=false;refillClock[i]=-1;}
                else if(i<7)content[i]=Vector4.zero;
                if(i<6){bands[i]=Vector4.zero;useDown[i]=false;autoTip[i]=false;}
            }
            lastCup=items[6].position;lastTin=items[5].position;oldTip=wandTip.position;
            lastVel=slosh=splashPos=Vector3.zero;head=tail=0;source=destination=lastSource=-1;
            idleTime=glassMl=tinMl=jiggerMl=spilled=spin=turn=foam=agitation=shake=stirEnergy=0;
            load=upset=stirRate=lastFlow=0;
            sealedTin=false;lid.SetActive(false);cap.SetActive(false);
            stream.enabled=false;impactFx.enabled=false;bubbles.enabled=false;
            ResolveTraits();Calibrate();syrupLeft=Vector4.zero;glassAlcohol=0;
            bead=Vector4.zero;pinch=leadSize=thread=filmLive=0;
            mats[6].SetVector("_Coat",Vector4.zero);
            for(int j=0;j<16;j++){
                float a=j*.3926990817f;
                circle[j]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                crest[j]=age[j]=0;
            }
            gasMl=jetCream=freeSyrup=0;
            if(fizzRenderer!=null)fizzRenderer.enabled=false;
            ResetCold();GridReset();ResetMotion();ResetGlasses();ResetBench();ResetCare();ResetGarden();dirty=1;Show();
        }
        private void Home(int i){
            falling[i]=false;fallSpeed[i]=0;awayTime[i]=0;
            feet[i].transform.position=transform.TransformPoint(new Vector3(homes[i].x,.0004f,homes[i].z));
            feet[i].enabled=i<24;
            items[i].position=transform.TransformPoint(homes[i]);items[i].rotation=transform.rotation*rots[i];
            if(i<6){tiltAssist[i]=0;bodies[i].localRotation=Quaternion.identity;}
        }
        public void Grab(int i){
            Prepare();
            if(i>=32){TakeGarnish(i-32);return;}
            held[i]=true;
            if(iceReady)TakeFromStation(i);
            feet[i].enabled=false;
            if(i<4)refillClock[i]=-1;
            if(benchReady)GrabBench(i);
            falling[i]=false;awayTime[i]=0;
            if(i>=8&&i<12)dock[i-8]=false;
            if(wareReady)UndockWare(i);
            if(i==5){lastTin=items[5].position;lastVel=Vector3.zero;}
            if(i==7){
                oldTip=bodies[6].InverseTransformPoint(wandTip.position);
                if(wareReady)for(int p=0;p<3;p++)glassTip[p]=bodies[p+12].InverseTransformPoint(wandTip.position);
            }
        }
        public void ReleaseItem(int i){
            if(i>=32){PlaceGarnish(i-32);return;}
            held[i]=false;StopUse(i);
            if(i==guideSource){bodies[i].localPosition=Vector3.zero;guideSource=-1;}
            if(gardenReady&&DropOnDish(i)){dirty=1;return;}
            if(iceReady&&ServiceDrop(i)){dirty=1;return;}
            if(benchReady&&SeatTool(i)){dirty=1;return;}
            if(wareReady&&DockWare(i)){dirty=1;return;}
            if(iceReady&&(SeatRocks(i)||BinReturn(i))){dirty=1;return;}
            if(i>=8&&i<12){
                Vector3 p=bodies[6].InverseTransformPoint(items[i].position);
                dock[i-8]=(i!=8||pieces[0]==0)&&p.y>.01f && p.y<.20f && p.x*p.x+p.z*p.z<.0081f;
                if(dock[i-8]){
                    if(i==8&&dynamicBar)PlaceIce(p);
                    else if(i==8 && glassMl>.1f){
                        splashPos=seats[0];agitation=.82f;upset=1;foam=Mathf.Min(1,foam+.19f);
                    }
                    Garnish();dirty=1;return;
                }
            }
            if(iceReady&&ReturnRejectedIce(i)){dirty=1;return;}
            bool settle=dynamicBar && placeOnDrop;
#if UNITY_EDITOR && !COMPILER_UDONSHARP
            settle=settle && Application.isPlaying;
#endif
            if(settle){
                falling[i]=true;fallSpeed[i]=0;
            }else Home(i);
            if(i<4&&dynamicBar)QueueBottle(i);
            if(i==6){lastCup=items[6].position;priorVelocity=filteredAccel=Vector3.zero;if(!dynamicBar)slosh=Vector3.zero;Garnish();}
            dirty=1;
        }
        public void UseTool(int i,bool desktop){
            if(i>=32)return;
            if(iceReady&&i==23){ClampIce(desktop);return;}
            if(benchReady&&BenchUse(i,desktop))return;
            if((i==6||IsGlass(i))&&desktop){BeginDesktopSip(i);return;}
            if(i==sipSlot)EndDesktopSip();
            if(i<5){useDown[i]=true;autoTip[i]=desktop;}
            if(i==5){
                if(desktop && sealedTin && tinMl>0){useDown[i]=true;autoTip[i]=true;}
                else {if(tinMl<.001f)shake=0;sealedTin=!sealedTin;lid.SetActive(sealedTin);cap.SetActive(sealedTin);}
            }
        }
        public void StopUse(int i){
            if(i>=32)return;
            if(iceReady&&i==23){DropLoad();return;}
            if(benchReady&&i==18){
                mixerUse=false;
                if(!held[i]){mixTilt=0;bodies[i].localRotation=Quaternion.identity;}
            }
            if(sipSlot==i){
                sipHeld=false;
                if(!held[i])EndDesktopSip();
            }
            if(i<6){
                useDown[i]=false;autoTip[i]=false;
                if(!held[i]){tiltAssist[i]=0;bodies[i].localRotation=Quaternion.identity;}
            }
        }
        private void LateUpdate(){
            if(!initialized)return;
            if(dynamicBar){
                float dt=Mathf.Min(Time.deltaTime,.05f);
                SettleItems(dt);
                if(refillPending)AdvanceRefill(dt);
            }
            bool awake=carriedGarnish>0||careTimer>0||benchAwake||(dynamicBar&&(orbLife>0||wallMl>0||wetClock>0||packetCount>0||waveLife>0||source>=0))||(chilling&&(glassMl>.0001f||condensation>.0001f))||filmLive>.00015f || (velvetMenu && gasMl>.1f && carbonation>.001f) || (gridReady&&quiet<19.01f) || dirty!=0 || head!=tail || stream.enabled || impactFx.enabled || spin>.001f || slosh.sqrMagnitude>1e-7f || load>0;
            for(int k=0;k<items.Length;k++)if(held[k])awake=true;
            if(awake){
                Step(Time.deltaTime);
            }else if(wareActive){
                // A cold drink on the counter needs no 3D solve or packet sweep.
                wareIdle+=Time.deltaTime;
                if(wareIdle>=.1f){AdvanceGlasses(wareIdle);wareIdle=0;}
            }
            else if(glassMl>0){
                idleTime+=Time.deltaTime;
                if(idleTime>.125f){Diffuse(idleTime);time+=idleTime;idleTime=0;Show();}
            }
        }
        private float idleTime;
        public void Step(float delta){
            if(!initialized)Prepare();
            float dt=Mathf.Clamp(delta,.001f,.05f);time+=dt;
            agitation*=Mathf.Exp(-dt*4.9f);upset*=Mathf.Exp(-dt*6);
            foam*=Mathf.Exp(-dt*1.68f);load=Mathf.Max(0,load-dt*1.26f);
            bool tracked=sipSlot>=0;
            if(tracked){TrackDrinker();PoseDesktopSip(dt);}
            if(iceReady)CareStep(dt);
            if(gardenReady)DipGarden(dt);
            ToolMotion(dt);Garnish();
            if(benchReady)BenchPose(dt);
            float startLevel=0;
            if(dynamicBar){
                startLevel=H(6);
                LiquidPlane(startLevel);
                MoveIce(dt);
            }
            if(velvetMenu){
                gasMl*=Mathf.Exp(-dt*(.078f+.28f*spin+.14f*agitation));
                if(spin>.01f){float fade=Mathf.Exp(-dt*spin*3f);freeSyrup*=fade;syrupLeft*=fade;}
            }
            int i=-1;float flow=0;
            for(int k=0;k<6;k++){
                if(!held[k])continue;
                if(k!=sipSlot&&!(benchReady&&k==5&&sealedTin))PoseDesktopPour(k,dt);
                float f=AssistedSipFlow(k,Flow(k));
                if(f>flow){flow=f;i=k;}
            }
#if UNITY_EDITOR && !COMPILER_UDONSHARP
            if(previewSlot>=0){i=previewSlot;flow=previewFlow;previewSlot=-1;}
#endif
            if(dynamicBar){
                float exiting=AssistedSipFlow(6,LipFlow());
                if(exiting>flow){i=6;flow=exiting;}
                if(wareReady){
                    for(int g=12;g<15;g++){
                        SolveGlass(g);
                        float outflow=AssistedSipFlow(g,GlassOutflow(g));
                        if(outflow>flow){i=g;flow=outflow;}
                    }
                }
            }
            if(benchReady){
                FollowAttachments();
                float mixFlow=BenchFlow(18);
                if(mixFlow>flow){i=18;flow=mixFlow;}
            }
            bool pouring=i>=0&&flow>.12f;
#if UNITY_EDITOR && !COMPILER_UDONSHARP
            if(!Application.isPlaying&&i>=0&&flow>0)pouring=true;
#endif
            if(dynamicBar){
                firstNewJet=96;
                if(source>=0&&(i!=source||!pouring||i==sipSlot))Detach();
                if(pouring)Launch(i,flow,dt);
                DrainWalls(dt);
                if(packetCount>0&&!tracked)TrackDrinker();
                else if(packetCount==0&&sipSlot<0)mouthActive=false;
                FlightStep(dt);
            }else{
                if(source>=0&&(i!=source||!pouring))EndPour();
                if(pouring)Pour(i,flow,dt);
                Receive();
            }
            if(benchReady)AdvanceBench(dt);
            else if(sealedTin)cap.SetActive(source!=5);
            glassMl=Amount(6);tinMl=Amount(5);jiggerMl=Amount(4);
            float maxMl=Capacity(6);
            if(glassMl>maxMl){
                float keep=maxMl/glassMl;
                for(int k=0;k<6;k++)bands[k]*=keep;
                syrupLeft*=keep;freeSyrup*=keep;gasMl*=keep;content[6]*=keep;heatJ*=keep;drainedWater+=waterMl*(1-keep);waterMl*=keep;if(dynamicBar)Spatter(bodies[6].TransformPoint(lowPoint),glassMl-maxMl,CupTint());else spilled+=glassMl-maxMl;glassMl=maxMl;
            }
            if(chilling){Climate(dt);if(dock[0])Garnish();}
            if(dynamicBar){
                // The pose and slosh are fixed for this step. Only the volume
                // or displaced ice can change the plane after collision handling.
                float level=H(6);
                if(level!=startLevel)LiquidPlane(level);
                Waves(dt,level);
                ShowWalls();
            }
            if(wareReady){AdvanceGlasses(dt+wareIdle);wareIdle=0;}
            Diffuse(dt);
            GridStep(dt);
            UpdateFilm(dt);
            Show();
        }
    }
}
