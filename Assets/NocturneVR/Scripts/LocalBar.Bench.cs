using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // Profiles 7..10: mixing glass, Boston long tin, 60 and 30 mL jigger.
        // Pickups 18..22: mixing glass, Hawthorne, short tin and two ice balls.
        [Header("专业酒具")]
        [Tooltip("显示量酒器的实时毫升数。关闭后仍可看内刻度和目标分量。")]
        public bool showMeasure=true;
        [Tooltip("桌面按下使用键时，若酒具在接收杯正上方，补偿倾倒时杯口的位移。")]
        public bool desktopGuide=true;
        [HideInInspector] public Renderer mixerLiquid,smallMeasure,measureMetal;
        [HideInInspector] public int doseGoal;
        [HideInInspector] public int filterOn=-1;
        [HideInInspector] public float mixMl,shakeProgress,mixProgress;
        private Material mixMat,littleMat,readout;
        private bool benchReady,benchAwake,mixerUse;
        private float mixTilt,mixRate,mixAngle,shakeClock,iceRelease;
        private int doseStop=-1;
        private Vector3 mixLast;
        private Vector4 mixGradient,tinGradient;
        private bool IsSmallIce(int s){return (s>=15&&s<=17)||s==21||s==22||(s>=24&&s<32);}
        private int IceIndex(int s){return s<18?s-15:s>=24?s-19:s-18;}
        private int IceSlot(int c){return c<3?15+c:c>=5?19+c:18+c;}
        private bool IsBench(int s){return benchReady&&(s==4||s==5||s==18);}
        private bool SmallEnd(){return doseGoal>0&&doseGoal<=30;}
        private int BenchProfile(int s){return s==18?7:s==5?8:SmallEnd()?10:9;}
        private float BenchIce(int s){
            float ml=0;
            for(int c=0;c<iceCount;c++)if(iceOwner[c]==s)ml+=cubeMl[c];
            return ml;
        }
        private float BenchCapacity(int s){
            if(s==4)return SmallEnd()?30:60;
            return wareSize[BenchProfile(s)].w-BenchIce(s);
        }
        private float BenchLevel(int s){
            float ml=Amount(s);
            if(s!=4)ml+=Mathf.Min(ml*2,BenchIce(s));
            return WareHeight(BenchProfile(s),Tilt(s),ml);
        }
        private void PrepareBench(){
            mixMat=InstanceOf(mixerLiquid);littleMat=InstanceOf(smallMeasure);
            readout=InstanceOf(measureMetal);
            for(int c=3;c<iceCount;c++){
                cubeMat[c]=InstanceOf(serviceIce[c]);
                cubeScale[c]=serviceIce[c].transform.localScale;
            }
        }
        private void ResetBench(){
            if(!benchReady)return;
            filterOn=doseStop=guideSource=-1;doseGoal=0;
            for(int s=0;s<6;s++)bodies[s].localPosition=Vector3.zero;
            bodies[18].localPosition=Vector3.zero;
            shakeProgress=mixProgress=mixMl=shakeClock=mixTilt=mixRate=mixAngle=iceRelease=0;
            mixerUse=benchAwake=false;
            content[18]=mixGradient=tinGradient=Vector4.zero;
            cargo[18]=energy[18]=0;
            bodies[18].localRotation=Quaternion.identity;
            bodies[5].localPosition=Vector3.zero;
            mixLast=bodies[18].InverseTransformPoint(wandTip.position);
            for(int c=3;c<iceCount;c++){
                iceOwner[c]=-1;cubeMl[c]=PieceDose(c);
                items[IceSlot(c)].gameObject.SetActive(true);
                serviceIce[c].transform.localScale=cubeScale[c];
                cubeMat[c].SetFloat("_Level",-1000);
            }
            rimUp[18]=bodies[18].up;rimLast[18]=bodies[18].position+rimUp[18]*Rim(18);
            SetMeasure();ShowBench(4);ShowBench(5);ShowBench(18);
        }
        private void SetMeasure(){
            Transform shell=measureMetal.transform;
            bool small=SmallEnd();
            shell.localPosition=small?Vector3.up*Rim(4):Vector3.zero;
            shell.localRotation=small?Quaternion.AngleAxis(180,Vector3.forward):Quaternion.identity;
            readout.SetFloat("_Target",doseGoal);
        }
        private void GrabBench(int s){
            if(s==19)filterOn=-1;
            if(s==20&&sealedTin){
                sealedTin=false;useDown[5]=autoTip[5]=false;
                bodies[5].localPosition=Vector3.zero;bodies[5].localRotation=Quaternion.identity;
            }
            if(s==7)mixLast=bodies[18].InverseTransformPoint(wandTip.position);
            if(s<4&&s==doseStop)doseStop=-1;
            dirty=1;
        }
        // Choose a receiver once, only for a desktop press over a tool.
        // A fixed offset lets the player move away mid-pour without a target lock.
        private int guideSource=-1;
        private Vector3 guideOffset;
        private void GuideStart(int s){
            if(!desktopGuide||!held[s]||s<0||(s>5&&s!=18)||(s==5&&sealedTin))return;
            Vector3 origin=items[s].position;
            int best=-1;float near=.069f*.069f;
            for(int j=4;j<19;j++){
                if(j==s||(j>6&&j<12)||(j>=15&&j<18)||(j==5&&sealedTin)||Tilt(j)<.75f)continue;
                if(s<4&&!IsBench(j))continue;
                Vector3 d=bodies[j].position+bodies[j].up*Rim(j)-origin;
                float distance=d.x*d.x+d.z*d.z;
                if(d.y>.002f||d.y<-.36f||distance>=near)continue;
                near=distance;best=j;
            }
            if(best<0)return;
            Vector3 shift=bodies[best].position+bodies[best].up*Rim(best)-origin;
            float height=Mathf.Clamp(-shift.y+.024f,.075f,.155f);
            float lead=s==18?.245f:s==4?.145f:s==5?.18f:.145f;
            Vector3 forward=Vector3.ProjectOnPlane(items[s].right,Vector3.up).normalized;
            guideOffset=shift+Vector3.up*height-forward*(best==4?.012f:lead*Flight(height));
            guideSource=s;
        }
        private void GuidePose(int s,float t){
            if(guideSource!=s)return;
            Transform body=bodies[s];
            body.localPosition=Vector3.zero;
            if(t<=0){guideSource=-1;return;}
            Vector3 correction=items[s].position+guideOffset-Mouth(s);
            body.position+=correction*Mathf.SmoothStep(0,1,Mathf.Min(1,t*2.25f));
        }
        private bool BenchUse(int s,bool desktop){
            if(s==4&&Amount(4)<.001f){
                // The preset never changes under an incoming dose.
                if(packetCount==0&&source<0){
                    doseGoal=doseGoal==0?10:doseGoal==10?15:doseGoal==15?20:doseGoal==20?30:doseGoal==30?45:doseGoal==45?60:0;
                    doseStop=-1;SetMeasure();
                }
                return true;
            }
            if(desktop)GuideStart(s);
            if(s==18){mixerUse=desktop;return true;}
            if(s==5){
                useDown[5]=true;autoTip[5]=desktop;return true;
            }
            return false;
        }
        private bool SeatTool(int s){
            if(s!=19&&s!=20&&!IsSmallIce(s))return false;
            int best=-1;float nearest=1;
            for(int p=0;p<2;p++){
                int g=p==0?5:18;
                if((g==5&&sealedTin)||filterOn==g||(s==20&&g!=5)||Tilt(g)<.55f)continue;
                Vector3 loc=bodies[g].InverseTransformPoint(items[s].position);
                float dxz=loc.x*loc.x+loc.z*loc.z;
                float h=loc.y-Rim(g);
                float rad=Width(g)+(IsSmallIce(s)?.011f:.024f);
                if(h>(s==20?.16f:.095f)||h<(IsSmallIce(s)?-.13f:-.049f)||dxz>rad*rad||dxz>=nearest)continue;
                if(IsSmallIce(s)){
                    int n=0;
                    for(int c=0;c<iceCount;c++)if(iceOwner[c]==g)n++;
                    if(n>=3)continue;
                }
                best=g;nearest=dxz;
            }
            if(best<0)return false;
            if(s==20){
                sealedTin=true;tiltAssist[5]=0;useDown[5]=autoTip[5]=false;
                lastTin=items[5].position;lastVel=Vector3.zero;
                bodies[5].localRotation=Quaternion.identity;
            }else if(s==19)filterOn=best;
            else iceOwner[IceIndex(s)]=best;
            falling[s]=false;awayTime[s]=0;feet[s].enabled=false;
            FollowAttachments();return true;
        }
        private void FollowAttachments(){
            if(sealedTin){
                Transform vessel=bodies[5];
                items[20].position=vessel.TransformPoint(new Vector3(-.002f,Rim(5)-.011f,0));
                items[20].rotation=vessel.rotation*Quaternion.AngleAxis(3,Vector3.forward);
            }
            if(filterOn>=0){
                Transform vessel=bodies[filterOn];
                items[19].position=vessel.TransformPoint(Vector3.up*(Rim(filterOn)+.001f));
                items[19].rotation=vessel.rotation;
            }
        }
        private void BenchPose(float dt){
            iceRelease=Mathf.Max(0,iceRelease-dt);
            if(doseStop>=0&&(!held[doseStop]||Amount(4)<.001f))doseStop=-1;
            mixTilt=Mathf.MoveTowards(mixTilt,mixerUse?1:0,dt*3.7f);
            bodies[18].localRotation=Quaternion.AngleAxis(-114*Mathf.SmoothStep(0,1,mixTilt),Vector3.forward);
            GuidePose(18,mixTilt);
            // Desktop animates the child only. In VR measure the actual hand.
            if(sealedTin){
                float motion=0;
                if(held[5]&&autoTip[5]&&Amount(5)>.001f){
                    shakeClock+=dt;
                    motion=Mathf.Sin(shakeClock*23)*Mathf.Min(1,shakeClock*7);
                }else shakeClock=0;
                bodies[5].localPosition=new Vector3(.018f,.037f,.045f)*motion;
                bodies[5].localRotation=Quaternion.AngleAxis(motion*16,Vector3.right);
                Vector3 v=(items[5].position-lastTin)/dt;
                float a=(v-lastVel).magnitude/dt;
                lastTin=items[5].position;lastVel=v;
                if(held[5]&&Amount(5)>.001f){
                    float strength=autoTip[5]?1:Mathf.Clamp01((a-5)/19);
                    shake=Mathf.MoveTowards(shake,strength,dt*7);
                    shakeProgress=Mathf.Clamp01(shakeProgress+shake*dt*.43f);
                }else shake=0;
            }else shake=0;
            Vector3 tipPos=bodies[18].InverseTransformPoint(wandTip.position);
            float target=0;
            if(held[7]&&Amount(18)>.01f&&filterOn!=18&&tipPos.y>=wareSize[7].x&&
               Vector3.Dot(tipPos,bodies[18].InverseTransformDirection(Vector3.up))<BenchLevel(18)+.006f){
                float bore=WareRadius(7,tipPos.y);
                if(tipPos.x*tipPos.x+tipPos.z*tipPos.z<bore*bore)
                    target=Mathf.Clamp01(Mathf.Abs(tipPos.x*mixLast.z-tipPos.z*mixLast.x)*168/dt);
            }
            mixLast=tipPos;
            mixRate=Mathf.MoveTowards(mixRate,target,dt*6);
            mixAngle+=mixRate*dt*4.2f;
            mixProgress=Mathf.Clamp01(mixProgress+mixRate*dt*.45f);
        }
        private Vector3 BenchMouth(int s){
            Vector3 n=bodies[s].InverseTransformDirection(Vector3.up);
            Vector3 side=new Vector3(-n.x,0,-n.z);
            side=side.sqrMagnitude<1e-8f?Vector3.right:side.normalized;
            float r=Width(s);
            if(s==18)r+=.009f*Mathf.Pow(Mathf.Max(0,side.x),52);
            return bodies[s].TransformPoint(Vector3.up*Rim(s)+side*r);
        }
        private float BenchFlow(int s){
            if(!held[s]||(s==5&&sealedTin))return 0;
            if(s==guideSource&&(s==18?mixTilt:tiltAssist[s])<.45f)return 0;
            float ml=Amount(s);
            if(ml<=0)return 0;
            // A fraction of a drop is below the table's volume resolution.
            // Drain it through the packet queue while still inverted.
            if(Tilt(s)<-.16f&&ml<.25f)return 4;
            float over=BenchLevel(s)-(BenchMouth(s).y-bodies[s].position.y);
            if(over<.0001f)return 0;
            float max=s==4?49:filterOn==s?64:107;
            if(s==4&&useDown[4]&&!autoTip[4])max=24;
            return Mathf.Min(max,over*5600)*rate*RateFactor(content[s]/ml);
        }
        // Close the bottle on the selected mark. Stock still in the short
        // in-flight tail is credited only to its own bottle, up to its cap.
        private void CatchMeasure(int k,int from,Vector3 point,Vector3 speed){
            Vector4 dose=dyeJet[k];
            float ml=Vol(dose),space=Mathf.Max(0,doseGoal-Amount(4));
            if(ml>=space){
                doseStop=from;
                float back=Mathf.Min(ml-space,Mathf.Max(0,BottleStock(from)-content[from][from]));
                content[from][from]+=back;
                if(ml-space>back+.000001f)Spatter(point,ml-space-back,Transmission(dose));
                dirty=1;
                if(space<.000001f)return;
                float f=space/Mathf.Max(.000001f,ml);
                Absorb(4,point,speed,false,dose*f,0,heatJet[k]*f);
            }else Absorb(4,point,speed,false,dose,0,heatJet[k]);
        }
        private void BenchImpact(int s,Vector4 v,float accepted){
            if(s==4)return;
            float ml=Amount(s),part=accepted/Mathf.Max(.000001f,ml);
            Vector4 difference=Dye(v)-Dye(content[s]);
            float settle=Vector4.Dot(sinkMask,v)/Mathf.Max(.000001f,accepted);
            Vector4 added=difference*(part*Mathf.Lerp(1.8f,-1.8f,settle));
            if(s==5){tinGradient=tinGradient*(1-part)+added;shakeProgress*=1-part;}
            else{mixGradient=mixGradient*(1-part)+added;mixProgress*=1-part;}
        }
        private void ShowBench(int s){
            float ml=Amount(s);
            bool small=s==4&&SmallEnd();
            Renderer liquid=s==18?mixerLiquid:s==5?fluids[5]:fluids[4];
            if(s==4){
                readout.SetFloat("_Dose",showMeasure?ml:-1);
                smallMeasure.enabled=small&&ml>.001f;
            }
            liquid.enabled=!small&&ml>.001f&&!(s==5&&sealedTin);
            if(ml<=.001f||(s==5&&sealedTin))return;
            Material mat=s==18?mixMat:s==5?mats[5]:small?littleMat:mats[4];
            Vector3 n=bodies[s].InverseTransformDirection(Vector3.up);
            PaintWare(mat,content[s]/ml,n,BenchLevel(s),ml);
            if(s!=4){
                mat.SetVector("_Strata",s==5?tinGradient:mixGradient);
                mat.SetVector("_PourFront",new Vector4(0,0,s==5?0:mixRate*.47f,time));
            }
        }
        private void ReleaseCube(int c,int s){
            int slot=IceSlot(c);
            UndockWare(slot);
            Vector3 point=BenchMouth(s);
            Vector3 direction=Vector3.ProjectOnPlane(bodies[s].up,Vector3.up).normalized;
            items[slot].position=point+direction*.018f;
            // Predict a short drop into an open serving glass. A miss settles
            // as an actual pickup, without deleting the remaining frozen mass.
            for(int p=0;p<(iceReady?4:3);p++){
                int g=p==3?6:p+12;
                if(Tilt(g)<.75f||!CanSeatIce(g,c))continue;
                Vector3 d=point-(bodies[g].position+bodies[g].up*Rim(g));
                if(d.y<-.01f||d.y>.38f)continue;
                d-=Vector3.up*d.y;
                d+=direction*(.014f+.25f*Mathf.Sqrt(Mathf.Max(0,point.y-rimNow[g].y)*.204f));
                if(d.sqrMagnitude>Width(g)*Width(g))continue;
                SeatIce(g,c);return;
            }
            falling[slot]=true;fallSpeed[slot]=0;
        }
        private void BenchClimate(int s,float dt){
            float ml=Amount(s);
            float total=BenchIce(s);
            float speed=s==5?shake:mixRate;
            if(ml>.001f&&chilling){
                float seconds=dt*Mathf.Clamp(thermalSpeed,1,90);
                float heatCap=3.85f*ml;
                energy[s]+=(heatCap*roomC-energy[s])*(1-Mathf.Exp(-.37f*seconds/heatCap));
                if(total>0){
                    float area=0;
                    for(int c=0;c<iceCount;c++)if(iceOwner[c]==s)area+=ColdArea(c);
                    float conduct=(2.1f+speed*(s==5?18:6))*Mathf.Min(1,ml/40)*area;
                    float melt=Mathf.Min(total,Mathf.Max(0,energy[s])*(1-Mathf.Exp(-conduct*seconds/heatCap))/334);
                    if(total-melt<.0005f)melt=total;
                    // Share heat by exposed area. Once a portion runs out, leave
                    // unused energy in the drink for the next step.
                    float melted=0;
                    for(int c=0;c<iceCount;c++)if(iceOwner[c]==s){
                        float part=Mathf.Min(cubeMl[c],melt*ColdArea(c)/area);
                        if(cubeMl[c]-part<.0005f||melt>=total)part=cubeMl[c];
                        cubeMl[c]-=part;melted+=part;
                        if(cubeMl[c]<=0)SpentIce(c);
                    }
                    cargo[s]+=melted;energy[s]=Mathf.Max(0,energy[s]-334*melted);
                    benchAwake=true;
                }
            }
            ml=Amount(s);
            float capacity=BenchCapacity(s);
            if(ml>capacity){
                Spatter(BenchMouth(s),ml-capacity,Transmission(content[s]));
                float keep=capacity/ml;
                content[s]*=keep;cargo[s]*=keep;energy[s]*=keep;
            }
            if(source==s&&filterOn!=s&&!(s==5&&sealedTin)&&Tilt(s)<.24f&&iceRelease<=0){
                for(int c=0;c<iceCount;c++)if(iceOwner[c]==s){ReleaseCube(c,s);iceRelease=.115f;break;}
            }
            if(total<=0)return;
            int count=0;
            for(int c=0;c<iceCount;c++)if(iceOwner[c]==s)count++;
            int rank=0,index=BenchProfile(s);
            float level=WareHeight(index,1,Amount(s)+BenchIce(s));
            float surface=bodies[s].position.y+BenchLevel(s);
            for(int c=0;c<iceCount;c++){
                if(iceOwner[c]!=s)continue;
                float r=SmallRadius(c);
                float angle=rank*2.094395f+(s==18?mixAngle:0);
                float y=Mathf.Clamp(level-r*.63f,wareSize[index].x+r,Rim(s)-r-.003f);
                float spread=count>1?Mathf.Min(.0186f,WareRadius(index,y)-r):.004f;
                var loc=new Vector3(Mathf.Cos(angle)*spread,y,Mathf.Sin(angle)*spread);
                items[IceSlot(c)].position=bodies[s].TransformPoint(loc);
                serviceIce[c].transform.localScale=cubeScale[c]*(r/.01554f);
                cubeMat[c].SetFloat("_Level",ml>.001f?surface:-1000);
                cubeMat[c].SetVector("_Bourbon",Transmission(content[s]));
                rank++;
            }
        }
        private void AdvanceBench(float dt){
            benchAwake=false;
            BenchClimate(5,dt);BenchClimate(18,dt);
            mixMl=Amount(18);
            if(mixMl<.001f){mixGradient=Vector4.zero;mixProgress=0;}
            if(Amount(5)<.001f){tinGradient=Vector4.zero;shakeProgress=0;}
            mixGradient*=Mathf.Exp(-dt*(.055f+mixRate*3.6f));
            tinGradient*=Mathf.Exp(-dt*(.055f+shake*5.1f));
            if(mixGradient.sqrMagnitude+tinGradient.sqrMagnitude>1e-6f||mixRate>.01f)benchAwake=true;
            ShowBench(4);ShowBench(5);ShowBench(18);
        }
    }
}
