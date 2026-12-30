using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // In order: drain, rinser and return. Only a deliberate release services a tool.
        [HideInInspector] public Renderer[] carePads;
        [HideInInspector] public Transform rinseJets;
        [HideInInspector] public float wasteMl;
        private Material[] padMat=new Material[3];
        private float[] padLight=new float[3];
        private int[] parked=new int[2];
        private float careTimer,sprayRadius=1,sprayHeight=1;
        private void ResetCare(){
            if(!iceReady)return;
            if(tongSlot>=0)items[tongSlot].GetComponent<Collider>().enabled=true;
            tongSlot=-1;clamping=false;JawPose(false);
            freshIceMl=wasteMl=careTimer=bigRestock=0;
            for(int c=0;c<iceCount;c++)restock[c]=0;
            for(int i=0;i<3;i++){
                if(i<2)parked[i]=-1;
                padMat[i]=InstanceOf(carePads[i]);padLight[i]=0;
                padMat[i].SetFloat("_Pulse",0);
            }
            rinseJets.gameObject.SetActive(false);
        }
        private void FlashPad(int mode){
            if(padLight[mode]<.8f)padMat[mode].SetFloat("_Pulse",1);
            padLight[mode]=1;careTimer=Mathf.Max(careTimer,.95f);
        }
        private void CareStep(float dt){
            if(tongSlot>=0)FollowTongs();
            if(careTimer<=0)return;
            careTimer=Mathf.Max(0,careTimer-dt);
            Replenish(dt);
            for(int mode=0;mode<3;mode++){
                if(padLight[mode]<=0)continue;
                padLight[mode]=Mathf.Max(0,padLight[mode]-dt*1.23f);
                padMat[mode].SetFloat("_Pulse",padLight[mode]);
                if(mode!=1)continue;
                float v=Mathf.Sin(padLight[1]*3.14159f);
                rinseJets.gameObject.SetActive(v>.008f);
                rinseJets.localScale=new Vector3(sprayRadius,sprayHeight*Mathf.Max(.02f,v*(1+.08f*Mathf.Sin(time*55))),sprayRadius);
            }
        }
        private void TakeFromStation(int s){
            for(int j=0;j<2;j++)if(parked[j]==s)parked[j]=-1;
        }
        private float DrainEntry(Vector3 a,Vector3 b){
            Vector3 center=carePads[0].transform.position;
            if(a.y<center.y||b.y>center.y||a.y-b.y<.000001f)return 2;
            float t=(a.y-center.y)/(a.y-b.y);
            Vector3 p=Vector3.Lerp(a,b,t)-center;
            return p.sqrMagnitude<=.065f*.065f?t:2;
        }
        private bool ServiceDrop(int s){
            Vector3 pos=items[s].position;
            bool vessel=IsBench(s)||s==6||IsGlass(s);
            for(int mode=0;mode<3;mode++){
                Vector3 center=carePads[mode].transform.position;
                Vector3 d=pos-center;
                if(d.y<-.045f||d.y>.215f||d.x*d.x+d.z*d.z>.075f*.075f)continue;
                // An occupied fixture must never service the drink already on it.
                if((mode==0&&!vessel)||(mode<2&&parked[mode]>=0)){
                    Home(s);
                    if(s<4)QueueBottle(s);
                    return true;
                }
                FlashPad(mode);
                if(mode==1){
                    sprayRadius=.68f;sprayHeight=.79f;
                    if(vessel){
                        // Size the jets from the baked bore, including narrow cones and custom rims.
                        int profile=IsGlass(s)?s-8:s==6?-1:BenchProfile(s);
                        float floor=profile<0?.014f:wareSize[profile].x;
                        sprayHeight=Mathf.Min(.8f,(Rim(s)-floor)*6.2f);
                        float radius=Width(s);
                        if(profile>=0)radius=Mathf.Min(radius,WareRadius(profile,Rim(s)-.091f*sprayHeight));
                        sprayRadius=Mathf.Clamp(radius/.056f,.14f,.82f);
                    }
                }
                if(vessel){
                    if(mode>0)RemoveFittings(s);
                    DrainVessel(s,mode);
                }
                if(s<4){
                    if(mode==2){
                        float goal=HasIngredient(s)?BottleStock(s):0;
                        refilledMl[s]+=goal-content[s][s];content[s][s]=goal;
                        refillClock[s]=-1;
                    }else QueueBottle(s);
                }
                if(IsSmallIce(s)){StockIce(IceIndex(s));return true;}
                if(s==8){StockGlacier();return true;}
                if(mode==2||s>=9&&s<=11)Home(s);
                else{
                    parked[mode]=s;
                    falling[s]=false;awayTime[s]=0;feet[s].enabled=false;
                    items[s].position=center+Vector3.up*((mode==1?.013f:.002f)+(s==19?.007f:0));
                    items[s].rotation=transform.rotation*rots[s];
                    if(mode==1&&vessel){
                        // Invert only the released pickup. Keep the SDK's hand pose untouched.
                        items[s].rotation=transform.rotation*Quaternion.AngleAxis(180,Vector3.forward);
                        items[s].position=center+Vector3.up*(Rim(s)+.0025f);
                    }
                }
                if(vessel){
                    rimLast[s]=bodies[s].position+bodies[s].up*Rim(s);rimUp[s]=bodies[s].up;
                    if(s==6){lastCup=items[6].position;filteredAccel=priorVelocity=Vector3.zero;}
                    if(s==5){lastTin=items[5].position;lastVel=Vector3.zero;}
                }
                return true;
            }
            return false;
        }
        private void RemoveFittings(int s){
            ClearGardenCup(s);
            if(s==5&&sealedTin){sealedTin=false;Home(20);}
            if(filterOn==s){filterOn=-1;Home(19);}
            ReturnCupIce(s);
            for(int d=0;d<3;d++){
                if(s==6&&dock[d+1])dock[d+1]=false;
                else if(decoration[d]==s)decoration[d]=-1;
                else continue;
                Home(9+d);
            }
        }
        // Packets past a rim are already owned by that receiver. Retire only those
        // packets, preserving order, timing and mass of every other live stream.
        private void FlushReceiver(int s){
            if(source==s){
                wasteMl+=Vol(bead)+beadWater;
                bead=Vector4.zero;beadHeat=beadWater=lastFlow=0;source=destination=-1;
            }
            int n=0;
            for(int k=0;k<packetCount;k++){
                if(insideJet[k]==s){wasteMl+=Vol(dyeJet[k])+waterJet[k];continue;}
                if(n!=k){
                    emitter[n]=emitter[k];seriesJet[n]=seriesJet[k];insideJet[n]=insideJet[k];
                    posJet[n]=posJet[k];velJet[n]=velJet[k];lagJet[n]=lagJet[k];ageJet[n]=ageJet[k];
                    weightJet[n]=weightJet[k];dyeJet[n]=dyeJet[k];heatJet[n]=heatJet[k];waterJet[n]=waterJet[k];
                }
                n++;
            }
            packetCount=n;
            if(!cascade||s>6)return;
            int id=s-4;
            wasteMl+=wallLedger[id];wallMl=Mathf.Max(0,wallMl-wallLedger[id]);wallLedger[id]=0;
            for(int k=id*6;k<id*6+6;k++){
                wash[k]=Vector4.zero;meltWash[k]=heatWash[k]=0;
            }
            conflux[id]=Vector4.zero;mats[s].SetVector("_Conflux",Vector4.zero);
            wallSheets[id].enabled=false;
        }
        private void DrainVessel(int s,int mode){
            FlushReceiver(s);
            wasteMl+=Amount(s);content[s]=Vector4.zero;energy[s]=cargo[s]=0;
            if(IsGlass(s)){
                int p=s-12;
                glassWave[p]=glassGradient[p]=Vector4.zero;glassSpin[p]=0;
                if(mode>0)glassHeat[p]=roomC;
                serviceLiquids[p].enabled=false;
                ClearIceSamples(serviceMat[p]);
            }else if(s==6){
                for(int k=0;k<6;k++)bands[k]=Vector4.zero;
                drainedWater=IceDose-iceMl;
                glassMl=waterMl=heatJ=oldSize=gasMl=freeSyrup=glassAlcohol=0;
                glassC=roomC;lastStrength=-1;syrupLeft=Vector4.zero;
                if(mode>0){
                    wallC=roomC;condensation=moistureTime=0;
                    if(shell!=null)shell.SetVector("_Dew",Vector4.zero);
                }
                sheetMoment=slosh=ripplePoint=Vector3.zero;
                sheetInput=spin=turn=foam=stirEnergy=stirRate=agitation=upset=load=filmLive=0;
                rippleBorn=rippleDrive=waveLife=ringTime=impactWave=0;rippleLast=-1;
                for(int k=0;k<16;k++){crest[k]=age[k]=0;}
                mats[6].SetVector("_Coat",Vector4.zero);
                GridReset();
                if(waveStep!=null){
                    waveStep.SetVector("_Clock",Vector4.zero);BlitWave();BlitWave();BindSurface();
                }
            }else{
                if(s==4){
                    jiggerMl=0;doseStop=-1;
                    if(mode==2){doseGoal=0;SetMeasure();}
                }else if(s==5){
                    tinMl=shakeProgress=shakeClock=shake=0;tinGradient=Vector4.zero;
                }else{
                    mixMl=mixProgress=mixRate=mixAngle=0;mixGradient=Vector4.zero;
                }
                ShowBench(s);
            }
        }
    }
}
