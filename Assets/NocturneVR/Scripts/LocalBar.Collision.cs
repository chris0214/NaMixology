using UnityEngine;

namespace NocturneVR {
    public partial class LocalBar {
        // Measured from the inside rings of Jigger, Shaker and Rocks_LiquidVolume.
        // Metres, in the body frame. Use the narrow side of the rolled rim.
        private float InnerRadius(int id,float y){
            if(IsBench(id))return WareRadius(BenchProfile(id),y);
            if(id>=12)return WareRadius(id-8,y);
            if(id==4){
                if(y<.0504f)return Mathf.Lerp(.0077f,.0082f,(y-.05f)*2500);
                return Mathf.Min(.02268f,.0082f+(y-.0504f)*.23131f);
            }
            if(id==5){
                if(y<.0045f)return Mathf.Lerp(.027f,.0294f,(y-.004f)*2000);
                if(y<.0053f)return .0294f+(y-.0045f)*.75f;
                return Mathf.Min(.04f,.03f+(y-.0053f)*.08216f);
            }
            if(y<.0142f)return Mathf.Lerp(.01105f,.02565f,(y-.014f)*5000);
            if(y<.0151f)return .02565f+8.7f*(y-.0142f);
            if(y<.0162f)return .03348f+1.75f*(y-.0151f);
            if(y<.02104f)return .03541f+.116f*(y-.0162f);
            if(y<.02409f)return .03597f+.29f*(y-.02104f);
            if(y<.05757f)return .03685f+.0303f*(y-.02409f);
            if(y<.07583f)return .03786f+.026f*(y-.05757f);
            return Mathf.Min(.03845f,.03833f+.009f*(y-.07583f));
        }
        private float TubeLimit(int j,float h,float radius){
            // Project the tube radius onto the sloping wall and allow for polygon chords.
            return Mathf.Max(0,InnerRadius(j,h)-radius*(j==4?1.028f:1.006f)-.00009f);
        }
        private Vector3 FitBore(int j,Vector3 a,float thickness){
            float cap=TubeLimit(j,a.y,thickness);
            float d2=a.x*a.x+a.z*a.z;
            if(d2>cap*cap){
                float k=cap/Mathf.Sqrt(d2);
                a.x*=k;a.z*=k;
            }
            return a;
        }
        // Return the earliest entry of a moving capsule into the ice sphere.
        private float IceContact(Vector3 start,Vector3 delta,float reach){
            return SphereEntry(start-orb,delta,reach);
        }
        private void FlightStep(float dt){
            displayCount=0;
            for(int j=4;j<receiverEnd;j++){
                if((j>6&&j<12)||(j>=15&&j<18))continue;
                rimNow[j]=bodies[j].position+bodies[j].up*Rim(j);
            }
            int write=0,past=-1,frontDest=-1,frontShell=-1;
            Vector3 front=Vector3.zero;
            float frontWidth=0;
            // Arc length from the last real wall contact in this continuous jet.
            float joinDistance=1;
            Vector3 gravity=Vector3.down*9.81f;
            for(int k=0;k<packetCount;k++){
                int from=emitter[k],seq=seriesJet[k],dest=insideJet[k];
                Vector3 p=posJet[k],v=velJet[k],next;
                float w=weightJet[k],lag=lagJet[k];
                float size=Vol(dyeJet[k])+waterJet[k];
                float step=k>=firstNewJet?ageJet[k]:dt;
                float age=k>=firstNewJet?step:ageJet[k]+dt;
                bool hang=lag>0;
                if(hang){
                    Vector3 basePoint=p;
                    if(held[from]){
                        basePoint=Mouth(from);
                        if(from<4)basePoint+=Vector3.ProjectOnPlane(Vector3.down,bodies[from].up).normalized*.0045f;
                    }
                    next=Vector3.MoveTowards(p,basePoint,dt*.98f);
                    v=Vector3.Lerp(v,Vector3.ClampMagnitude((next-p)/dt,.8f),.32f);
                    lag=Mathf.Max(0,lag-dt*(1+.56f*v.magnitude));
                    if(lag==0)v=Vector3.down*.055f+.63f*v;
                }else{
                    next=p+(v+gravity*(.5f*step))*step;v+=gravity*step;
                    // The first few millimetres are still a coherent stream. Fade to
                    // ballistic motion before the jet has travelled far from the lip.
                    if(seq==groupJet&&from==source&&dest<0&&w>0&&age<.075f){
                        Vector3 root=lip+(exitSpeed+gravity*(.5f*age))*age;
                        float free=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.018f,.075f,age));
                        next=Vector3.Lerp(root,next,free);
                    }
                }
                float entry=0;
                int shellId=-1;
                bool landed=false;
                if(!hang&&dest<0){
                    float first=1.001f;
                    for(int j=4;j<receiverEnd;j++){
                        if((j>6&&j<12)||(j>=15&&j<18))continue;
                        if(j==from||(j==5&&sealedTin)||bodies[j].up.y<.32f)continue;
                        Vector3 a=p-Vector3.Lerp(rimNow[j],rimLast[j],step/dt),b=next-rimNow[j];
                        float aH=Vector3.Dot(a,Vector3.Lerp(bodies[j].up,rimUp[j],step/dt)),bH=Vector3.Dot(b,bodies[j].up);
                        if(aH<0||bH>0||aH-bH<.0000001f)continue;
                        float u=aH/(aH-bH);
                        if(u<first&&Vector3.Lerp(a,b,u).sqrMagnitude<=Width(j)*Width(j)){
                            dest=j;first=u;entry=u;
                        }
                    }
                    // Compare a mouth, the environment and the first open rim on
                    // the same swept interval. Captured liquid stays with its receiver.
                    float sip=mouthActive&&drinkMode>0&&(from<4||from>=6)?DrinkEntry(p,next,step/dt):2;
                    float drain=iceReady?DrainEntry(p,next):2;
                    Vector3 travel=next-p;
                    float distance=travel.magnitude;
                    RaycastHit hit;
                    if(distance>.000001f&&Physics.Raycast(p,travel/distance,out hit,distance*Mathf.Min(1,Mathf.Min(drain,Mathf.Min(sip,first))),surfaceLayers,QueryTriggerInteraction.Ignore)){
                        SurfaceSpot(hit.point,hit.normal,size,Transmission(dyeJet[k]));
                        next=hit.point;dest=-1;landed=true;
                        past=-1;
                    }else if(drain<=1&&drain<sip&&drain<first){
                        next=Vector3.Lerp(p,next,drain);
                        wasteMl+=size;dest=-1;landed=true;past=-1;
                        FlashPad(0);
                    }else if(sip<=1&&sip<first){
                        RecordDrink(from,dyeJet[k],waterJet[k]);
                        past=-1;
                        continue;
                    }
                    if(!landed&&dest<0&&(age>1.45f||next.y<transform.position.y-5)){
                        spilled+=size;past=-1;continue;
                    }
                }
                bool dead=landed,hitIce=false,hitWall=false,onWall=false;
                float speed=w>0&&age<.075f&&seq==groupJet?(exitSpeed+gravity*age).magnitude:v.magnitude;
                float radiusNow=w<0?-w:Mathf.Sqrt(Mathf.Max(.01f,w)*.000001f/(3.14159265f*Mathf.Max(.30f,speed)));
                float extent=w<0?radiusNow*1.09f:radiusNow;
                if(dest>=4){
                    Transform cup=bodies[dest];
                    Vector3 loc=cup.InverseTransformPoint(next);
                    Vector3 start=cup.InverseTransformPoint(Vector3.Lerp(p,next,entry));
                    float bottom=IsBench(dest)?wareSize[BenchProfile(dest)].x:dest>=12?wareSize[dest-8].x:dest==4?.05f:dest==5?.004f:.014f;
                    float high=Mathf.Max(H(dest),bottom+extent);
                    Vector3 axis=Vector3.up;
                    if(IsBench(dest)){axis=cup.InverseTransformDirection(Vector3.up);high=H(dest);}
                    else if(dest>=12){axis=glassUp[dest-12];high=H(dest);}
                    if(dest==6&&faceNormal.y>.18f){axis=faceNormal;high=faceD;}
                    float t=1;
                    // Sweep to the fill plane, floor, tapered wall and the floating sphere.
                    // A packet already through the mouth belongs to this container.
                    if(Vector3.Dot(axis,loc)<=high){
                        float h=Vector3.Dot(axis,start)-high;
                        t=Mathf.Clamp01(h/Mathf.Max(.0000001f,Vector3.Dot(axis,start-loc)));
                        dead=true;
                    }
                    if(loc.y<=bottom+extent){
                        t=Mathf.Min(t,Mathf.Clamp01((start.y-bottom-extent)/Mathf.Max(.0000001f,start.y-loc.y)));
                        dead=true;
                    }
                    Vector3 end=Vector3.Lerp(start,loc,t);
                    float limit=TubeLimit(dest,end.y,extent);
                    if(end.x*end.x+end.z*end.z>=limit*limit){
                        float lo=0,hi=t;
                        for(int pass=0;pass<8;pass++){
                            float mid=(lo+hi)*.5f;
                            Vector3 q=Vector3.Lerp(start,loc,mid);
                            float bore=TubeLimit(dest,q.y,extent);
                            if(q.x*q.x+q.z*q.z>bore*bore)hi=mid;else lo=mid;
                        }
                        t=lo;dead=true;hitWall=true;
                    }
                    if(dest==6&&dock[0]){
                        float hit=IceContact(start,loc-start,iceRadius+extent+.00012f);
                        if(hit<=t){t=hit;hitIce=true;dead=true;}
                    }
                    if(IsGlass(dest)||dest==6)for(int j=0;j<pieces[CupKey(dest)];j++){
                        int c=seated[CupKey(dest)*IceLimit+j];
                        Vector3 centre=cup.InverseTransformPoint(items[IceSlot(c)].position);
                        float hit=SphereEntry(start-centre,loc-start,SmallRadius(c)+extent+.00012f);
                        if(hit<=t){t=hit;hitIce=true;dead=true;}
                    }
                    if(dead){
                        loc=Vector3.Lerp(start,loc,t);
                        loc.y=Mathf.Clamp(loc.y,bottom+extent,Rim(dest));
                        loc=FitBore(dest,loc,extent);
                        if(hitIce&&dest==6&&dock[0]){
                            Vector3 gap=loc-orb;
                            float reach=iceRadius+extent+.00012f;
                            if(gap.sqrMagnitude<reach*reach){
                                loc.y=Mathf.Max(loc.y,orb.y+Mathf.Sqrt(Mathf.Max(0,reach*reach-gap.x*gap.x-gap.z*gap.z)));
                            }
                        }
                        next=cup.TransformPoint(loc);
                        if(cascade&&!IsBench(dest)&&dest<=6&&hitWall&&!hitIce)onWall=StartWash(k,dest,loc,v,extent);
                        if(benchReady&&dest==4&&from<4&&doseGoal>0)CatchMeasure(k,from,next,v);
                        else if(!onWall)Absorb(dest,next,v,hitIce,dyeJet[k],waterJet[k],heatJet[k]);
                        destination=dest;landing=next;
                    }
                }
                if(!dead&&!hang&&dest<0){
                    // A miss can hit the outside when a player moves the receiver back
                    // under a falling stream. Keep it outside until the table, with no credit.
                    for(int j=4;j<receiverEnd;j++){
                        if((j>6&&j<12)||(j>=15&&j<18))continue;
                        if(j==from)continue;
                        Transform body=bodies[j];
                        Vector3 delta=next-body.position;
                        if(delta.sqrMagnitude>(j>=12?.21f:.023f))continue;
                        float top=Rim(j);
                        float level=Vector3.Dot(delta,body.up);
                        if(level<0||level>top)continue;
                        Vector3 radial=delta-body.up*level;
                        float shell=j==4?.0241f:j==5?.042f:.04245f;
                        if(IsBench(j))shell=WareOuter(BenchProfile(j),level);
                        else if(j>=12)shell=WareOuter(j-8,level);
                        float keep=shell+extent+.00036f;
                        if(radial.sqrMagnitude<(keep+.007f)*(keep+.007f))shellId=j;
                        if(radial.sqrMagnitude>=keep*keep)continue;
                        Vector3 outDir=radial.sqrMagnitude>.000001f?radial.normalized:body.right;
                        next=body.position+body.up*level+keep*outDir;
                        v-=outDir*Mathf.Min(0,Vector3.Dot(v,outDir));
                    }
                }
                Vector4 color=Transmission(dyeJet[k]);
                color.w=0;
                // Never stitch an older missed packet across the wall to a newly caught packet.
                bool connected=seq==past&&(frontDest==dest||(frontDest>=4&&dest<0&&shellId<0));
                if(!connected||w<0)joinDistance=1;
                if(w<0){
                    float stretch=Vector3.Distance(next,front);
                    if(hang&&connected&&stretch<.039f){
                        float neck=Mathf.Max(.00008f,.00092f*(1-stretch/.039f));
                        Segment(front,next,neck,neck*.71f,color);
                    }
                    float beadR=-w*(hang?Mathf.Clamp01(1-lag*5):1);
                    Segment(next,next,beadR,-beadR*(hang?1.37f:1.07f),color);
                }else{
                    if(connected){
                        float gap=Vector3.Distance(next,front);
                        float limit=Mathf.Max(.015f,dt*(1.35f*v.magnitude+.42f));
                        if(frontDest<0&&dest<0&&shellId<0&&frontShell<0)
                            limit=Mathf.Min(.19f,Mathf.Max(limit,.035f+dt*(2+v.magnitude)+.055f*age));
                        if(gap<limit){
                            if(joinDistance<.018f){color.w=-1-1000*joinDistance;joinDistance+=gap;}
                            // Two safe endpoints can still cut the lip when the cup slides sideways.
                            // Bend the outer strand over the rim before returning to the free jet.
                            if(frontShell>=4&&shellId<0&&dest<0){
                                Vector3 axis=bodies[frontShell].up;
                                float height=Vector3.Dot(next-rimNow[frontShell],axis);
                                float rad=Mathf.Max(frontWidth,radiusNow);
                                if(height>0){
                                    float lift=Mathf.Min(height,rad+.00042f);
                                    Vector3 elbow=front+axis*(lift-Vector3.Dot(front-rimNow[frontShell],axis));
                                    Segment(front,elbow,frontWidth,frontWidth,color);
                                    if(height>lift)Segment(elbow,next,frontWidth,radiusNow,color);
                                }else Segment(front,next,frontWidth,radiusNow,color);
                            }else if(frontDest<0&&dest<0&&frontShell<0&&shellId<0&&!dead)
                                FreeSpan(front,next,frontWidth,radiusNow,color,packetCount-k);
                            else Segment(front,next,frontWidth,radiusNow,color);
                        }
                        else {joinDistance=1;Segment(next,next,radiusNow,-1.36f*radiusNow,color);}
                    }else if(!dead){
                        // At low flow some frames have no collision. Continue the optical
                        // transition only near the same recently fed track, never across
                        // a moving rim or between different pours. Geometry stays ballistic.
                        if(cascade&&dest>=4&&dest<=6&&!IsBench(dest)&&!hitIce){
                            int startTrack=(dest-4)*6;
                            Vector3 q=bodies[dest].InverseTransformPoint(next);
                            for(int n=startTrack;n<startTrack+6;n++){
                                if(streamWash[n]!=seq||time-fedAt[n]>.034f||Vol(wash[n])+meltWash[n]<=0)continue;
                                Vector3 prior=bearing[n]*TubeLimit(dest,firstY[n],radiusNow)+Vector3.up*firstY[n];
                                float gap=(q-prior).magnitude;
                                if(gap<.011f)joinDistance=Mathf.Min(joinDistance,gap);
                            }
                            if(joinDistance<.011f)color.w=-1-1000*joinDistance;
                        }
                        // Avoid drawing an extra copy of the previous interval on the leading packet.
                        Segment(next,next,radiusNow,-radiusNow,color);
                    }
                    if(!dead&&k==packetCount-1&&source==from&&seq==groupJet&&k>=firstNewJet){color.w=joinDistance<.018f?-1-1000*joinDistance:0;Segment(next,lip,radiusNow,radiusNow*1.07f,color);}
                }
                if(dead)joinDistance=onWall?0:1;
                past=seq;front=next;frontWidth=radiusNow;frontDest=dest;frontShell=shellId;
                if(dead)continue;
                emitter[write]=from;seriesJet[write]=seq;insideJet[write]=dest;
                posJet[write]=next;velJet[write]=v;lagJet[write]=lag;ageJet[write]=age;
                weightJet[write]=w;dyeJet[write]=dyeJet[k];heatJet[write]=heatJet[k];waterJet[write]=waterJet[k];
                write++;
            }
            packetCount=write;
            for(int j=4;j<receiverEnd;j++){
                if((j>6&&j<12)||(j>=15&&j<18))continue;
                rimLast[j]=rimNow[j];rimUp[j]=bodies[j].up;}
            wetClock=Mathf.Max(0,wetClock-dt);
            ShowFlight();
        }
    }
}
