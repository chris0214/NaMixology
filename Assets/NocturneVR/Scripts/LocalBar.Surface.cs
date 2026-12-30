using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        private Vector3 ripplePoint;
        private float rippleBorn,rippleLast,rippleDrive;
        private void ResetMotion(){
            drunkMl=drunkWaterMl=0;drunkMix=Vector4.zero;
            rippleBorn=rippleDrive=0;rippleLast=-1;ripplePoint=Vector3.zero;
            mouthActive=false;firstNewJet=0;
            dynamicBar=motionRenderer!=null;ResetCascade();
            if(!dynamicBar)return;
            flightMat=InstanceOf(motionRenderer);motionRenderer.enabled=false;
            flightMat.SetFloat("_WetStream",cascade?1:0);
            appliedLens=Vector4.zero;SyncLens();
            packetCount=displayCount=spotNext=rimHits=groupJet=waveIndex=0;
            ringTime=waveLife=wetClock=impactWave=orbLife=beadHeat=beadWater=0;
            filteredAccel=priorVelocity=rockSpeed=orbVelocity=rotationSpeed=iceKick=mouthSpeed=Vector3.zero;
            faceNormal=Vector3.up;faceD=.014f;overRim=0;
            for(int i=0;i<7;i++){
                cargo[i]=energy[i]=0;
                if(i<4)continue;
                rimLast[i]=bodies[i].position+bodies[i].up*Rim(i);rimUp[i]=bodies[i].up;
            }
            for(int i=0;i<14;i++){
                spots[i]=Vector4.zero;spotPlanes[i]=Vector4.zero;spotInk[i]=Vector4.zero;
            }
            spotsChanged=true;
            if(waveStep!=null){
                waveStep.SetVector("_Clock",Vector4.zero);BlitWave();BlitWave();BindSurface();
                mats[6].SetFloat("_SurfaceOn",1);
            }
        }
        private void BlitWave(){
#if !COMPILER_UDONSHARP
            if(!Application.isPlaying)Graphics.Blit(waveBuffers[waveIndex],waveBuffers[1-waveIndex],waveStep,0);
            else
#endif
            VRC.SDKBase.VRCGraphics.Blit(waveBuffers[waveIndex],waveBuffers[1-waveIndex],waveStep,0);
            waveIndex=1-waveIndex;
        }
        private void BindSurface(){
            mats[6].SetTexture("_SurfaceGrid",waveBuffers[waveIndex]);
            if(lustreOptics&&cascade&&shell!=null)shell.SetTexture("_ContactGrid",waveBuffers[waveIndex]);
        }
        private void Waves(float dt,float level){
            if(waveStep==null||glassMl<.001f)return;
            if(impactWave>.002f||spin>.01f||slosh.sqrMagnitude>.00002f||orbVelocity.sqrMagnitude>.0004f)waveLife=2.5f;
            if(waveLife<=0)return;
            waveLife=Mathf.Max(0,waveLife-dt);ringTime+=dt;
            int n=Mathf.Min(6,(int)(ringTime*120+.0001f));
            if(n<1)return;
            ringTime=Mathf.Max(0,ringTime-n/120f);
            float visc=Vector4.Dot(Viscosity(),content[6])/Mathf.Max(1,glassMl);
            waveStep.SetVector("_Rock",new Vector4(orb.x,orb.z,dock[0]?iceRadius*.79f:0,spin));
            waveStep.SetVector("_Forcing",new Vector4(rockSpeed.x,rockSpeed.z,orbVelocity.x,orbVelocity.z));
            waveStep.SetVector("_Clock",new Vector4(waveLife>0?1:0,visc,Mathf.Clamp01((level-.014f)*40),time));
            waveStep.SetVector("_Hit",new Vector4(splashPos.x,splashPos.z,impactWave,stirRate));
            BlitWave();
            if(n>1){
                if(impactWave!=0)waveStep.SetVector("_Hit",new Vector4(splashPos.x,splashPos.z,0,stirRate));
                for(int j=1;j<n;j++)BlitWave();
            }
            BindSurface();
            impactWave=0;
        }
        private void RockCup(Vector3 v,float dt){
            Vector3 a=Vector3.ClampMagnitude((v-priorVelocity)/dt,18);
            priorVelocity=v;
            filteredAccel=Vector3.Lerp(filteredAccel,a,1-Mathf.Exp(-32*dt));
            Vector3 drive=bodies[6].InverseTransformDirection(filteredAccel);drive.y=0;
            float w=Mathf.Sqrt(9.81f*47.8f*Mathf.Clamp((H(6)-.014f)*34,.12f,1));
            float damping=3.9f+12*Vector4.Dot(content[6],effective)/Mathf.Max(1,glassMl);
            int steps=Mathf.CeilToInt(dt*120);float ds=dt/steps;
            for(int j=0;j<steps;j++){
                rockSpeed+=((drive/9.81f-slosh)*(w*w)-rockSpeed*damping)*ds;
                slosh=Vector3.ClampMagnitude(slosh+rockSpeed*ds,.48f);
            }
            if(glassMl<.001f)slosh=rockSpeed=Vector3.zero;
        }
        // Integrate a circular section projected onto the current gravity direction.
        // Use the baked upright fill height near level, and solve for the offset
        // when the plane intersects the base or the rim.
        private void LiquidPlane(float level){
            Vector3 up=bodies[6].InverseTransformDirection(Vector3.up);
            faceNormal=(up+slosh).normalized;
            Vector3 side=new Vector3(-faceNormal.x,0,-faceNormal.z);
            float radial=side.magnitude;
            if(radial<.0001f)side=Vector3.right;
            else side/=radial;
            lowPoint=Vector3.up*.092f+side*.0385f;
            float y=faceNormal.y;
            faceD=level*y;
            float span=.0385f*radial;
            if(y<.001f||span>Mathf.Min(level-.014f,.092f-level)*y){
                float cy=.053f*y,hy=.039f*Mathf.Abs(y);
                float l=cy-hy-span,h=cy+hy+span;
                float fraction=Mathf.Clamp01((level-.014f)/.078f);
                for(int k=0;k<10;k++){
                    float m=.5f*(l+h),a=0;
                    // Integrate along the height using the exact circular segment area.
                    for(int j=0;j<10;j++){
                        float z=(m-(.0179f+j*.0078f)*y)/Mathf.Max(.00001f,span);
                        z=Mathf.Clamp(z,-1,1);
                        a+=Mathf.Acos(-z)+z*Mathf.Sqrt(Mathf.Max(0,1-z*z));
                    }
                    if(a<fraction*31.4159265f)l=m;else h=m;
                }
                faceD=.5f*(l+h);
            }
            overRim=faceD-Vector3.Dot(lowPoint,faceNormal);
        }
        private float LipFlow(){
            if(!held[6]||glassMl<.001f||overRim<.00012f)return 0;
            float visc=Vector4.Dot(content[6],effective)/Mathf.Max(.001f,glassMl);
            float width=Mathf.Min(.047f,2*Mathf.Sqrt(.077f*overRim));
            return Mathf.Min(235,1e6f*.41f*width*overRim*Mathf.Sqrt(19.62f*overRim))/(1+1.9f*visc);
        }
        private void PlaceIce(Vector3 pos){
            orb=pos;orb.y=Mathf.Clamp(pos.y,.014f+iceRadius,.145f);
            orbVelocity=new Vector3(.008f,-.06f,-.012f);
            orbRotation=items[8].rotation;
            rotationSpeed=new Vector3(.15f,.36f,-.19f);orbLife=3;
        }
        private void MoveIce(float dt){
            if(!dock[0])return;
            Transform cup=bodies[6];
            float rad=iceRadius;
            Vector3 n=faceNormal;
            Vector3 acc=cup.InverseTransformDirection(Vector3.down*9.81f-filteredAccel);
            float rho=(Vector4.Dot(content[6],density)+waterMl)/Mathf.Max(.1f,glassMl);
            float before=orb.y;
            int count=Mathf.CeilToInt(dt*150);float ds=dt/count;
            Vector3 rod=cup.InverseTransformPoint(wandTip.position);
            orbVelocity+=iceKick;iceKick=Vector3.zero;
            for(int j=0;j<count;j++){
                float f=Mathf.Clamp01(.5f+(faceD-Vector3.Dot(orb,n))/(2*rad));
                float wet=glassMl>.01f?f*f*(3-2*f):0;
                Vector3 water=new Vector3(rockSpeed.x*.009f+orb.z*stirRate*6,0,rockSpeed.z*.009f-orb.x*stirRate*6);
                orbVelocity+=(acc+n*(wet*9.81f*rho/.917f)+(water-orbVelocity)*(2+wet*6))*ds;
                if(held[7]&&rod.y<orb.y+rad){
                    Vector3 diff=orb-rod;diff.y=Mathf.Min(diff.y,0);
                    float gap=rad+.0026f-diff.magnitude;
                    if(gap>0)orbVelocity+=diff.normalized*gap*ds*3400;
                }
                orbVelocity=Vector3.ClampMagnitude(orbVelocity,.85f);
                orb+=orbVelocity*ds;
                if(orb.y<.014f+rad){
                    orb.y=.014f+rad;orbVelocity.y=Mathf.Abs(orbVelocity.y)*.21f;
                }
                Vector3 side=new Vector3(orb.x,0,orb.z);
                float clearance=Mathf.Max(.0001f,InnerRadius(6,orb.y)-rad*1.001f-.00012f);
                if(side.magnitude>clearance){
                    Vector3 normal=side.normalized;
                    orb+=normal*clearance-side;
                    float speed=Mathf.Max(0,Vector3.Dot(orbVelocity,normal));
                    if(speed>.042f){
                        rimHits++;impactWave=Mathf.Max(impactWave,Mathf.Min(.84f,speed*3));
                        splashPos=normal*.034f;
                    }
                    rotationSpeed+=Vector3.Cross(normal,orbVelocity)*(.44f/Mathf.Max(.009f,rad));
                    orbVelocity-=normal*speed*1.48f;
                }
                rotationSpeed=Vector3.ClampMagnitude(rotationSpeed,16);
                rotationSpeed+=(Vector3.up*(stirRate*5)-rotationSpeed)*(ds*2.3f);
            }
            if(before-rad>H(6)&&orb.y-rad<=H(6)&&glassMl>.5f){
                impactWave=Mathf.Max(.74f,impactWave);splashPos=orb;agitation=.88f;foam=.26f;
            }
            // Hold the sphere at the lip when pouring a drink over ice.
            if(orb.y>Mathf.Max(.092f-rad,before)){
                orb.y=Mathf.Max(.092f-rad,before);orbVelocity.y=0;
            }
            orbRotation=Quaternion.AngleAxis(rotationSpeed.magnitude*dt*57.29578f,cup.TransformDirection(rotationSpeed.normalized))*orbRotation;
            items[8].position=cup.TransformPoint(orb);items[8].rotation=orbRotation;
            orbLife=Mathf.Max(0,orbLife-dt);
        }
    }
}
