using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // An equal-volume finite-volume column. After a pour, each moving cell
        // boundary entrains material from the cell above. Pair exchanges are
        // antisymmetric, conserving every component independently.
        private void Deposit(Vector4 added,Vector3 hit,float drive){
            float ml=Vol(added),prior=Vol(content[6]);
            content[6]+=added;injected+=added;
            if(chilling)heatJ+=3.85f*(hasFinish?Vector4.Dot(degrees,added):20*ml);
            if(velvetMenu){
                gasMl+=Vector4.Dot(added,gasMask);
                syrupLeft+=added;
                // A new dose can sink. A portion already mixed with the spoon
                // stays dissolved even after the spoon is removed.
                freeSyrup+=Vector4.Dot(added,sinkMask);
            }
            Vector4 portion=added/Mathf.Max(.000001f,ml);
            if(prior<6*ml){
                for(int i=0;i<6;i++)bands[i]=content[6]/6;
            }else{
                for(int i=0;i<6;i++){
                    Vector4 donor=portion;
                    if(i<5)donor=bands[i+1]*(6/prior);
                    bands[i]=bands[i]*(1-i*ml/prior)+donor*((i+1)*ml/6);
                }
            }
            float heavier=Vector4.Dot(portion,density)-Vector4.Dot(bands[3],density)*6/(prior+ml);
            float strength=Mathf.Clamp01(.065f+drive*.49f+heavier*2.6f);
            for(int i=5;i>0;i--){
                float ratio=Mathf.Min(.32f,ml*6/(prior+ml))*strength;
                Vector4 x=(bands[i]-bands[i-1])*ratio;
                bands[i]-=x;bands[i-1]+=x;
                strength*=.76f;
            }
            dyeIn=Dye(portion);strikeTint=Transmission(portion);splashPos=hit;
            agitation=Mathf.Max(agitation,drive);load=Mathf.Max(load,.75f+drive*.25f);
            foam=Mathf.Clamp01(foam+ml*(.003f+.02f*drive*drive));
        }
        private void Diffuse(float dt){
            if(glassMl<.01f)return;
            float step=dt*(diffusion+agitation*1.2f+spin*4.7f);
            for(int i=0;i<5;i++){
                float unstable=Vector4.Dot(bands[i+1]-bands[i],density)*6/glassMl;
                float mix=Mathf.Clamp(step+Mathf.Max(0,unstable)*dt*14,0,.4f);
                Vector4 moved=(bands[i+1]-bands[i])*mix;
                bands[i]+=moved;bands[i+1]-=moved;
            }
        }
        private float Capacity(int i){
            if(IsBench(i))return BenchCapacity(i);
            if(i>=12)return wareSize[i-8].w-GlassIce(i);
            if(i==4)return 45;
            if(i==5)return 375;
            return 312-CupIce(6);
        }
        private void Receive(){
            while(head!=tail && eta[head]<=time){
                int j=to[head];Vector4 v=packet[head];float ml=Vol(v);
                if(j<0)spilled+=ml;
                else{
                    float take=Mathf.Clamp(Capacity(j)-Vol(content[j])-(j==6?waterMl:0),0,ml);
                    spilled+=ml-take;
                    if(take>.00001f){
                        v*=take/ml;
                        if(j==6)Deposit(v,at[head],force[head]);
                        else content[j]+=v;
                    }
                }
                head=(head+1)%48;dirty=1;
            }
        }
        private float H(int i){
            if(IsBench(i))return BenchLevel(i);
            if(i>=12)return glassPlane[i-12];
            float ml=Vol(content[i])+(i<6?cargo[i]:0);
            if(i==4)return .05f+.061f*Mathf.Pow(ml/45,.58f);
            if(i==5)return .004f+.112f*(ml/375);
            float disp=0;
            ml+=waterMl;
            if(dock[0]||pieces[0]>0)disp=Mathf.Min(!chilling&&dock[0]?78:CupIce(6),ml*.81f);
            float cell=Mathf.Clamp((ml+disp)*.5f,0,169);
            int k=(int)cell;
            return Mathf.Lerp(glassHeight[k],glassHeight[k+1],cell-k);
        }
        private float Rim(int j){return IsBench(j)?wareSize[BenchProfile(j)].y:j>=12?wareSize[j-8].y:j==4?.114f:j==5?.128f:.092f;}
        private float Width(int j){return IsBench(j)?wareSize[BenchProfile(j)].z:j>=12?wareSize[j-8].z:j==4?.0227f:j==5?.040f:.0385f;}
        private float Tilt(int i){return Vector3.Dot(bodies[i].up,Vector3.up);}
        private float Flow(int i){
            if(IsBench(i))return BenchFlow(i);
            if(benchReady&&guideSource==i&&tiltAssist[i]<.45f)return 0;
            if(benchReady&&i==doseStop){if(Tilt(i)<.65f)return 0;doseStop=-1;}
            float ml=Amount(i);
            if(!held[i]||ml<.001f || (i==5&&!sealedTin))return 0;
            float limit=i==4?Mathf.Lerp(.22f,.94f,ml/45):i==5?-.03f:Mathf.Lerp(-.27f,.22f,ml/BottleStock(i));
            float q=Mathf.Clamp01((limit-Tilt(i))*(i==4?3:3.8f));
            float amount=i==4?38:i==5?66:58;
            if(i<4&&wareReady){
                float cosine=Tilt(i);
                float lipD=wareSize[i].y*cosine-Nozzle(i)*Mathf.Sqrt(Mathf.Max(0,1-cosine*cosine));
                q=Mathf.Clamp01((WareHeight(i,cosine,ml)-lipD)/.021f);
                amount*=wareFlow[i];
            }
            if(useDown[i]&&!autoTip[i])amount*=.33f;
            return amount*rate*q*RateFactor(content[i]/ml)*(1+.058f*Mathf.Sin(time*17)+.03f*Mathf.Sin(time*37));
        }
        private float Flight(float drop){
            return (Mathf.Sqrt(.0324f+19.62f*Mathf.Max(.0001f,drop))-.18f)/9.81f;
        }
        private void Pour(int i,float flow,float dt){
            if(source!=i)pourSeed=Random.Range(0f,200f);
            Vector3 axis=bodies[i].up;
            Vector3 lower=Vector3.ProjectOnPlane(Vector3.down,axis).normalized;
            Vector3 dir=Vector3.ProjectOnPlane(axis,Vector3.up).normalized;
            lip=spouts[i].position+lower*(i==4?.0227f:i==5?.016f:.0106f);
            Vector3 speed=dir*(.075f+flow*.0015f);
            speed+=Vector3.Cross(Vector3.up,dir)*(.012f*Mathf.Sin(time*21+pourSeed));
            float best=5;
            int target=-1;
            for(int j=4;j<=6;j++){
                if(j==i || (j==5&&sealedTin) || Tilt(j)<.79f)continue;
                Vector3 mouth=bodies[j].position+bodies[j].up*Rim(j);
                float d=lip.y-mouth.y;
                if(d<-.001f || d>=best || d>.52f)continue;
                Vector3 p=lip+speed*Flight(d)-mouth;p.y=0;
                if(p.sqrMagnitude>Width(j)*Width(j))continue;
                best=d;target=j;
            }
            float targetY=target>=0?bodies[target].position.y+H(target):transform.position.y;
            fall=Mathf.Clamp(Flight(lip.y-targetY),.018f,.34f);
            tip=lip+speed*fall;tip.y=targetY;
            Vector3 local=Vector3.zero;
            float drive=Mathf.Clamp01((flow/65)*(.43f+fall*3.1f));
            if(i==5)drive*=1+.29f*shake;
            if(target>=0){
                local=bodies[target].InverseTransformPoint(tip);local.y=0;
                local=Vector3.ClampMagnitude(local,Width(target)*.91f);
                if(target==6&&dock[0]){
                    Vector3 offset=bodies[6].InverseTransformPoint(items[8].position);
                    Vector3 d=local-offset;d.y=0;
                    if(d.sqrMagnitude<iceRadius*iceRadius){
                        targetY=Mathf.Max(targetY,items[8].position.y+Mathf.Sqrt(iceRadius*iceRadius-d.sqrMagnitude));
                        fall=Flight(lip.y-targetY);drive*=1.2f;
                    }
                }
                tip=bodies[target].TransformPoint(local);tip.y=targetY;
            }
            if(source!=i){
                firstFlow=time;upset=1;
            }
            source=i;lastSource=i;stopFlow=-1;
            destination=target;landing=tip;
            if((tail+1)%48==head)return;
            float volume=Vol(content[i]);
            Vector4 dose=content[i]*Mathf.Min(1,flow*dt/volume);
            content[i]-=dose;
            lastHit=local;
            jetMix=dose/Mathf.Max(.00001f,Vol(dose));
            jetCream=velvetMenu?Vector4.Dot(jetMix,milkMask):0;
            jetViscosity=Mathf.Clamp01(Vector4.Dot(dose,Viscosity())/Mathf.Max(.00001f,Vol(dose)));
            float elasticity=studioMode&&hasFinish?Vector4.Dot(jetMix,drawLength):.8f;
            thread=Mathf.Clamp01(elasticity*jetViscosity*(.65f+.34f*Mathf.Min(2,Vector4.Dot(jetMix,dragCost))));
            float hold=Mathf.Min(.46f*Vol(dose),Mathf.Max(0,.009f+.021f*jetViscosity*(.84f+.16f*Mathf.Cos(pourSeed))-Vol(bead)));
            Vector4 retained=jetMix*hold;
            bead+=retained;
            eta[tail]=time+fall;packet[tail]=dose-retained;to[tail]=target;at[tail]=local;
            force[tail]=drive;tail=(tail+1)%48;
            streamTint=Transmission(dose);radius=Mathf.Sqrt(flow*.000001f/3.14159f);
            TrackRadius(firstFlow==time);
            upset=Mathf.Max(upset,Mathf.Clamp01(Mathf.Abs(flow-lastFlow)*.15f));lastFlow=flow;
            dirty=1;
        }
        private void ToolMotion(float dt){
            Transform glass=bodies[6];
            // The assisted pose should not generate a false acceleration when the glass reaches the face.
            Vector3 pos=items[6].position;
            Vector3 velocity=(pos-lastCup)/dt;
            if(dynamicBar)RockCup(velocity,dt);
            else slosh=Vector3.Lerp(slosh,Vector3.ClampMagnitude(glass.InverseTransformDirection(velocity)*.13f,.13f),Mathf.Min(1,dt*7));
            lastCup=pos;
            Vector3 tipLocal=glass.InverseTransformPoint(wandTip.position);
            Vector3 diff=(tipLocal-oldTip)/dt;oldTip=tipLocal;
            float swirl=0;
            if(held[7] && tipLocal.y>=.012f && tipLocal.y<H(6)+.008f && tipLocal.x*tipLocal.x+tipLocal.z*tipLocal.z<.00145f){
                swirl=Mathf.Clamp((tipLocal.x*diff.z-tipLocal.z*diff.x)*210,-1.3f,1.3f);
                stirEnergy+=Mathf.Abs(swirl)*dt;
            }
            stirRate=Mathf.Lerp(stirRate,swirl,Mathf.Min(1,dt*(Mathf.Abs(swirl)>.04f?9:2.1f)));
            spin=Mathf.Abs(stirRate);turn+=dt*stirRate*8.6f;
            Vector3 vel=(items[5].position-lastTin)/dt;lastTin=items[5].position;
            if(!benchReady&&held[5]&&sealedTin&&tinMl>0){
                float accel=(vel-lastVel).magnitude/dt;
                shake=Mathf.Clamp01(shake+dt*Mathf.Clamp01((accel-4)*.055f)*.86f);
            }
            lastVel=vel;
        }
        private void Garnish(){
            Transform cup=bodies[6];
            float h=H(6);
            for(int k=0;k<4;k++){
                if(!dock[k]||(k==0&&dynamicBar))continue;
                Vector3 p=seats[k];
                if(k==0){
                    p.y=Mathf.Max(.015f+iceRadius,h-.59f*iceRadius)+.0016f*Mathf.Sin(time*8)*agitation;
                    p.x+=.003f*Mathf.Sin(time*3)*spin;
                }
                if(k==2)p.y=Mathf.Clamp(h+.005f,.067f,.091f);
                items[k+8].position=cup.TransformPoint(p);
                items[k+8].rotation=cup.rotation*Quaternion.Euler(turns[k]);
            }
        }
    }
}
