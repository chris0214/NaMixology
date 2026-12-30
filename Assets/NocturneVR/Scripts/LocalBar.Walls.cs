using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        private bool cascade;
        private Material[] lining=new Material[3];
        // Six independent moving films per receiver. Positions are in body space (m).
        // A film owns the dose, water and heat between hitting a dry wall and mixing.
        private Vector4[] wash=new Vector4[18];
        private float[] meltWash=new float[18],heatWash=new float[18];
        private Vector3[] bearing=new Vector3[18];
        private float[] firstY=new float[18],topY=new float[18],toeY=new float[18],rateY=new float[18];
        private float[] arcWash=new float[18],sideWash=new float[18],etaWash=new float[18];
        private float[] fedAt=new float[18],wettedAt=new float[18],widthWash=new float[18],seedWash=new float[18];
        private int[] streamWash=new int[18];
        private Vector4[] runAxis=new Vector4[6],runBand=new Vector4[6],runTint=new Vector4[6],runFx=new Vector4[6];
        private Vector4[] conflux=new Vector4[3],washTint=new Vector4[3];
        private float[] wallLedger=new float[3];
        // One column per strand, sampled every 11.5 mm along the wall.
        // XY = bearing in the receiver's XZ plane, Z = half-width, W = arc slope.
        // Each sample carries the history of the upstream liquid, not extra mass.
        private Vector4[] trail=new Vector4[216],runTrail=new Vector4[72];
        private float[] runPhase=new float[18];
        private float sheetInput;
        private Vector3 sheetMoment;
        public float OnWall(int receiver){return receiver<4||receiver>6?0:wallLedger[receiver-4];}
        private void ResetCascade(){
            sheetInput=0;sheetMoment=Vector3.zero;
            wallMl=0;
            cascade=dynamicBar&&wallSheets!=null&&wallSheets.Length==3;
            for(int i=0;i<3;i++){
                wallLedger[i]=0;conflux[i]=Vector4.zero;
                if(cascade&&wallSheets[i]==null)cascade=false;
            }
            if(!cascade)return;
            for(int i=0;i<3;i++){
                lining[i]=InstanceOf(wallSheets[i]);wallSheets[i].enabled=false;
                mats[i+4].SetVector("_Conflux",Vector4.zero);
            }
            for(int k=0;k<18;k++){wash[k]=Vector4.zero;meltWash[k]=heatWash[k]=0;}
        }
        private float AtPool(int id,Vector3 radial){
            if(id!=6||faceNormal.y<.16f)return H(id);
            float slope=(faceNormal.x*radial.x+faceNormal.z*radial.z)/faceNormal.y;
            float level=faceD/faceNormal.y;
            float h=level-slope*InnerRadius(id,level);
            return Mathf.Clamp(level-slope*InnerRadius(id,h),.014f,.092f);
        }
        private bool StartWash(int packetId,int j,Vector3 loc,Vector3 speed,float r){
            Vector3 radial=new Vector3(loc.x,0,loc.z).normalized;
            if(radial.sqrMagnitude<.8f||loc.y-AtPool(j,radial)<.0022f)return false;
            float dose=Vol(dyeJet[packetId])+waterJet[packetId];
            if(dose<.0000001f)return false;
            float mu=Mathf.Clamp01(Vector4.Dot(dyeJet[packetId],effective)/dose);
            Vector3 drift=bodies[j].InverseTransformDirection(speed);
            float glancing=Vector3.Dot(drift,radial);
            float side=drift.z*radial.x-drift.x*radial.z;
            float width=Mathf.Clamp((r*2.55f+.0026f*Mathf.Abs(glancing))*(1.14f-.31f*mu)*wallSpread,.0015f,j==4?.0105f:.0195f);
            int id=j-4;
            int free=-1,near=-1;
            float best=100;
            for(int n=id*6;n<id*6+6;n++){
                if(Vol(wash[n])+meltWash[n]<=0){free=n;continue;}
                float dist=(radial-bearing[n]).sqrMagnitude+Mathf.Abs(loc.y-firstY[n])*5;
                if(streamWash[n]!=seriesJet[packetId]||time-fedAt[n]>.075f)dist+=5;
                if(dist<best){near=n;best=dist;}
            }
            int k=(best<.28f||free<0)?near:free;
            if(k<0)return false;
            if(k==free){
                firstY[k]=topY[k]=toeY[k]=loc.y;
                bearing[k]=radial;
                wettedAt[k]=time;streamWash[k]=seriesJet[packetId];
                etaWash[k]=mu;arcWash[k]=0;sideWash[k]=side;
                rateY[k]=Mathf.Clamp(.055f-.092f*drift.y,.055f,.36f)/(1+2.8f*mu);
                seedWash[k]=Mathf.Repeat(time*.839f+radial.x*.48f+radial.z*.74f,1);
                widthWash[k]=width;runPhase[k]=0;
                Vector4 initial=new Vector4(radial.x,radial.z,width,0);
                for(int s=k*12;s<k*12+12;s++)trail[s]=initial;
            }else{
                float u=Mathf.Clamp01(dose/(dose+Vol(wash[k])+meltWash[k]));
                float follow=Mathf.Max(.36f,u);
                bearing[k]=Vector3.Lerp(bearing[k],radial,follow).normalized;
                firstY[k]=Mathf.Lerp(firstY[k],loc.y,follow);
                topY[k]=Mathf.Max(topY[k]-.0015f,Mathf.Max(firstY[k],loc.y));
                toeY[k]=Mathf.Min(toeY[k],firstY[k]);
                sideWash[k]=Mathf.Lerp(sideWash[k],side,follow);
                etaWash[k]=Mathf.Lerp(etaWash[k],mu,u);
                widthWash[k]=Mathf.Lerp(widthWash[k],width,follow);
            }
            trail[k*12]=new Vector4(bearing[k].x,bearing[k].z,widthWash[k],arcWash[k]);
            fedAt[k]=time;
            wash[k]+=dyeJet[packetId];meltWash[k]+=waterJet[packetId];heatWash[k]+=heatJet[packetId];
            wallLedger[id]+=dose;wallMl+=dose;
            return true;
        }
        private Vector3 WashHeading(int k,float along,float radius){
            float key=Mathf.Clamp(along/.0115f,0,10.9999f);
            int i=(int)key;
            Vector4 h=Vector4.Lerp(trail[k*12+i],trail[k*12+i+1],key-i);
            Vector3 dir=new Vector3(h.x,0,h.y);
            if(dir.sqrMagnitude<.001f)dir=bearing[k];
            float bend=Mathf.Clamp(h.w*along/Mathf.Max(.01f,radius),-.8f,.8f);
            return new Vector3(dir.x-dir.z*bend,0,dir.z+dir.x*bend).normalized;
        }
        private void DrainWalls(float dt){
            if(!cascade||wallMl<=0)return;
            wallMl=0;
            for(int id=0;id<3;id++){
                if(wallLedger[id]<=0)continue;
                int j=id+4;
                Vector3 down=bodies[j].InverseTransformDirection(Vector3.down);
                wallLedger[id]=0;
                for(int k=id*6;k<id*6+6;k++){
                    float ml=Vol(wash[k])+meltWash[k];
                    if(ml<=0)continue;
                    float mu=etaWash[k];
                    float drag=1+2.14f*mu*mu+1.12f*mu;
                    float slope=j==4?.231f:j==5?.082f:.03f;
                    float drive=Mathf.Clamp(-down.y-slope*Vector3.Dot(down,bearing[k]),.12f,1.1f);
                    float terminal=(.181f+widthWash[k]*8.8f)*drive/drag;
                    // Integrate thin-layer drag to terminal speed. Tilt also deflects the toe.
                    float v0=rateY[k];
                    rateY[k]=Mathf.Lerp(terminal,v0,Mathf.Exp(-dt*(14+12*mu)));
                    float dy=.5f*(v0+rateY[k])*wallSlide*dt;
                    float turn=down.z*bearing[k].x-down.x*bearing[k].z;
                    float tangent=Mathf.Clamp(.27f*sideWash[k]+.22f*turn,-.31f,.31f);
                    arcWash[k]=Mathf.Lerp(arcWash[k],tangent,1-Mathf.Exp(-dt*10));
                    // Advect impact bearing and width downstream. Substep long frames so
                    // the characteristic cannot skip a cell, even at maximum slide speed.
                    int root=k*12;
                    trail[root]=new Vector4(bearing[k].x,bearing[k].z,widthWash[k],arcWash[k]);
                    float travel=dy/.0115f;
                    int passes=travel>2?3:travel>1?2:1;
                    for(int pass=0;pass<passes;pass++){
                        for(int s=root+11;s>root;s--)
                            trail[s]=Vector4.Lerp(trail[s],trail[s-1],travel/passes);
                    }
                    runPhase[k]+=dy;
                    float oldToe=toeY[k];
                    float oldTop=topY[k];
                    float length=Mathf.Max(.0015f,oldTop-oldToe);
                    float along=firstY[k]-oldToe+dy;
                    Vector3 radial=WashHeading(k,along,InnerRadius(j,oldToe));
                    float pool=AtPool(j,radial);
                    bool stopped=time-fedAt[k]>Mathf.Max(.035f,dt*1.4f);
                    float proposed=oldToe-dy;
                    toeY[k]=Mathf.Max(pool,proposed);
                    if(stopped)topY[k]-=dy*(.79f+.14f*mu);
                    float leave=0;
                    if(proposed<=pool)leave=Mathf.Clamp01((pool-proposed)/length);
                    if(topY[k]<=pool+.0003f||ml<.00001f)leave=1;
                    if(leave>0){
                        float entering=Mathf.Clamp(Capacity(j)-Amount(j),0,ml*leave);
                        if(j==6&&entering>0){
                            sheetInput+=entering;sheetMoment+=radial*entering;
                        }
                        Vector3 border=radial*(InnerRadius(j,pool)*.94f)+Vector3.up*pool;
                        Vector3 pos=bodies[j].TransformPoint(border);
                        Vector3 entrySpeed=bodies[j].TransformDirection(-radial*.14f+Vector3.down)*rateY[k];
                        Absorb(j,pos,entrySpeed,false,wash[k]*leave,meltWash[k]*leave,heatWash[k]*leave);
                        float strength=Mathf.Clamp01(ml*leave/(dt*38));
                        conflux[id]=new Vector4(radial.x,radial.z,Mathf.Max(.12f,strength),time);
                        washTint[id]=Transmission(wash[k]);
                        wash[k]*=1-leave;meltWash[k]*=1-leave;heatWash[k]*=1-leave;
                    }
                    wallLedger[id]+=Vol(wash[k])+meltWash[k];
                }
                wallMl+=wallLedger[id];
            }
        }
        private void ShowWalls(){
            if(!cascade)return;
            for(int id=0;id<3;id++){
                int j=id+4;
                if(conflux[id].z>0){
                    Vector4 swirl=conflux[id];
                    swirl.w=time-swirl.w;
                    // The last ripple fades out at 0.9 s. Clear it once,
                    // so the material cannot retain a stale contact.
                    if(swirl.w>=.9f){
                        conflux[id]=Vector4.zero;
                        mats[j].SetVector("_Conflux",Vector4.zero);
                    }else{
                        mats[j].SetVector("_Conflux",swirl);
                        mats[j].SetFloat("_JoinTime",time);
                        mats[j].SetVector("_JoinTint",washTint[id]);
                    }
                }
                else if(!lustreOptics&&j<6)mats[j].SetFloat("_JoinTime",time);
                bool active=wallLedger[id]>0&&!(j==5&&sealedTin);
                if(wallSheets[id].enabled!=active)wallSheets[id].enabled=active;
                if(!active)continue;
                int n=0;
                for(int k=id*6;k<id*6+6;k++){
                    float amt=Vol(wash[k])+meltWash[k];
                    if(amt<=0)continue;
                    Vector3 dir=bearing[k];
                    float flow=Mathf.Clamp01(1-(time-fedAt[k]-.021f)*9);
                    float film=Mathf.Clamp01(amt/(.001f+Mathf.Max(.006f,topY[k]-toeY[k])*widthWash[k]*730));
                    runAxis[n]=new Vector4(dir.x,dir.z,firstY[k],widthWash[k]);
                    for(int s=0;s<12;s++)runTrail[12*n+s]=trail[12*k+s];
                    runBand[n]=new Vector4(topY[k],toeY[k],rateY[k]*wallSlide,runPhase[k]);
                    Vector4 tint=Transmission(wash[k]);
                    tint.w=time-wettedAt[k];runTint[n]=tint;
                    runFx[n]=new Vector4(etaWash[k],flow,film,seedWash[k]);
                    n++;
                }
                Material mat=lining[id];
                mat.SetVector("_Runs",new Vector4(n,time,wallGloss,j));
                mat.SetVector("_Pool",id==2?new Vector4(faceNormal.x,faceNormal.y,faceNormal.z,faceD):new Vector4(0,1,0,H(j)));
                mat.SetVectorArray("_RunTrail",runTrail);
                mat.SetVectorArray("_RunAxis",runAxis);mat.SetVectorArray("_RunBand",runBand);
                mat.SetVectorArray("_RunTint",runTint);mat.SetVectorArray("_RunFx",runFx);
            }
        }
    }
}
