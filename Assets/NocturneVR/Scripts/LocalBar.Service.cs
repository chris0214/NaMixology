using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        [Header("桌面饮用与原料补充")]
        [Tooltip("放稳后自动补回各瓶原有的原料。未分配的空瓶不会补充。")]
        public bool autoRefill;
        [Range(0,15)] public float refillDelay=1.5f;
        [Range(30,510)] public float refillMlPerSecond=170;
        [Range(10,90)] public float sipMlPerSecond=42;
        [HideInInspector] public Vector4 refilledMl;
        private const float FullBottle=510;
        private float[] refillClock=new float[4];
        private bool refillPending;
        private int sipSlot=-1;
        private bool sipHeld;
        private float sipProgress;
        private Vector3 sipFacing=Vector3.forward;
        private float[] tiltAssist=new float[6];

        private bool HasIngredient(int i){
            return !studioMode||recipeMl[i]>0;
        }

        private void QueueBottle(int i){
            if(!autoRefill||!HasIngredient(i)||content[i][i]>=BottleStock(i))return;
            refillClock[i]=Mathf.Max(0,refillDelay);
            refillPending=true;
        }

        // Runs even when the liquid solver sleeps. Never add inventory to a pour.
        private void AdvanceRefill(float dt){
            if(!refillPending)return;
            refillPending=false;
            for(int i=0;i<4;i++){
                if(refillClock[i]<0)continue;
                if(!autoRefill||held[i]||!HasIngredient(i)){
                    refillClock[i]=-1;continue;
                }
                if(falling[i]||bodies[i].up.y<.985f||source==i){
                    refillPending=true;continue;
                }
                float remaining=dt-refillClock[i];
                refillClock[i]=Mathf.Max(0,-remaining);
                if(remaining<=0){refillPending=true;continue;}
                float before=content[i][i];
                float after=Mathf.Min(BottleStock(i),before+remaining*Mathf.Max(1,refillMlPerSecond));
                content[i][i]=after;
                refilledMl[i]+=after-before;
                dirty=1;
                if(after>=BottleStock(i))refillClock[i]=-1;
                else refillPending=true;
            }
        }

        // The SDK owns the pickup root. Animate the liquid-bearing child only.
        // All collision, ice, garnish and shading use this same vessel transform.
        public void BeginDesktopSip(int slot){
            if(!dynamicBar||drinkMode<=0||slot<0||(slot>=4&&slot!=6&&!IsGlass(slot)))return;
            if(!held[slot]||Amount(slot)<.001f)return;
            if(sipSlot>=0&&sipSlot!=slot)EndDesktopSip();
            sipSlot=slot;sipHeld=true;
            if(slot<4){autoTip[slot]=false;useDown[slot]=false;tiltAssist[slot]=0;}
        }

        private void EndDesktopSip(){
            if(sipSlot>=0){
                bodies[sipSlot].localPosition=Vector3.zero;
                bodies[sipSlot].localRotation=Quaternion.identity;
            }
            sipSlot=-1;sipHeld=false;sipProgress=0;
        }

        private void PoseDesktopSip(float dt){
            int s=sipSlot;
            if(!held[s]||drinkMode<=0||!mouthActive){EndDesktopSip();return;}
            if(Amount(s)<.001f)sipHeld=false;
            sipProgress=Mathf.MoveTowards(sipProgress,sipHeld?1:0,dt*(sipHeld?2.15f:3.1f));
            if(sipProgress<=0){EndDesktopSip();return;}
            float reach=Mathf.SmoothStep(0,1,sipProgress*1.85f);
            float tilt=Mathf.SmoothStep(0,1,(sipProgress-.54f)/.46f);
            Quaternion aim=Quaternion.LookRotation(sipFacing,Vector3.up);
            Quaternion pose=aim*Quaternion.AngleAxis(-Mathf.Lerp(8,s>=6?97:114,tilt),Vector3.right);
            Vector3 edge=s>=6?new Vector3(0,Rim(s),-Width(s)):spouts[s].localPosition-Vector3.forward*Nozzle(s);
            Vector3 contact=sipCentre+aim*new Vector3(.18f,-.08f,.52f)*Mathf.Min(.085f,sipRadius);
            bodies[s].rotation=Quaternion.Slerp(items[s].rotation,pose,reach);
            bodies[s].position=Vector3.Lerp(items[s].position,contact-pose*edge,reach);
        }

        private float AssistedSipFlow(int s,float flow){
            if(s!=sipSlot)return flow;
            if(!sipHeld||sipProgress<.55f||!mouthActive||drinkMode<=0)return 0;
            if((Mouth(s)-sipCentre).sqrMagnitude>sipRadius*sipRadius)return 0;
            return Mathf.Min(flow,sipMlPerSecond);
        }

        private void RecordDrink(int s,Vector4 mix,float water){
            drunkMix+=mix;drunkWaterMl+=water;drunkMl+=Vol(mix)+water;
            // Only a mouth hit can finish a drink. Draining, decanting and
            // partial sips leave the ice and all other fittings in place.
            if(!iceReady||(s!=6&&!IsGlass(s))||Amount(s)>.1f||CupIce(s)<=0)return;
            drunkMix+=content[s];drunkWaterMl+=CupWater(s);drunkMl+=Amount(s);
            content[s]=Vector4.zero;
            if(s==6)Drain(1);else{cargo[s]=0;energy[s]=0;}
            ReturnCupIce(s);dirty=1;
        }

        private void PoseDesktopPour(int slot,float dt){
            float old=tiltAssist[slot];
            if(!autoTip[slot]&&old==0)return;
            float t=Mathf.MoveTowards(old,autoTip[slot]?1:0,dt*3.7f);
            tiltAssist[slot]=t;
            // Blend back into the user's actual pickup rotation, including manual adjustments.
            Quaternion aim=Quaternion.AngleAxis(benchReady&&slot>=4?-114:slot==4?-85:-108,Vector3.forward);
            bodies[slot].localRotation=Quaternion.Slerp(Quaternion.identity,aim,Mathf.SmoothStep(0,1,t));
            if(benchReady)GuidePose(slot,t);
        }
    }
}
